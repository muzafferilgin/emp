using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;

namespace EMP.Controllers;

[Authorize(Roles = "SuperAdmin,Admin")]
public class StockController : Controller
{
    private readonly ApplicationDbContext _context;

    public StockController(ApplicationDbContext context)
    {
        _context = context;
    }

    [Route("Stok/Hareketler")]
    public async Task<IActionResult> Index()
    {
        var movements = await _context.StockMovements
            .Include(m => m.Product)
            .Include(m => m.Supplier)
            .Include(m => m.Warehouse)
            .Include(m => m.Shelf)
            .OrderByDescending(m => m.MovementDate)
            .Take(100)
            .ToListAsync();
        return View(movements);
    }

    [HttpGet]
    public async Task<IActionResult> GetRaflarByDepo(int warehouseId)
    {
        var shelves = await _context.SupplierWarehouseShelves
            .Where(s => s.WarehouseId == warehouseId)
            .OrderBy(s => s.ShelfName)
            .Select(s => new { s.ShelfId, s.ShelfName })
            .ToListAsync();
        return Json(shelves);
    }

    [HttpGet]
    public async Task<IActionResult> Create(string type = "Giriş", string? productKey = null)
    {
        var vendors = await _context.Customers
            .Where(c => c.CariType == "Vendor" || c.CariType == "Both")
            .OrderBy(c => c.CompanyName)
            .ToListAsync();
        var mappedSuppliers = vendors.Select(v => new Supplier
        {
            SupplierId = v.CustomerId,
            SupplierName = v.CompanyName
        }).ToList();

        var model = new CreateStockMovementViewModel
        {
            MovementType = type,
            Products = await _context.Products.OrderBy(p => p.ProductName).Take(50).ToListAsync(),
            Suppliers = mappedSuppliers,
            Customers = await _context.Customers.ToListAsync(),
            CashDesks = await _context.CashDesks.Where(d => d.IsActive).ToListAsync(),
            Warehouses = await _context.SupplierWarehouses.OrderBy(w => w.WarehouseName).ToListAsync()
        };

        if (!string.IsNullOrEmpty(productKey))
        {
            model.ProductKey = productKey;
            
            // Try local first, then master catalog
            var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == productKey);
            if (product == null)
            {
                product = await _context.Products
                    .FromSqlRaw("SELECT * FROM dbo.\"Products\"")
                    .FirstOrDefaultAsync(p => p.ProductKey == productKey);
            }
            
            if (product != null)
            {
                ViewBag.PreselectedProductKey = productKey;
                ViewBag.PreselectedProductText = $"{product.ProductNumber} - {product.ProductName} ({product.BrandName})";
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateStockMovementViewModel model)
    {
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == model.ProductKey);
            if (product == null)
            {
                var masterProduct = await _context.Products
                    .FromSqlRaw("SELECT * FROM dbo.\"Products\"")
                    .FirstOrDefaultAsync(p => p.ProductKey == model.ProductKey);
                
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

            if (product == null) return NotFound();

            int prevStock = product.QuantityInStock ?? 0;
            int change = (model.MovementType == "Giriş" || model.MovementType == "Devir") ? model.Quantity : -model.Quantity;
            int newStock = prevStock + change;

            // 1. Stok Hareketini Kaydet
            var movement = new StockMovement
            {
                ProductKey = model.ProductKey,
                MovementType = model.MovementType,
                Quantity = model.Quantity,
                UnitCost = model.UnitCost,
                Currency = model.Currency,
                SupplierId = model.SupplierId,
                CustomerId = model.CustomerId,
                PaymentMethod = model.PaymentMethod,
                PreviousStock = prevStock,
                NewStock = newStock,
                MovementDate = DateTime.Now,
                Notes = model.Notes,
                WarehouseId = model.WarehouseId,
                ShelfId = model.ShelfId
            };
            _context.StockMovements.Add(movement);
            await _context.SaveChangesAsync(); // ID almak için

            // 2. Ürün Stok Miktarını ve Depo/Raf Envanterini Güncelle
            product.QuantityInStock = newStock;

            int targetWarehouseId = model.WarehouseId ?? 1;
            int? targetShelfId = model.ShelfId;
            var targetInv = await _context.Inventories.FirstOrDefaultAsync(i =>
                i.ProductKey == product.ProductKey &&
                i.WarehouseId == targetWarehouseId &&
                (targetShelfId == null || i.ShelfId == targetShelfId));

            if (targetInv != null)
            {
                targetInv.StockQuantity = Math.Max(0, (targetInv.StockQuantity ?? 0) + change);
            }
            else
            {
                targetInv = new Inventory
                {
                    ProductKey = product.ProductKey,
                    WarehouseId = targetWarehouseId,
                    ShelfId = targetShelfId ?? 1,
                    StockQuantity = Math.Max(0, change),
                    ReorderLevel = 5
                };
                _context.Inventories.Add(targetInv);
            }

            // 3. Finansal İlişki: CARİ HAREKET
            decimal totalAmount = model.Quantity * model.UnitCost;

            if (model.MovementType == "Giriş" && model.SupplierId.HasValue && model.PaymentMethod == "Cari")
            {
                // Tedarikçiye borçlandık - Supplier cari hareket kaydı
                var cariTransaction = new AccountTransaction
                {
                    StockMovementId = movement.MovementId,
                    TransactionType = "Credit", // Tedarikçi bizden alacaklı
                    Amount = totalAmount,
                    Currency = model.Currency,
                    Description = $"Stok Alımı (Giriş): {product.ProductName} ({model.Quantity} {product.QuantityUnit})",
                    TransactionDate = DateTime.Now
                };
                _context.AccountTransactions.Add(cariTransaction);
            }

            if (model.MovementType != "Devir" && model.CustomerId.HasValue && model.PaymentMethod == "Cari")
            {
                var customerAccount = await _context.CustomerAccounts.FirstOrDefaultAsync(a => a.CustomerId == model.CustomerId && a.Currency == model.Currency);
                if (customerAccount != null)
                {
                    var cariTransaction = new AccountTransaction
                    {
                        AccountId = customerAccount.AccountId,
                        StockMovementId = movement.MovementId,
                        TransactionType = model.MovementType == "Giriş" ? "Credit" : "Debit",
                        Amount = totalAmount,
                        Currency = model.Currency,
                        Description = $"Stok {model.MovementType}: {product.ProductName} ({model.Quantity} {product.QuantityUnit})",
                        TransactionDate = DateTime.Now
                    };
                    _context.AccountTransactions.Add(cariTransaction);

                    // Bakiye güncelleme
                    if (cariTransaction.TransactionType == "Credit") customerAccount.CurrentBalance += totalAmount;
                    else customerAccount.CurrentBalance -= totalAmount;
                }
            }

            // 4. Finansal İlişki: KASA HAREKETİ (Eğer Nakit ise)
            if (model.MovementType != "Devir" && model.PaymentMethod == "Nakit" && model.CashDeskId.HasValue)
            {
                var desk = await _context.CashDesks.FindAsync(model.CashDeskId.Value);
                if (desk != null)
                {
                    var cashTransaction = new CashTransaction
                    {
                        CashDeskId = desk.CashDeskId,
                        StockMovementId = movement.MovementId,
                        TransactionType = model.MovementType == "Giriş" ? "Out" : "In", // Alımda (Giriş) para çıkar, Satışta (Çıkış) girer
                        Amount = totalAmount,
                        Description = $"Stok {model.MovementType} Ödemesi: {product.ProductName} ({model.Quantity} adet)",
                        TransactionDate = DateTime.Now,
                        ReferenceType = "StockMovement"
                    };
                    _context.CashTransactions.Add(cashTransaction);

                    if (cashTransaction.TransactionType == "In") desk.CurrentBalance += totalAmount;
                    else desk.CurrentBalance -= totalAmount;
                }
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Success"] = "Stok hareketi ve finansal kayıtlar başarıyla oluşturuldu.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError("", "Hata oluştu: " + ex.Message);
        }

        // Error path: reload lookups
        var vendors = await _context.Customers
            .Where(c => c.CariType == "Vendor" || c.CariType == "Both")
            .OrderBy(c => c.CompanyName)
            .ToListAsync();
        var mappedSuppliers = vendors.Select(v => new Supplier
        {
            SupplierId = v.CustomerId,
            SupplierName = v.CompanyName
        }).ToList();

        model.Products = await _context.Products.OrderBy(p => p.ProductName).Take(50).ToListAsync();
        model.Suppliers = mappedSuppliers;
        model.Customers = await _context.Customers.ToListAsync();
        model.CashDesks = await _context.CashDesks.Where(d => d.IsActive).ToListAsync();
        model.Warehouses = await _context.SupplierWarehouses.OrderBy(w => w.WarehouseName).ToListAsync();
        return View(model);
    }
}
