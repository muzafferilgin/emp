using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using EMP.Services;
using System.Security.Claims;

namespace EMP.Controllers;

[Authorize]
public class CartController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IPriceCalculationService _priceService;

    public CartController(ApplicationDbContext context, IPriceCalculationService priceService)
    {
        _context = context;
        _priceService = priceService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
        var cart = await GetOrCreateCartAsync(userId);
        
        var cartItems = await _context.CartItems
            .Include(i => i.Product)
            .Where(i => i.CartId == cart.CartId)
            .ToListAsync();

        // Sync latest B2B prices when cart is viewed
        foreach (var item in cartItems)
        {
            if (!string.IsNullOrEmpty(item.ProductKey))
            {
                var latestPrice = await _priceService.CalculatePriceAsync(item.ProductKey, userId);
                item.UnitPrice = latestPrice.DiscountedPrice;
                item.TaxRate = latestPrice.TaxRate;
            }
        }
        await _context.SaveChangesAsync();

        // Portal tasarımı: kredi limiti bilgisi (salt okunur, hata durumunda gösterilmez)
        try
        {
            if (int.TryParse(User.FindFirst("CustomerId")?.Value, out int portalCustId))
            {
                var portalCust = await _context.Customers.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CustomerId == portalCustId);
                if (portalCust != null && (portalCust.CreditLimit ?? 0m) > 0m)
                {
                    ViewBag.CreditLimit = portalCust.CreditLimit;
                    ViewBag.CurrentBalance = portalCust.CurrentBalance ?? 0m;
                }
            }
        }
        catch { }

        return View(cartItems);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(string productKey, int quantity = 1)
    {
        bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                      Request.ContentType?.Contains("application/json") == true;

        if (quantity < 1) quantity = 1;

        var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
        Cart cart;
        try
        {
            cart = await GetOrCreateCartAsync(userId);
        }
        catch (Exception ex)
        {
            if (isAjax) return Json(new { success = false, message = "Kullanıcı profili bulunamadı: " + ex.Message });
            TempData["Error"] = "Kullanıcı profili bulunamadı.";
            return RedirectToAction("Index", "Home");
        }

        var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == productKey);
        if (product == null)
        {
            // Auto-clone logic for storefront additions of global products
            var masterProduct = await _context.Products
                .FromSqlRaw("SELECT * FROM dbo.\"Products\"")
                .FirstOrDefaultAsync(p => p.ProductKey == productKey);

            if (masterProduct != null)
            {
                product = new Product
                {
                    ProductName = masterProduct.ProductName,
                    BrandName = masterProduct.BrandName,
                    ProductNumber = masterProduct.ProductNumber,
                    ProductKey = masterProduct.ProductKey,
                    AllSupplierId = masterProduct.AllSupplierId,
                    BasePrice = masterProduct.BasePrice ?? 1.00m,
                    BaseCurrency = masterProduct.BaseCurrency ?? "TRY",
                    IsActive = true,
                    IsDeleted = false,
                    CreatedAt = DateTime.Now,
                    IsAccessory = masterProduct.IsAccessory,
                    RatingStars = masterProduct.RatingStars,
                    AvgRating = masterProduct.AvgRating,
                    TotalRatings = masterProduct.TotalRatings,
                    ManufacturerId = masterProduct.ManufacturerId,
                    CleanedProductNumber = masterProduct.CleanedProductNumber,
                    QuantityInStock = 0
                };
                _context.Products.Add(product);
                await _context.SaveChangesAsync();
            }
        }

        if (product == null)
        {
            if (isAjax) return Json(new { success = false, message = "Ürün bulunamadı." });
            return NotFound();
        }

        // 1. Stock Check
        int stockAvailable = product.QuantityInStock ?? 0;
        if (stockAvailable < quantity)
        {
            string msg = stockAvailable <= 0 
                ? "Ürün şu anda stokta bulunmamaktadır." 
                : $"Yetersiz stok! Mevcut stok adedi: {stockAvailable}";
            if (isAjax) return Json(new { success = false, message = msg, availableStock = stockAvailable });
            TempData["Error"] = msg;
            return RedirectBackOrToCart(productKey);
        }

        // 2. Calculate correct B2B Price
        var priceResult = await _priceService.CalculatePriceAsync(productKey, userId);

        var existingItem = await _context.CartItems
            .FirstOrDefaultAsync(i => i.CartId == cart.CartId && i.ProductKey == productKey);

        if (existingItem != null)
        {
            // Update quantity with stock check
            if (stockAvailable < (existingItem.Quantity + quantity))
            {
                string msg = $"Sepetinizdeki miktar ({existingItem.Quantity}) ile eklenen miktar ({quantity}) mevcut stoku ({stockAvailable}) aşıyor!";
                if (isAjax) return Json(new { success = false, message = msg, availableStock = stockAvailable });
                TempData["Error"] = msg;
                return RedirectBackOrToCart(productKey);
            }

            existingItem.Quantity += quantity;
            existingItem.UnitPrice = priceResult.DiscountedPrice;
            existingItem.TaxRate = priceResult.TaxRate;
            existingItem.UpdatedAt = DateTime.Now;
        }
        else
        {
            var newItem = new CartItem
            {
                CartId = cart.CartId,
                ProductKey = productKey,
                Quantity = quantity,
                UnitPrice = priceResult.DiscountedPrice,
                TaxRate = priceResult.TaxRate,
                Currency = priceResult.Currency,
                AddedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                ExchangeRate = 1
            };
            _context.CartItems.Add(newItem);
        }

        await _context.SaveChangesAsync();

        // Calculate updated totals for dynamic header badge
        var allCartItems = await _context.CartItems.Where(i => i.CartId == cart.CartId).ToListAsync();
        int totalItemCount = allCartItems.Sum(i => i.Quantity ?? 0);
        decimal grandTotal = allCartItems.Sum(i => ((i.UnitPrice ?? 0) * (i.Quantity ?? 0)) * (1 + (i.TaxRate ?? 0) / 100));

        if (isAjax)
        {
            return Json(new
            {
                success = true,
                message = $"{product.ProductName} ({quantity} adet) sepete eklendi.",
                productName = product.ProductName,
                productNumber = product.ProductNumber,
                brandName = product.BrandName,
                quantity = quantity,
                cartItemCount = totalItemCount,
                cartTotal = grandTotal.ToString("N2") + " TL",
                cartTotalRaw = grandTotal
            });
        }

        TempData["Success"] = "Ürün sepete eklendi.";
        return RedirectBackOrToCart(productKey);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantityAjax(int cartItemId, int quantity)
    {
        if (quantity < 1)
        {
            return Json(new { success = false, message = "Miktar en az 1 olmalıdır." });
        }

        var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
        var cart = await GetOrCreateCartAsync(userId);

        var cartItem = await _context.CartItems
            .Include(i => i.Product)
            .FirstOrDefaultAsync(i => i.CartItemId == cartItemId && i.CartId == cart.CartId);

        if (cartItem == null)
        {
            return Json(new { success = false, message = "Sepet kalemi bulunamadı." });
        }

        // Stock check
        int stockAvailable = cartItem.Product?.QuantityInStock ?? 0;
        if (stockAvailable < quantity)
        {
            return Json(new
            {
                success = false,
                message = $"Yetersiz stok! En fazla {stockAvailable} adet alabilirsiniz.",
                maxStock = stockAvailable,
                currentQuantity = cartItem.Quantity
            });
        }

        // Recalculate price if needed
        if (!string.IsNullOrEmpty(cartItem.ProductKey))
        {
            var price = await _priceService.CalculatePriceAsync(cartItem.ProductKey, userId);
            cartItem.UnitPrice = price.DiscountedPrice;
            cartItem.TaxRate = price.TaxRate;
        }

        cartItem.Quantity = quantity;
        cartItem.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();

        // Calculate Line Totals
        decimal lineSubtotal = (cartItem.UnitPrice ?? 0) * quantity;
        decimal lineTax = lineSubtotal * ((cartItem.TaxRate ?? 0) / 100);
        decimal lineTotal = lineSubtotal + lineTax;

        // Calculate Cart Totals
        var allItems = await _context.CartItems.Where(i => i.CartId == cart.CartId).ToListAsync();
        decimal cartSubtotal = allItems.Sum(i => (i.UnitPrice ?? 0) * (i.Quantity ?? 0));
        decimal cartTax = allItems.Sum(i => ((i.UnitPrice ?? 0) * (i.Quantity ?? 0)) * ((i.TaxRate ?? 0) / 100));
        decimal cartGrandTotal = cartSubtotal + cartTax;
        int cartItemCount = allItems.Sum(i => i.Quantity ?? 0);

        return Json(new
        {
            success = true,
            lineSubtotal = lineSubtotal.ToString("N2") + " TL",
            lineTax = lineTax.ToString("N2") + " TL",
            lineTotal = lineTotal.ToString("N2") + " TL",
            cartSubtotal = cartSubtotal.ToString("N2") + " TL",
            cartTax = cartTax.ToString("N2") + " TL",
            cartGrandTotal = cartGrandTotal.ToString("N2") + " TL",
            cartGrandTotalRaw = cartGrandTotal,
            cartItemCount = cartItemCount,
            freeShippingThreshold = 1500m,
            freeShippingRemaining = Math.Max(0, 1500m - cartGrandTotal).ToString("N2") + " TL",
            isFreeShipping = cartGrandTotal >= 1500m
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveItemAjax(int cartItemId)
    {
        var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
        var cart = await GetOrCreateCartAsync(userId);

        var cartItem = await _context.CartItems
            .FirstOrDefaultAsync(i => i.CartItemId == cartItemId && i.CartId == cart.CartId);

        if (cartItem != null)
        {
            _context.CartItems.Remove(cartItem);
            await _context.SaveChangesAsync();
        }

        var allItems = await _context.CartItems.Where(i => i.CartId == cart.CartId).ToListAsync();
        decimal cartSubtotal = allItems.Sum(i => (i.UnitPrice ?? 0) * (i.Quantity ?? 0));
        decimal cartTax = allItems.Sum(i => ((i.UnitPrice ?? 0) * (i.Quantity ?? 0)) * ((i.TaxRate ?? 0) / 100));
        decimal cartGrandTotal = cartSubtotal + cartTax;
        int cartItemCount = allItems.Sum(i => i.Quantity ?? 0);

        return Json(new
        {
            success = true,
            isEmpty = !allItems.Any(),
            cartSubtotal = cartSubtotal.ToString("N2") + " TL",
            cartTax = cartTax.ToString("N2") + " TL",
            cartGrandTotal = cartGrandTotal.ToString("N2") + " TL",
            cartGrandTotalRaw = cartGrandTotal,
            cartItemCount = cartItemCount,
            freeShippingRemaining = Math.Max(0, 1500m - cartGrandTotal).ToString("N2") + " TL",
            isFreeShipping = cartGrandTotal >= 1500m
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearCart()
    {
        var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
        var cart = await GetOrCreateCartAsync(userId);

        var items = await _context.CartItems.Where(i => i.CartId == cart.CartId).ToListAsync();
        if (items.Any())
        {
            _context.CartItems.RemoveRange(items);
            await _context.SaveChangesAsync();
        }

        bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
        if (isAjax)
        {
            return Json(new { success = true, message = "Sepetiniz temizlendi.", cartItemCount = 0, cartGrandTotal = "0,00 TL" });
        }

        TempData["Success"] = "Sepetiniz başarıyla temizlendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> GetCartSummaryJson()
    {
        var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
        var cart = await GetOrCreateCartAsync(userId);

        var items = await _context.CartItems
            .Include(i => i.Product)
            .Where(i => i.CartId == cart.CartId)
            .ToListAsync();

        int itemCount = items.Sum(i => i.Quantity ?? 0);
        decimal totalAmount = items.Sum(i => ((i.UnitPrice ?? 0) * (i.Quantity ?? 0)) * (1 + (i.TaxRate ?? 0) / 100));

        return Json(new
        {
            itemCount = itemCount,
            totalAmount = totalAmount.ToString("N2") + " TL",
            totalAmountRaw = totalAmount,
            items = items.Select(i => new
            {
                cartItemId = i.CartItemId,
                productKey = i.ProductKey,
                productName = i.Product?.ProductName,
                productNumber = i.Product?.ProductNumber,
                brandName = i.Product?.BrandName,
                quantity = i.Quantity,
                unitPrice = i.UnitPrice?.ToString("N2") + " " + i.Currency,
                totalPrice = (((i.UnitPrice ?? 0) * (i.Quantity ?? 0)) * (1 + (i.TaxRate ?? 0) / 100)).ToString("N2") + " " + i.Currency
            })
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(int cartItemId, int quantity)
    {
        if (quantity < 1) return BadRequest();

        var cartItem = await _context.CartItems.Include(i => i.Product).FirstOrDefaultAsync(i => i.CartItemId == cartItemId);
        if (cartItem != null)
        {
            int stock = cartItem.Product?.QuantityInStock ?? 0;
            if (stock < quantity)
            {
                TempData["Error"] = $"Yetersiz stok! En fazla {stock} adet alabilirsiniz.";
                return RedirectToAction(nameof(Index));
            }

            cartItem.Quantity = quantity;
            cartItem.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveItem(int cartItemId)
    {
        var cartItem = await _context.CartItems.FindAsync(cartItemId);
        if (cartItem != null)
        {
            _context.CartItems.Remove(cartItem);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }

    private IActionResult RedirectBackOrToCart(string productKey)
    {
        string? referer = Request.Headers["Referer"];
        if (!string.IsNullOrEmpty(referer) && Uri.IsWellFormedUriString(referer, UriKind.RelativeOrAbsolute))
        {
            return Redirect(referer);
        }
        return RedirectToAction("Details", "Home", new { id = productKey });
    }

    private async Task<Cart> GetOrCreateCartAsync(int userId)
    {
        var profile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (profile == null) throw new Exception("User profile not found.");

        var cart = await _context.Carts
            .FirstOrDefaultAsync(c => c.UserId == profile.UserId && c.IsActive == true);

        if (cart == null)
        {
            cart = new Cart
            {
                UserId = profile.UserId,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                IsActive = true
            };
            _context.Carts.Add(cart);
            await _context.SaveChangesAsync();
        }

        return cart;
    }
}
