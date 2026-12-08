using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using EMP.Services;
using System.Security.Claims;

namespace EMP.Controllers;

[Authorize]
public class CheckoutController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IPriceCalculationService _priceService;
    private readonly IPaymentService _paymentService;

    public CheckoutController(ApplicationDbContext context, IPriceCalculationService priceService, IPaymentService paymentService)
    {
        _context = context;
        _priceService = priceService;
        _paymentService = paymentService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
        var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (userProfile == null) return NotFound();

        var cart = await _context.Carts
            .Include(c => c.CartItems)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(c => c.UserId == userProfile.UserId && c.IsActive == true);

        if (cart == null || !cart.CartItems.Any())
        {
            return RedirectToAction("Index", "Cart");
        }

        var addresses = await _context.Addresses
            .Where(a => a.CustomerId == userProfile.CustomerId)
            .ToListAsync();

        var model = new CheckoutViewModel
        {
            Addresses = addresses,
            CartItems = cart.CartItems.ToList(),
            SelectedBillingAddressId = addresses.FirstOrDefault(a => a.IsDefault == true)?.AddressId ?? 0,
            SelectedShippingAddressId = addresses.FirstOrDefault(a => a.IsDefault == true)?.AddressId ?? 0
        };

        // Calculate Totals
        foreach (var item in model.CartItems)
        {
            var itemTotal = (item.UnitPrice ?? 0) * (item.Quantity ?? 0);
            model.Subtotal += itemTotal;
            model.TaxTotal += itemTotal * ((item.TaxRate ?? 0) / 100);
        }
        model.GrandTotal = model.Subtotal + model.TaxTotal;

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlaceOrder(CheckoutViewModel model)
    {
        var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
        var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (userProfile == null) return NotFound();

        var cart = await _context.Carts
            .Include(c => c.CartItems)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(c => c.UserId == userProfile.UserId && c.IsActive == true);

        if (cart == null || !cart.CartItems.Any()) return RedirectToAction("Index", "Home");

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // 1. Stok yetersizse engellenmez: karşılanamayan miktar bakiye olarak siparişte kalır
            var backorderLines = new List<string>();
            foreach (var bi in cart.CartItems)
            {
                int have = Math.Max(0, bi.Product?.QuantityInStock ?? 0), want = bi.Quantity ?? 0;
                if (want > have) backorderLines.Add($"{bi.Product?.ProductNumber ?? bi.ProductKey}: {want - have} adet bakiye");
            }

            // 2. Create Order
            decimal subtotal = cart.CartItems.Sum(i => (i.UnitPrice ?? 0) * (i.Quantity ?? 0));
            decimal tax = cart.CartItems.Sum(i => ((i.UnitPrice ?? 0) * (i.Quantity ?? 0)) * ((i.TaxRate ?? 0) / 100));

            var order = new Order
            {
                UserId = userProfile.UserId,
                OrderDate = DateTime.Now,
                SubtotalAmount = subtotal,
                TaxAmount = tax,
                TotalAmount = subtotal + tax,
                Status = "Confirmed",
                SalesChannel = "Web",
                BillingAddressId = model.SelectedBillingAddressId,
                ShippingAddressId = model.SelectedShippingAddressId,
                Notes = backorderLines.Count > 0 ? ((string.IsNullOrWhiteSpace(model.OrderNotes) ? "" : model.OrderNotes + " | ") + "BAKİYE: " + string.Join("; ", backorderLines)) : model.OrderNotes,
                Currency = "TRY",
                ExchangeRate = 1
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            // 2.5 Handle Credit Card Payment (Simulated API call)
            PaymentResult paymentResult = new PaymentResult { Success = true };
            if (model.SelectedPaymentMethod == "kredi_karti")
            {
                if (model.CreditCard == null)
                {
                    ModelState.AddModelError("", "Kart bilgileri eksik.");
                    await transaction.RollbackAsync();
                    return await Index();
                }
                paymentResult = await _paymentService.ProcessPaymentAsync(order.TotalAmount, "TRY", model.CreditCard);
                
                if (paymentResult.RequiresRedirect)
                {
                    // 3D Secure akışı başlıyor. Sipariş şu an "Onay Bekliyor" (Pending) durumda.
                    // Bankanın göndereceği formu ekrana basıyoruz.
                    await transaction.CommitAsync(); 
                    return Content(paymentResult.RedirectHtml ?? "", "text/html");
                }

                if (!paymentResult.Success)
                {
                    ModelState.AddModelError("", "Ödeme başarısız: " + paymentResult.Message);
                    await transaction.RollbackAsync();
                    return await Index();
                }
            }

            // 3. Create OrderItems and Update Stock
            foreach (var item in cart.CartItems)
            {
                var orderItem = new OrderItem
                {
                    OrderId = order.OrderId,
                    ProductKey = item.ProductKey,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    TaxRate = item.TaxRate,
                    TaxAmount = ((item.UnitPrice ?? 0) * (item.Quantity ?? 0)) * ((item.TaxRate ?? 0) / 100),
                    TotalPrice = ((item.UnitPrice ?? 0) * (item.Quantity ?? 0)) * (1 + (item.TaxRate ?? 0) / 100)
                };
                _context.OrderItems.Add(orderItem);

                // Reduce Stock
                var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == item.ProductKey);
                if (product != null)
                {
                    int prevStock = Math.Max(0, product.QuantityInStock ?? 0);
                    int shipNow = Math.Min(prevStock, item.Quantity ?? 0); // kalan miktar bakiye: stok eksiye düşmez
                    product.QuantityInStock = prevStock - shipNow;

                    if (shipNow > 0) _context.StockMovements.Add(new StockMovement
                    {
                        ProductKey = product.ProductKey,
                        MovementType = "çıkış",
                        Quantity = shipNow,
                        UnitCost = item.UnitPrice,
                        PreviousStock = prevStock,
                        NewStock = product.QuantityInStock,
                        MovementDate = DateTime.Now,
                        RelatedOrderId = order.OrderId,
                        PaymentMethod = model.SelectedPaymentMethod == "cari" ? "Cari" : "Nakit",
                        CustomerId = userProfile.CustomerId,
                        Notes = $"Web Siparişi #{order.OrderId}"
                    });
                }
            }

            // 3.5 Update Active Campaign Quotas & Auto-End Depleted Campaigns
            var nowCamp = DateTime.Now;
            var activeCampaigns = await _context.Discounts
                .Include(d => d.DiscountCategories)
                .Include(d => d.DiscountBrands)
                .Include(d => d.DiscountCustomerGroups)
                .Where(d => d.IsActive == true &&
                            (d.ValidFrom == null || d.ValidFrom <= nowCamp) &&
                            (d.ValidTo == null || d.ValidTo >= nowCamp))
                .OrderByDescending(d => d.DiscountPriority)
                .ToListAsync();

            if (activeCampaigns.Any())
            {
                int custGroupId = 0;
                if (userProfile.CustomerId.HasValue)
                {
                    var cust = await _context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == userProfile.CustomerId.Value);
                    custGroupId = cust?.GroupId ?? 0;
                }

                foreach (var item in cart.CartItems)
                {
                    var prod = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == item.ProductKey);
                    if (prod == null) continue;

                    int soldQty = item.Quantity ?? 1;
                    // Temporarily add soldQty back so a product whose stock just hit 0 in this order still matches its active campaign
                    prod.QuantityInStock = (prod.QuantityInStock ?? 0) + soldQty;
                    var matchedCamp = activeCampaigns.FirstOrDefault(c => c.IsActive == true && PriceCalculationService.DoesCampaignMatchProductAndGroup(c, prod, custGroupId));
                    prod.QuantityInStock -= soldQty;

                    if (matchedCamp != null)
                    {
                        matchedCamp.UsedCount = (matchedCamp.UsedCount ?? 0) + soldQty;

                        if (!string.IsNullOrWhiteSpace(prod.ProductKey))
                        {
                            var qDict = CampaignQuotaHelper.Parse(matchedCamp.ProductQuotasJson);
                            if (qDict.TryGetValue(prod.ProductKey, out var qEntry))
                            {
                                qEntry.Sold += soldQty;
                                matchedCamp.ProductQuotasJson = CampaignQuotaHelper.Serialize(qDict);
                            }
                        }

                        if (matchedCamp.UsageLimit.HasValue && matchedCamp.UsageLimit.Value > 0 && matchedCamp.UsedCount >= matchedCamp.UsageLimit.Value)
                        {
                            matchedCamp.IsActive = false;
                        }
                        else if ((matchedCamp.AutoEndOnStockOut ?? true) &&
                                 string.Equals(matchedCamp.DiscountScope, "product", StringComparison.OrdinalIgnoreCase) &&
                                 !string.IsNullOrWhiteSpace(matchedCamp.ApplicableProducts))
                        {
                            var campProdKeys = matchedCamp.ApplicableProducts
                                .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                                .Select(k => k.Trim())
                                .Distinct()
                                .ToList();

                            if (campProdKeys.Any())
                            {
                                var qDictAfter = CampaignQuotaHelper.Parse(matchedCamp.ProductQuotasJson);
                                var campProds = await _context.Products
                                    .Where(p => p.ProductKey != null && campProdKeys.Contains(p.ProductKey))
                                    .ToListAsync();

                                bool anyAvailable = false;
                                foreach (var cp in campProds)
                                {
                                    bool hasStock = (cp.QuantityInStock ?? 0) > 0;
                                    bool underQuota = true;
                                    if (cp.ProductKey != null && qDictAfter.TryGetValue(cp.ProductKey, out var qe) && qe.Quota > 0)
                                    {
                                        underQuota = qe.Sold < qe.Quota;
                                    }
                                    if (hasStock && underQuota)
                                    {
                                        anyAvailable = true;
                                        break;
                                    }
                                }

                                if (!anyAvailable && campProds.Any())
                                {
                                    matchedCamp.IsActive = false;
                                }
                            }
                        }
                    }
                }
            }

            // 4. Create Payment Record (Pending)
            var payment = new Payment
            {
                OrderId = order.OrderId,
                Amount = order.TotalAmount,
                Currency = "TRY",
                PaymentMethod = model.SelectedPaymentMethod,
                PaymentDate = DateTime.Now,
                Status = model.SelectedPaymentMethod == "cari" ? "tamamlandı" : "bekliyor"
            };
            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            // 5. Handle B2B "Cari" (On Account) logic
            if (model.SelectedPaymentMethod == "cari" && userProfile.CustomerId.HasValue)
            {
                var account = await _context.CustomerAccounts.FirstOrDefaultAsync(a => a.CustomerId == userProfile.CustomerId);
                if (account != null)
                {
                    account.CurrentBalance -= order.TotalAmount; // Debt
                    _context.AccountTransactions.Add(new AccountTransaction
                    {
                        AccountId = account.AccountId,
                        TransactionType = "borc",
                        Amount = order.TotalAmount,
                        Description = $"Web Siparişi - Sipariş #{order.OrderId}",
                        TransactionDate = DateTime.Now,
                        PaymentId = payment.PaymentId
                    });
                }
            }

            // 6. Deactivate Cart
            cart.IsActive = false;
            cart.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Success"] = $"Siparişiniz başarıyla alındı! Sipariş No: #{order.OrderId}";
            return RedirectToAction("Success", new { id = order.OrderId });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError("", "Sipariş oluşturulurken bir hata oluştu: " + ex.Message);
            return await Index();
        }
    }

    public IActionResult Success(int id)
    {
        ViewBag.OrderId = id;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken] // Bankadan gelen istekte token olmaz
    [Route("Checkout/PaymentCallback")]
    public async Task<IActionResult> PaymentCallback(IFormCollection collection)
    {
        // 1. Bankadan gelen verileri oku (Simülasyon)
        string status = collection["status"]; // 'success' or 'fail'
        string orderIdStr = collection["orderId"];
        string transactionId = collection["transactionId"];

        if (int.TryParse(orderIdStr, out int orderId))
        {
            var order = await _context.Orders
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.OrderId == orderId);

            if (order != null)
            {
                var payment = order.Payments.FirstOrDefault();
                if (status == "success")
                {
                    // ÖDEME BAŞARILI
                    order.Status = "Confirmed";
                    if (payment != null)
                    {
                        payment.Status = "tamamlandı";
                        payment.TransactionId = transactionId;
                    }
                    await _context.SaveChangesAsync();
                    return RedirectToAction("Success", new { id = orderId });
                }
                else
                {
                    // ÖDEME BAŞARISIZ
                    order.Status = "Cancelled";
                    if (payment != null) payment.Status = "iptal";
                    await _context.SaveChangesAsync();
                    
                    TempData["Error"] = "3D Secure onayı alınamadı veya ödeme reddedildi.";
                    return RedirectToAction("Index");
                }
            }
        }

        return RedirectToAction("Index", "Home");
    }
}
