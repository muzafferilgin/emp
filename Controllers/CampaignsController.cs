using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using System.IO;

namespace EMP.Controllers;

public class BannerUploadDto
{
    public string? ImageBase64 { get; set; }
    public string? CampaignCode { get; set; }
}

[Authorize(Roles = "SuperAdmin,Admin")]
public class CampaignsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;

    public CampaignsController(ApplicationDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    [Route("Kampanyalar")]
    [Route("Campaigns")]
    [Route("Campaigns/Index")]
    public async Task<IActionResult> Index()
    {
        var discounts = await _context.Discounts
            .Include(d => d.DiscountCategories).ThenInclude(dc => dc.Category)
            .Include(d => d.DiscountBrands).ThenInclude(db => db.Manufacturer)
            .Include(d => d.DiscountCustomerGroups).ThenInclude(dg => dg.Group)
            .OrderByDescending(d => d.IsActive)
            .ThenByDescending(d => d.DiscountPriority)
            .ThenByDescending(d => d.DiscountId)
            .ToListAsync();

        // Automatically end active campaigns whose total quota or product stocks/quotas are exhausted
        bool anyDeactivated = false;
        foreach (var d in discounts.Where(x => x.IsActive == true && (x.AutoEndOnStockOut ?? true)))
        {
            if (d.UsageLimit.HasValue && d.UsageLimit.Value > 0 && (d.UsedCount ?? 0) >= d.UsageLimit.Value)
            {
                d.IsActive = false;
                anyDeactivated = true;
                continue;
            }

            if (string.Equals(d.DiscountScope, "product", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(d.ApplicableProducts))
            {
                var pKeys = ParseDelimitedList(d.ApplicableProducts, new[] { ",", ";", "||" });
                if (pKeys.Any())
                {
                    var quotas = CampaignQuotaHelper.Parse(d.ProductQuotasJson);
                    var stocks = await _context.Products
                        .AsNoTracking()
                        .Where(p => p.ProductKey != null && pKeys.Contains(p.ProductKey))
                        .Select(p => new { Key = p.ProductKey!, Stock = p.QuantityInStock ?? 0 })
                        .ToListAsync();

                    bool anyStillAvailable = false;
                    foreach (var st in stocks)
                    {
                        bool inStock = st.Stock > 0;
                        bool underQuota = true;
                        if (quotas.TryGetValue(st.Key, out var qe) && qe.Quota > 0)
                        {
                            underQuota = qe.Sold < qe.Quota;
                        }
                        if (inStock && underQuota)
                        {
                            anyStillAvailable = true;
                            break;
                        }
                    }

                    if (!anyStillAvailable && stocks.Any())
                    {
                        d.IsActive = false;
                        anyDeactivated = true;
                    }
                }
            }
        }
        if (anyDeactivated)
        {
            await _context.SaveChangesAsync();
        }

        ViewBag.CustomerGroups = await _context.CustomerGroups.ToListAsync();
        return View(discounts);
    }

    [HttpGet]
    public async Task<IActionResult> Create(string? template = null)
    {
        var model = new DiscountViewModel
        {
            ValidFrom = DateTime.Today,
            ValidTo = DateTime.Today.AddMonths(1),
            IsActive = true,
            IsAutoApply = true,
            DiscountPriority = 5,
            MinQuantity = 1,
            BadgeColor = "purple"
        };

        ApplyTemplatePreset(model, template);
        await PopulateLookupsAsync(model);
        return View("CampaignForm", model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var discount = await _context.Discounts
            .Include(d => d.DiscountCategories)
            .Include(d => d.DiscountBrands)
            .Include(d => d.DiscountCustomerGroups)
            .FirstOrDefaultAsync(d => d.DiscountId == id);

        if (discount == null) return NotFound();

        var selectedProductKeys = ParseDelimitedList(discount.ApplicableProducts, new[] { ",", ";", "||" });
        var selectedProductGroups = ParseProductGroups(discount.ApplicableProductGroups);

        var model = new DiscountViewModel
        {
            DiscountId = discount.DiscountId,
            DiscountCode = discount.DiscountCode,
            CampaignName = discount.CampaignName,
            Description = discount.Description,
            DiscountType = NormalizeDiscountType(discount.DiscountType),
            DiscountValue = discount.DiscountValue,
            SecondaryDiscountValue = discount.SecondaryDiscountValue,
            DiscountScope = discount.DiscountScope ?? "global",
            DiscountPriority = discount.DiscountPriority ?? 1,
            MinOrderAmount = discount.MinOrderAmount,
            MaxDiscountAmount = discount.MaxDiscountAmount,
            MinQuantity = discount.MinQuantity ?? 1,
            BuyQuantity = discount.BuyQuantity,
            PayQuantity = discount.PayQuantity,
            MaxUsagePerCustomer = discount.MaxUsagePerCustomer,
            ValidFrom = discount.ValidFrom ?? DateTime.Today,
            ValidTo = discount.ValidTo,
            UsageLimit = discount.UsageLimit,
            UsedCount = discount.UsedCount ?? 0,
            IsActive = discount.IsActive ?? true,
            IsAutoApply = discount.IsAutoApply ?? true,
            CanCombine = discount.CanCombine ?? false,
            CustomerTypeRestriction = discount.CustomerTypeRestriction,
            BadgeText = discount.BadgeText,
            BadgeColor = string.IsNullOrWhiteSpace(discount.BadgeColor) ? "purple" : discount.BadgeColor,
            BannerImageUrl = discount.BannerImageUrl,
            ShowOnBanner = discount.ShowOnBanner ?? false,
            BannerTargetUrl = discount.BannerTargetUrl,
            ProductQuotasJson = discount.ProductQuotasJson,
            AutoEndOnStockOut = discount.AutoEndOnStockOut ?? true,
            SelectedCategoryIds = discount.DiscountCategories
                .Where(c => c.CategoryId.HasValue)
                .Select(c => c.CategoryId!.Value)
                .ToList(),
            SelectedManufacturerIds = discount.DiscountBrands
                .Where(b => b.ManufacturerId.HasValue)
                .Select(b => b.ManufacturerId!.Value)
                .ToList(),
            SelectedCustomerGroupIds = discount.DiscountCustomerGroups
                .Where(g => g.GroupId.HasValue)
                .Select(g => g.GroupId!.Value)
                .ToList(),
            SelectedProductKeys = selectedProductKeys,
            SelectedProductGroups = selectedProductGroups
        };

        await PopulateLookupsAsync(model);

        if (selectedProductKeys.Any())
        {
            model.SelectedProductsDetails = await LoadProductsByKeysAsync(selectedProductKeys, discount.ProductQuotasJson);
        }

        return View("CampaignForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(52428800)]
    [RequestFormLimits(MultipartBodyLengthLimit = 52428800, ValueLengthLimit = 52428800)]
    public async Task<IActionResult> SaveCampaign(DiscountViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.DiscountCode))
        {
            model.DiscountCode = model.DiscountCode.Trim().ToUpperInvariant().Replace(" ", "_");
        }

        // Check duplicate code
        bool codeExists = await _context.Discounts
            .AnyAsync(d => d.DiscountCode == model.DiscountCode && d.DiscountId != model.DiscountId);
        if (codeExists)
        {
            ModelState.AddModelError("DiscountCode", "Bu kampanya / kupon kodu zaten kullanılıyor. Lütfen farklı bir kod belirleyin.");
        }

        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                Discount? discount;
                if (model.DiscountId > 0)
                {
                    discount = await _context.Discounts
                        .Include(d => d.DiscountCategories)
                        .Include(d => d.DiscountBrands)
                        .Include(d => d.DiscountCustomerGroups)
                        .FirstOrDefaultAsync(d => d.DiscountId == model.DiscountId);
                    if (discount == null) return NotFound();
                }
                else
                {
                    discount = new Discount
                    {
                        UsedCount = 0,
                        CreatedAt = DateTime.Now
                    };
                    _context.Discounts.Add(discount);
                }

                discount.DiscountCode = model.DiscountCode;
                discount.CampaignName = string.IsNullOrWhiteSpace(model.CampaignName) ? model.DiscountCode : model.CampaignName.Trim();
                discount.Description = model.Description?.Trim();
                discount.DiscountType = model.DiscountType;
                discount.DiscountValue = model.DiscountValue;
                discount.SecondaryDiscountValue = model.SecondaryDiscountValue;
                discount.DiscountScope = model.DiscountScope;
                discount.DiscountPriority = model.DiscountPriority;
                discount.MinOrderAmount = model.MinOrderAmount ?? 0m;
                discount.MaxDiscountAmount = model.MaxDiscountAmount;
                discount.MinQuantity = model.MinQuantity ?? 1;
                discount.BuyQuantity = model.BuyQuantity;
                discount.PayQuantity = model.PayQuantity;
                discount.MaxUsagePerCustomer = model.MaxUsagePerCustomer;
                discount.ValidFrom = model.ValidFrom;
                discount.ValidTo = model.ValidTo;
                discount.UsageLimit = model.UsageLimit;
                discount.IsActive = model.IsActive;
                discount.IsAutoApply = model.IsAutoApply;
                discount.CanCombine = model.CanCombine;
                discount.CustomerTypeRestriction = string.IsNullOrWhiteSpace(model.CustomerTypeRestriction) ? null : model.CustomerTypeRestriction;
                discount.BadgeText = model.BadgeText?.Trim();
                discount.BadgeColor = string.IsNullOrWhiteSpace(model.BadgeColor) ? "purple" : model.BadgeColor;

                // Handle Banner Upload or Generated Canvas Image
                if (model.BannerFile != null && model.BannerFile.Length > 0)
                {
                    discount.BannerImageUrl = await SaveFormFileBannerAsync(model.BannerFile, model.DiscountCode);
                    discount.ShowOnBanner = true;
                }
                else if (!string.IsNullOrWhiteSpace(model.GeneratedBannerBase64) && model.GeneratedBannerBase64.StartsWith("data:image/"))
                {
                    discount.BannerImageUrl = await SaveBase64BannerAsync(model.GeneratedBannerBase64, model.DiscountCode);
                    discount.ShowOnBanner = true;
                }
                else
                {
                    discount.BannerImageUrl = string.IsNullOrWhiteSpace(model.BannerImageUrl) ? discount.BannerImageUrl : model.BannerImageUrl.Trim();
                    discount.ShowOnBanner = model.ShowOnBanner;
                }

                // Serialize quick-lookup strings for products, product groups, categories, brands
                var cleanProductKeys = (model.SelectedProductKeys ?? new())
                    .Where(k => !string.IsNullOrWhiteSpace(k))
                    .Select(k => k.Trim())
                    .Distinct()
                    .ToList();
                discount.ApplicableProducts = cleanProductKeys.Any() ? string.Join(",", cleanProductKeys) : null;
                discount.AutoEndOnStockOut = model.AutoEndOnStockOut;

                // Merge & Save Per-Product Campaign Stock Quotas
                var existingQuotas = CampaignQuotaHelper.Parse(discount.ProductQuotasJson);
                var submittedQuotas = CampaignQuotaHelper.Parse(model.ProductQuotasJson);
                var finalQuotas = new Dictionary<string, ProductCampaignQuotaEntry>(StringComparer.OrdinalIgnoreCase);

                foreach (var pKey in cleanProductKeys)
                {
                    if (submittedQuotas.TryGetValue(pKey, out var subEntry))
                    {
                        int prevSold = existingQuotas.TryGetValue(pKey, out var exEntry) ? exEntry.Sold : subEntry.Sold;
                        finalQuotas[pKey] = new ProductCampaignQuotaEntry
                        {
                            Quota = Math.Max(0, subEntry.Quota),
                            Sold = Math.Max(0, prevSold)
                        };
                    }
                    else if (existingQuotas.TryGetValue(pKey, out var exOnly))
                    {
                        finalQuotas[pKey] = exOnly;
                    }
                }
                discount.ProductQuotasJson = CampaignQuotaHelper.Serialize(finalQuotas);

                var cleanProductGroups = (model.SelectedProductGroups ?? new())
                    .Where(g => !string.IsNullOrWhiteSpace(g))
                    .Select(g => g.Trim())
                    .Distinct()
                    .ToList();
                discount.ApplicableProductGroups = cleanProductGroups.Any() ? string.Join("||", cleanProductGroups) : null;

                var cleanCatIds = (model.SelectedCategoryIds ?? new()).Where(id => id > 0).Distinct().ToList();
                discount.ApplicableCategories = cleanCatIds.Any() ? string.Join(",", cleanCatIds) : null;

                var cleanBrandIds = (model.SelectedManufacturerIds ?? new()).Where(id => id > 0).Distinct().ToList();
                discount.ApplicableBrands = cleanBrandIds.Any() ? string.Join(",", cleanBrandIds) : null;

                if (string.IsNullOrWhiteSpace(model.BannerTargetUrl))
                {
                    discount.BannerTargetUrl = await BuildDefaultBannerTargetUrlAsync(
                        discount.DiscountScope,
                        cleanProductGroups,
                        cleanBrandIds,
                        cleanCatIds,
                        cleanProductKeys);
                }
                else
                {
                    discount.BannerTargetUrl = model.BannerTargetUrl.Trim();
                }

                // Save parent discount first so DiscountId is populated for new rows
                await _context.SaveChangesAsync();

                // Update Relations
                if (discount.DiscountCategories.Any())
                    _context.DiscountCategories.RemoveRange(discount.DiscountCategories);
                foreach (var catId in cleanCatIds)
                {
                    _context.DiscountCategories.Add(new DiscountCategory
                    {
                        DiscountId = discount.DiscountId,
                        CategoryId = catId
                    });
                }

                if (discount.DiscountBrands.Any())
                    _context.DiscountBrands.RemoveRange(discount.DiscountBrands);
                foreach (var brandId in cleanBrandIds)
                {
                    _context.DiscountBrands.Add(new DiscountBrand
                    {
                        DiscountId = discount.DiscountId,
                        ManufacturerId = brandId
                    });
                }

                if (discount.DiscountCustomerGroups.Any())
                    _context.DiscountCustomerGroups.RemoveRange(discount.DiscountCustomerGroups);
                var cleanGroupIds = (model.SelectedCustomerGroupIds ?? new()).Where(id => id > 0).Distinct().ToList();
                foreach (var groupId in cleanGroupIds)
                {
                    _context.DiscountCustomerGroups.Add(new DiscountCustomerGroup
                    {
                        DiscountId = discount.DiscountId,
                        GroupId = groupId
                    });
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = $"\"{discount.CampaignName}\" kampanyası başarıyla kaydedildi.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Kampanya kaydedilirken bir hata oluştu: " + (ex.InnerException?.Message ?? ex.Message));
            }
        }

        await PopulateLookupsAsync(model);
        if (model.SelectedProductKeys != null && model.SelectedProductKeys.Any())
        {
            model.SelectedProductsDetails = await LoadProductsByKeysAsync(model.SelectedProductKeys, model.ProductQuotasJson);
        }
        return View("CampaignForm", model);
    }

    [HttpGet]
    public async Task<IActionResult> SearchProducts(string? q, string? group = null)
    {
        var query = _context.Products.AsNoTracking().Where(p => !p.IsDeleted && p.ProductKey != null);

        if (!string.IsNullOrWhiteSpace(group))
        {
            query = query.Where(p => p.ProductGroup == group);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            string term = q.Trim();
            string cleanTerm = term.Replace(" ", "").Replace("-", "").Replace(".", "").ToUpperInvariant();
            query = query.Where(p =>
                EF.Functions.ILike(p.ProductName, $"%{term}%") ||
                (p.ProductNumber != null && EF.Functions.ILike(p.ProductNumber, $"%{term}%")) ||
                (p.CleanedProductNumber != null && p.CleanedProductNumber.Contains(cleanTerm)) ||
                (p.BrandName != null && EF.Functions.ILike(p.BrandName, $"%{term}%")) ||
                (p.ProductKey != null && EF.Functions.ILike(p.ProductKey, $"%{term}%")));
        }

        var items = await query
            .OrderByDescending(p => p.QuantityInStock ?? 0)
            .ThenBy(p => p.ProductName)
            .Take(24)
            .Select(p => new CampaignProductItemDto
            {
                ProductKey = p.ProductKey ?? "",
                ProductName = p.ProductName,
                ProductNumber = p.ProductNumber ?? "-",
                BrandName = p.BrandName ?? "-",
                ProductGroup = p.ProductGroup ?? "Genel Parça",
                BasePrice = p.BasePrice ?? 0m,
                Currency = p.BaseCurrency ?? "TRY",
                Stock = p.QuantityInStock ?? 0
            })
            .ToListAsync();

        return Json(new { success = true, items });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var discount = await _context.Discounts.FindAsync(id);
        if (discount == null)
        {
            return Json(new { success = false, message = "Kampanya bulunamadı." });
        }

        discount.IsActive = !(discount.IsActive ?? true);
        await _context.SaveChangesAsync();

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return Json(new
            {
                success = true,
                isActive = discount.IsActive == true,
                message = discount.IsActive == true ? "Kampanya aktif edildi." : "Kampanya pasife alındı."
            });
        }

        TempData["Success"] = discount.IsActive == true ? "Kampanya aktif edildi." : "Kampanya pasife alındı.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(52428800)]
    public async Task<IActionResult> UploadGeneratedBanner([FromBody] BannerUploadDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.ImageBase64) || !dto.ImageBase64.StartsWith("data:image/"))
        {
            return Json(new { success = false, message = "Geçersiz görsel verisi." });
        }

        try
        {
            var url = await SaveBase64BannerAsync(dto.ImageBase64, dto.CampaignCode ?? "BANNER");
            return Json(new
            {
                success = true,
                bannerUrl = url,
                message = "Kampanya banner görseli üretildi ve sisteme yüklendi."
            });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = "Görsel kaydedilirken hata oluştu: " + ex.Message });
        }
    }

    private async Task<string> SaveBase64BannerAsync(string base64Data, string? codePrefix)
    {
        int commaIndex = base64Data.IndexOf(',');
        string rawBase64 = commaIndex >= 0 ? base64Data[(commaIndex + 1)..] : base64Data;
        byte[] bytes = Convert.FromBase64String(rawBase64);

        string webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        string uploadDir = Path.Combine(webRoot, "uploads", "campaigns");
        Directory.CreateDirectory(uploadDir);

        string safeCode = string.IsNullOrWhiteSpace(codePrefix)
            ? "camp"
            : new string(codePrefix.Where(char.IsLetterOrDigit).Take(20).ToArray()).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(safeCode)) safeCode = "camp";

        string ext = base64Data.StartsWith("data:image/jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpg"
                   : base64Data.StartsWith("data:image/webp", StringComparison.OrdinalIgnoreCase) ? ".webp"
                   : ".png";
        string fileName = $"banner_{safeCode}_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..6]}{ext}";
        string fullPath = Path.Combine(uploadDir, fileName);
        await System.IO.File.WriteAllBytesAsync(fullPath, bytes);

        return $"/uploads/campaigns/{fileName}";
    }

    private async Task<string> SaveFormFileBannerAsync(IFormFile file, string? codePrefix)
    {
        string ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? ".png";
        var allowed = new[] { ".png", ".jpg", ".jpeg", ".webp", ".gif" };
        if (!allowed.Contains(ext)) ext = ".png";

        string webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        string uploadDir = Path.Combine(webRoot, "uploads", "campaigns");
        Directory.CreateDirectory(uploadDir);

        string safeCode = string.IsNullOrWhiteSpace(codePrefix)
            ? "camp"
            : new string(codePrefix.Where(char.IsLetterOrDigit).Take(20).ToArray()).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(safeCode)) safeCode = "camp";

        string fileName = $"banner_{safeCode}_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..6]}{ext}";
        string fullPath = Path.Combine(uploadDir, fileName);
        using (var stream = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        return $"/uploads/campaigns/{fileName}";
    }

    private async Task<string> BuildDefaultBannerTargetUrlAsync(
        string? scope,
        List<string> productGroups,
        List<int> brandIds,
        List<int> categoryIds,
        List<string> productKeys)
    {
        string sc = (scope ?? "global").ToLowerInvariant();
        if (sc == "product_group" && productGroups.Any())
        {
            return $"/Home/Search?query={Uri.EscapeDataString(productGroups.First())}";
        }
        if (sc == "brand" && brandIds.Any())
        {
            var firstBrand = await _context.Manufacturers
                .AsNoTracking()
                .Where(m => m.ManufacturerId == brandIds.First())
                .Select(m => m.CompanyName)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(firstBrand))
            {
                return $"/Home/Search?query=&brands={Uri.EscapeDataString(firstBrand)}";
            }
        }
        if (sc == "product" && productKeys.Any())
        {
            if (productKeys.Count == 1)
            {
                return $"/Home/Details/{Uri.EscapeDataString(productKeys.First())}";
            }
            var firstProd = await _context.Products
                .AsNoTracking()
                .Where(p => p.ProductKey == productKeys.First())
                .Select(p => p.ProductGroup ?? p.BrandName ?? p.ProductNumber)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(firstProd))
            {
                return $"/Home/Search?query={Uri.EscapeDataString(firstProd)}";
            }
        }
        if (sc == "category" && categoryIds.Any())
        {
            var firstCat = await _context.Categories
                .AsNoTracking()
                .Where(c => c.CategoryId == categoryIds.First())
                .Select(c => c.CategoryNameTr ?? c.CategoryNameEng)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(firstCat))
            {
                return $"/Home/Search?query={Uri.EscapeDataString(firstCat)}";
            }
        }
        return "/Home/Search?query=Filtre";
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicate(int id)
    {
        var source = await _context.Discounts
            .Include(d => d.DiscountCategories)
            .Include(d => d.DiscountBrands)
            .Include(d => d.DiscountCustomerGroups)
            .FirstOrDefaultAsync(d => d.DiscountId == id);

        if (source == null) return NotFound();

        string newCode = $"{source.DiscountCode}_KOPYA";
        int suffix = 2;
        while (await _context.Discounts.AnyAsync(d => d.DiscountCode == newCode))
        {
            newCode = $"{source.DiscountCode}_KOPYA{suffix++}";
        }

        var clone = new Discount
        {
            DiscountCode = newCode,
            CampaignName = (source.CampaignName ?? source.DiscountCode) + " (Kopya)",
            Description = source.Description,
            DiscountType = source.DiscountType,
            DiscountValue = source.DiscountValue,
            SecondaryDiscountValue = source.SecondaryDiscountValue,
            DiscountScope = source.DiscountScope,
            DiscountPriority = source.DiscountPriority,
            MinOrderAmount = source.MinOrderAmount,
            MaxDiscountAmount = source.MaxDiscountAmount,
            MinQuantity = source.MinQuantity,
            BuyQuantity = source.BuyQuantity,
            PayQuantity = source.PayQuantity,
            MaxUsagePerCustomer = source.MaxUsagePerCustomer,
            ValidFrom = DateTime.Today,
            ValidTo = DateTime.Today.AddMonths(1),
            UsageLimit = source.UsageLimit,
            UsedCount = 0,
            IsActive = false, // Start inactive so admin can review
            IsAutoApply = source.IsAutoApply,
            CanCombine = source.CanCombine,
            ApplicableCategories = source.ApplicableCategories,
            ApplicableProducts = source.ApplicableProducts,
            ApplicableProductGroups = source.ApplicableProductGroups,
            ApplicableBrands = source.ApplicableBrands,
            CustomerTypeRestriction = source.CustomerTypeRestriction,
            BadgeText = source.BadgeText,
            BadgeColor = source.BadgeColor,
            BannerImageUrl = source.BannerImageUrl,
            ShowOnBanner = source.ShowOnBanner,
            BannerTargetUrl = source.BannerTargetUrl,
            CreatedAt = DateTime.Now
        };

        _context.Discounts.Add(clone);
        await _context.SaveChangesAsync();

        foreach (var cat in source.DiscountCategories)
            _context.DiscountCategories.Add(new DiscountCategory { DiscountId = clone.DiscountId, CategoryId = cat.CategoryId });
        foreach (var brand in source.DiscountBrands)
            _context.DiscountBrands.Add(new DiscountBrand { DiscountId = clone.DiscountId, ManufacturerId = brand.ManufacturerId });
        foreach (var grp in source.DiscountCustomerGroups)
            _context.DiscountCustomerGroups.Add(new DiscountCustomerGroup { DiscountId = clone.DiscountId, GroupId = grp.GroupId });

        await _context.SaveChangesAsync();

        TempData["Success"] = $"\"{source.CampaignName ?? source.DiscountCode}\" kampanyası \"{newCode}\" koduyla kopyalandı.";
        return RedirectToAction(nameof(Edit), new { id = clone.DiscountId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var discount = await _context.Discounts
            .Include(d => d.DiscountCategories)
            .Include(d => d.DiscountBrands)
            .Include(d => d.DiscountCustomerGroups)
            .Include(d => d.DiscountApplications)
            .FirstOrDefaultAsync(d => d.DiscountId == id);

        if (discount != null)
        {
            string title = discount.CampaignName ?? discount.DiscountCode;
            if (discount.DiscountCategories.Any()) _context.DiscountCategories.RemoveRange(discount.DiscountCategories);
            if (discount.DiscountBrands.Any()) _context.DiscountBrands.RemoveRange(discount.DiscountBrands);
            if (discount.DiscountCustomerGroups.Any()) _context.DiscountCustomerGroups.RemoveRange(discount.DiscountCustomerGroups);
            if (discount.DiscountApplications.Any()) _context.DiscountApplications.RemoveRange(discount.DiscountApplications);

            _context.Discounts.Remove(discount);
            await _context.SaveChangesAsync();
            TempData["Success"] = $"\"{title}\" kampanyası silindi.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateLookupsAsync(DiscountViewModel model)
    {
        model.AvailableCategories = await _context.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Level)
            .ThenBy(c => c.CategoryNameTr)
            .Take(600)
            .ToListAsync();

        model.AvailableManufacturers = await _context.Manufacturers
            .AsNoTracking()
            .OrderByDescending(b => b.IsPopular)
            .ThenBy(b => b.CompanyName)
            .Take(500)
            .ToListAsync();

        model.AvailableGroups = await _context.CustomerGroups
            .AsNoTracking()
            .OrderBy(g => g.GroupId)
            .ToListAsync();

        // Load ProductGroups and enrich with product counts
        var dbProductGroups = await _context.ProductGroups
            .AsNoTracking()
            .OrderBy(pg => pg.GroupName)
            .ToListAsync();

        var groupCounts = await _context.Products
            .AsNoTracking()
            .Where(p => p.ProductGroup != null && p.ProductGroup != "")
            .GroupBy(p => p.ProductGroup!)
            .Select(g => new { GroupName = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.GroupName, x => x.Count);

        var summaryList = new List<ProductGroupSummaryDto>();
        foreach (var pg in dbProductGroups)
        {
            groupCounts.TryGetValue(pg.GroupName, out int cnt);
            summaryList.Add(new ProductGroupSummaryDto
            {
                GroupId = pg.GroupId,
                GroupName = pg.GroupName,
                GroupCode = pg.GroupCode,
                ProductCount = cnt
            });
        }

        // Include any ProductGroup from Products not yet in ProductGroups table
        foreach (var kv in groupCounts)
        {
            if (!summaryList.Any(s => string.Equals(s.GroupName, kv.Key, StringComparison.OrdinalIgnoreCase)))
            {
                summaryList.Add(new ProductGroupSummaryDto
                {
                    GroupId = 0,
                    GroupName = kv.Key,
                    GroupCode = "OTO",
                    ProductCount = kv.Value
                });
            }
        }

        model.AvailableProductGroups = summaryList
            .OrderByDescending(s => s.ProductCount)
            .ThenBy(s => s.GroupName)
            .ToList();
    }

    private async Task<List<CampaignProductItemDto>> LoadProductsByKeysAsync(List<string> keys, string? quotasJson = null)
    {
        var quotas = CampaignQuotaHelper.Parse(quotasJson);
        var list = await _context.Products
            .AsNoTracking()
            .Where(p => p.ProductKey != null && keys.Contains(p.ProductKey))
            .Select(p => new CampaignProductItemDto
            {
                ProductKey = p.ProductKey ?? "",
                ProductName = p.ProductName,
                ProductNumber = p.ProductNumber ?? "-",
                BrandName = p.BrandName ?? "-",
                ProductGroup = p.ProductGroup ?? "Genel Parça",
                BasePrice = p.BasePrice ?? 0m,
                Currency = p.BaseCurrency ?? "TRY",
                Stock = p.QuantityInStock ?? 0
            })
            .ToListAsync();

        foreach (var item in list)
        {
            if (quotas.TryGetValue(item.ProductKey, out var qEntry))
            {
                item.CampaignQuota = qEntry.Quota > 0 ? qEntry.Quota : null;
                item.SoldQuantity = qEntry.Sold;
            }
        }

        return list;
    }

    private static string NormalizeDiscountType(string? rawType)
    {
        if (string.IsNullOrWhiteSpace(rawType)) return "yüzde";
        var lower = rawType.Trim().ToLowerInvariant();
        if (lower.Contains("yüz") || lower.Contains("yuz") || lower.Contains("yz") || lower == "percentage")
            return "yüzde";
        return lower;
    }

    private static List<string> ParseDelimitedList(string? raw, string[] separators)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new List<string>();
        return raw.Split(separators, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToList();
    }

    private static List<string> ParseProductGroups(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new List<string>();
        if (raw.Contains("||"))
        {
            return raw.Split("||", StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Distinct()
                .ToList();
        }
        // Fallback for legacy comma-separated groups while preserving "Filtre, kabin havası" etc.
        var knownCommas = new[]
        {
            "Filtre, kabin havası",
            "Fren balata seti, diskli fren",
            "Hidrolik filtre, otomatik şanzıman",
            "Hava kurutucusu kartuşu, basınçlı hava sistemi",
            "Filtre, üre çözeltisi",
            "Filtre, çalışma hidroliği",
            "Filtre, motor bloğu hava tahliyesi",
            "Hidrolik filtre, direksiyon",
            "Yağ ayırıcısı, motor bloğu hava tahliyesi"
        };
        var result = new List<string>();
        string temp = raw;
        foreach (var kc in knownCommas)
        {
            if (temp.Contains(kc, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(kc);
                temp = temp.Replace(kc, "", StringComparison.OrdinalIgnoreCase);
            }
        }
        foreach (var part in temp.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = part.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed))
                result.Add(trimmed);
        }
        return result.Distinct().ToList();
    }

    private static void ApplyTemplatePreset(DiscountViewModel model, string? template)
    {
        if (string.IsNullOrWhiteSpace(template)) return;
        switch (template.ToLowerInvariant())
        {
            case "product_group_percent":
                model.CampaignName = "Periyodik Bakım & Filtre Grubu %15 İndirim Kampanyası";
                model.DiscountCode = "BAKIMGRUP15";
                model.Description = "Seçili filtre ve fren balata ürün gruplarında tüm müşterilerimize özel %15 sezon indirimi.";
                model.DiscountType = "yüzde";
                model.DiscountValue = 15;
                model.DiscountScope = "product_group";
                model.BadgeText = "%15 GRUP İNDİRİMİ";
                model.BadgeColor = "purple";
                model.SelectedProductGroups = new List<string> { "Hava filtresi", "Yağ filtresi", "Yakıt filtresi" };
                break;

            case "buy_x_pay_y":
                model.CampaignName = "Sarf & Bakım Parçalarında 10 Al 9 Öde Koli Kampanyası";
                model.DiscountCode = "KOLI10AL9";
                model.Description = "Aynı üründen veya seçili gruptan 10 adet alımda 1 adet bedelsiz (10 Al 9 Öde) avantajı.";
                model.DiscountType = "x_al_y_ode";
                model.DiscountValue = 10;
                model.BuyQuantity = 10;
                model.PayQuantity = 9;
                model.MinQuantity = 10;
                model.DiscountScope = "product_group";
                model.BadgeText = "10 AL 9 ÖDE";
                model.BadgeColor = "rose";
                model.SelectedProductGroups = new List<string> { "Hava filtresi", "Yağ filtresi" };
                break;

            case "b2b_cascade":
                model.CampaignName = "Bayi & VIP Carilere Özel %15 + %5 Kaskad İskonto";
                model.DiscountCode = "BAYIKASKAD15_5";
                model.Description = "Bayi ve Altın/Platin müşteri gruplarımıza özel liste fiyatı üzerinden %15 + %5 kademeli B2B iskonto.";
                model.DiscountType = "yüzde";
                model.DiscountValue = 15;
                model.SecondaryDiscountValue = 5;
                model.DiscountScope = "customer_group";
                model.CustomerTypeRestriction = "Bayi";
                model.BadgeText = "BAYİ %15+%5";
                model.BadgeColor = "amber";
                break;

            case "product_spotlight":
                model.CampaignName = "Seçili Stok Ürünlerinde %20 Stok Eritme Fırsatı";
                model.DiscountCode = "STOKFIRSAT20";
                model.Description = "Seçili stok kartlarında sınırlı süre ve stokla geçerli %20 ekstra ürün bazlı indirim.";
                model.DiscountType = "yüzde";
                model.DiscountValue = 20;
                model.DiscountScope = "product";
                model.BadgeText = "%20 STOK FIRSATI";
                model.BadgeColor = "emerald";
                break;

            case "cart_threshold":
                model.CampaignName = "5.000 TL Üzeri Siparişlerde 500 TL Anında Sepet İndirimi";
                model.DiscountCode = "SEPET500";
                model.Description = "5.000 TL ve üzeri alışverişlerinizde sepette anında 500 TL sabit tutar indirimi.";
                model.DiscountType = "sabit";
                model.DiscountValue = 500;
                model.MinOrderAmount = 5000;
                model.DiscountScope = "global";
                model.BadgeText = "500 TL İNDİRİM";
                model.BadgeColor = "sky";
                break;
        }
    }
}
