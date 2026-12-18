using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authorization;
using EMP.Data;
using EMP.Models;
using EMP.Services;
using EMP.Services.External;

namespace EMP.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly ApplicationDbContext _context;
    private readonly IPriceCalculationService _priceService;
    private readonly ICatalogService _catalogService;
    private readonly IWebHostEnvironment _env;

    private static readonly string StorefrontProductsUnionSql = @"
        SELECT 
            m.""productId"", m.""ProTypeId"", m.""productName"", m.""proDescription"", 
            0 AS ""quantityInStock"", 
            m.base_price, m.base_currency, m.""tax_rateId"", m.""CategoryIds"", m.""GroupID"", 
            m.""ManufacturerID"", m.""AllSupplierId"", m.""brandName"", m.""ProductNumber"", 
            m.""CleanedProductNumber"", 
            m.""productKey"", m.""product_key"", m.""ProductGroup"", m.""ProductGroupDescription"", m.""PackagingUnit"", 
            m.""QuantityPerPackagingUnit"", m.""Status"", m.is_active, m.is_deleted, m.ean_number, 
            m.is_accessory, m.""IsInTdc"", m.""CloneProductKey"", m.""ratingStars"", m.""ratingCounts"", 
            m.avg_rating, m.total_ratings, m.""QuantityUnit"", m.created_at
        FROM dbo.""Products"" m
        LEFT JOIN ""Products"" t ON m.product_key = t.product_key
        WHERE t.product_key IS NULL
        UNION ALL
        SELECT 
            ""productId"", ""ProTypeId"", ""productName"", ""proDescription"", 
            ""quantityInStock"", 
            base_price, base_currency, ""tax_rateId"", ""CategoryIds"", ""GroupID"", 
            ""ManufacturerID"", ""AllSupplierId"", ""brandName"", ""ProductNumber"", 
            ""CleanedProductNumber"", 
            ""productKey"", ""product_key"", ""ProductGroup"", ""ProductGroupDescription"", ""PackagingUnit"",  
            ""QuantityPerPackagingUnit"", ""Status"", is_active, is_deleted, ean_number, 
            is_accessory, ""IsInTdc"", ""CloneProductKey"", ""ratingStars"", ""ratingCounts"", 
            avg_rating, total_ratings, ""QuantityUnit"", created_at
        FROM ""Products""";

    public HomeController(ILogger<HomeController> logger, ApplicationDbContext context, IPriceCalculationService priceService, ICatalogService catalogService, IWebHostEnvironment env)
    {
        _logger = logger;
        _context = context;
        _priceService = priceService;
        _catalogService = catalogService;
        _env = env;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.VehicleTypes = await _context.VehicleTypes.Where(t => t.IsActive != false).ToListAsync();
        var brands = await _catalogService.GetManufacturersAsync(1); // Default to PC
        var now = DateTime.Now;
        ViewBag.BannerCampaigns = await _context.Discounts
            .AsNoTracking()
            .Where(d => d.IsActive == true
                && d.ShowOnBanner == true
                && d.BannerImageUrl != null
                && d.BannerImageUrl != ""
                && (d.ValidFrom == null || d.ValidFrom <= now)
                && (d.ValidTo == null || d.ValidTo >= now.Date))
            .OrderByDescending(d => d.DiscountPriority ?? 1)
            .ThenByDescending(d => d.DiscountId)
            .ToListAsync();
        ViewBag.Brands = brands;
        return View();
    }

    /// <summary>
    /// Anasayfa kartlarındaki parça numaralarını gerçek ürün anahtarına çevirir (sepete ekle için).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ResolveKeys(string? codes)
    {
        var list = (codes ?? "")
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct()
            .Take(40)
            .ToList();
        if (list.Count == 0) return Json(new List<object>());

        var rows = await _context.Products
            .FromSqlRaw(StorefrontProductsUnionSql)
            .AsNoTracking()
            .Where(p => p.ProductNumber != null && list.Contains(p.ProductNumber) && p.ProductKey != null)
            .Select(p => new { p.ProductNumber, p.ProductKey, p.QuantityInStock })
            .ToListAsync();

        var result = rows
            .GroupBy(r => r.ProductNumber)
            .Select(g => g.OrderByDescending(x => x.QuantityInStock ?? 0).First())
            .Select(r => new { code = r.ProductNumber, key = r.ProductKey, stock = r.QuantityInStock ?? 0 })
            .ToList();
        return Json(result);
    }

    /// <summary>
    /// Anasayfa kart şeritleri için gerçek ürünler (tekrar sipariş, fırsatlar, yeni gelenler, popüler, starline).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ForYouProducts(string? tab)
    {
        try
        {
            tab = (tab ?? "tekrar").ToLowerInvariant();
            int userId = int.TryParse(User.FindFirst("UserId")?.Value, out var uid) ? uid : 0;
            var src = _context.Products.FromSqlRaw(StorefrontProductsUnionSql).AsNoTracking()
                .Where(p => p.ProductKey != null && p.ProductNumber != null);

            List<Product> picked = new();

            if (tab == "tekrar" && userId > 0)
            {
                var keys = await _context.OrderItems.AsNoTracking()
                    .Where(i => i.ProductKey != null && i.Order != null && i.Order.UserId == userId)
                    .GroupBy(i => i.ProductKey!)
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.Key)
                    .Take(10)
                    .ToListAsync();
                if (keys.Count > 0)
                    picked = await src.Where(p => keys.Contains(p.ProductKey!)).Take(10).ToListAsync();
            }
            else if (tab == "populer")
            {
                var since = DateTime.Now.AddDays(-90);
                var keys = await _context.OrderItems.AsNoTracking()
                    .Where(i => i.ProductKey != null && i.Order != null && i.Order.OrderDate >= since)
                    .GroupBy(i => i.ProductKey!)
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.Key)
                    .Take(10)
                    .ToListAsync();
                if (keys.Count > 0)
                    picked = await src.Where(p => keys.Contains(p.ProductKey!)).Take(10).ToListAsync();
            }
            else if (tab == "starline")
            {
                // Yalnızca Starline markalı ürünler (marka adı veya üretici adı); stoktakiler önce
                picked = await src.Where(p => (p.BrandName != null && EF.Functions.ILike(p.BrandName, "%starline%"))
                                           || (p.Manufacturer != null && EF.Functions.ILike(p.Manufacturer.CompanyName, "%starline%")))
                    .OrderByDescending(p => (p.QuantityInStock ?? 0) > 0).ThenByDescending(p => p.QuantityInStock).Take(10).ToListAsync();
                if (picked.Count == 0) return Json(new List<object>());
            }
            else if (tab == "yeni")
            {
                picked = await src.Where(p => (p.QuantityInStock ?? 0) > 0)
                    .OrderByDescending(p => p.CreatedAt).Take(10).ToListAsync();
            }
            else if (tab == "kampanya")
            {
                // Kampanyalar sayfası: geçerli kampanyası olan markaların ürünleri (stoktakiler önce)
                var nowK = DateTime.Now;
                var campBrands = await _context.Discounts.AsNoTracking()
                    .Where(d => d.IsActive == true && (d.ValidFrom == null || d.ValidFrom <= nowK) && (d.ValidTo == null || d.ValidTo >= nowK))
                    .SelectMany(d => d.DiscountBrands.Where(b => b.Manufacturer != null).Select(b => b.Manufacturer!.ShortName ?? b.Manufacturer!.CompanyName))
                    .Distinct().ToListAsync();
                var lowBrands = campBrands.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim().ToLower()).Distinct().ToList();
                if (lowBrands.Count == 0) return Json(new List<object>());
                picked = await src.Where(p => p.BrandName != null && lowBrands.Contains(p.BrandName.ToLower()))
                    .OrderByDescending(p => (p.QuantityInStock ?? 0) > 0).ThenByDescending(p => p.QuantityInStock).Take(120).ToListAsync();
                if (picked.Count == 0) return Json(new List<object>());
            }
            else if (tab == "firsatlar")
            {
                var cand = await src.Where(p => (p.QuantityInStock ?? 0) > 0)
                    .OrderByDescending(p => p.CreatedAt).Take(60).ToListAsync();
                foreach (var c in cand)
                {
                    var pr = await _priceService.CalculatePriceAsync(c.ProductKey!, userId);
                    if (pr.BasePrice > 0 && pr.DiscountedPrice < pr.BasePrice) picked.Add(c);
                    if (picked.Count >= 10) break;
                }
            }

            if (picked.Count == 0)
            {
                picked = await src.Where(p => (p.QuantityInStock ?? 0) > 0)
                    .OrderByDescending(p => p.QuantityInStock).Take(10).ToListAsync();
            }

            var vm = await BuildProductListViewModel(picked, "");
            var tr = new System.Globalization.CultureInfo("tr-TR");
            var whList = vm.Warehouses.Take(3).ToList();
            var since7 = DateTime.Now.AddDays(-7);
            var pkeys = vm.Products.Select(x => x.ProductKey).Where(k => k != null).ToList();
            var demand = await _context.OrderItems.AsNoTracking()
                .Where(i => i.ProductKey != null && pkeys.Contains(i.ProductKey) && i.Order != null && i.Order.OrderDate >= since7)
                .GroupBy(i => i.ProductKey!)
                .Select(g => new { Key = g.Key, N = g.Select(x => x.OrderId).Distinct().Count() })
                .ToListAsync();

            var groupOf = picked.Where(p => p.ProductKey != null).GroupBy(p => p.ProductKey!).ToDictionary(g => g.Key, g => g.First().ProductGroupDescription);
            var createdOf = picked.Where(p => p.ProductKey != null).GroupBy(p => p.ProductKey!).ToDictionary(g => g.Key, g => (DateTime?)g.First().CreatedAt);
            var result = vm.Products.Select(x =>
            {
                var cur = (x.Price?.Currency ?? "TRY").ToUpperInvariant();
                var sym = cur == "TRY" ? "₺" : cur == "EUR" ? "€" : cur == "USD" ? "$" : cur;
                var baseP = x.Price?.BasePrice ?? 0m;
                var net = x.Price?.DiscountedPrice ?? 0m;
                var gross = x.Price?.FinalTotalPrice ?? 0m;
                var disc = baseP > 0 ? (int)Math.Round((double)((baseP - net) / baseP * 100)) : 0;
                var wh = whList.Select(w =>
                {
                    var q = x.WarehouseStocks.TryGetValue(w.WarehouseId, out var v) ? v : 0;
                    return q >= 5 ? "ok" : q > 0 ? "low" : "none";
                }).ToList();
                var name = x.ProductName ?? "";
                var up = name.ToUpper(tr);
                var icon = up.Contains("FİLTRE") ? "filter"
                    : (up.Contains("FREN") || up.Contains("BALATA") || up.Contains("DİSK")) ? "brake"
                    : up.Contains("YAĞ") ? "oil"
                    : (up.Contains("AMORTİSÖR") || up.Contains("SÜSPANSİYON")) ? "susp"
                    : (up.Contains("RULMAN") || up.Contains("VOLAN") || up.Contains("DEBRİYAJ")) ? "bearing"
                    : (up.Contains("MOTOR") || up.Contains("TRİGER") || up.Contains("PİSTON")) ? "engine"
                    : "bolt";
                var tint = icon == "filter" ? "tint-blue" : icon == "brake" ? "tint-pink" : icon == "oil" ? "tint-amber" : icon == "susp" ? "tint-mint" : "tint-purple";
                var d = demand.FirstOrDefault(z => z.Key == x.ProductKey);
                var hasImg = !string.IsNullOrEmpty(x.ImageUrl) && x.ImageUrl != "/images/no-image.png";
                var badges = new List<string>();
                if (disc > 0) badges.Add("kampanya");
                if (tab == "yeni") badges.Add("yeni");
                var brand = string.IsNullOrWhiteSpace(x.BrandName) ? "LOKAL" : x.BrandName;
                return new
                {
                    key = x.ProductKey,
                    code = x.ProductNumber,
                    name = up,
                    title = name,
                    brand = brand,
                    brandLabel = brand,
                    slug = System.Text.RegularExpressions.Regex.Replace(brand.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-'),
                    stock = x.QuantityInStock ?? 0,
                    img = hasImg ? x.ImageUrl : null,
                    desc = (x.Criteria != null && x.Criteria.Count > 0) ? x.Criteria[0] : "",
                    badges,
                    demand = d?.N ?? 0,
                    wh,
                    whNames = whList.Select(w => w.WarehouseName).ToList(),
                    list = baseP.ToString("N2", tr),
                    disc,
                    net = net.ToString("N2", tr),
                    gross = gross.ToString("N2", tr),
                    cur = sym,
                    tint,
                    icon,
                    group = groupOf.TryGetValue(x.ProductKey ?? "", out var gdesc) ? gdesc : null,
                    isNew = createdOf.TryGetValue(x.ProductKey ?? "", out var cdt) && cdt.HasValue && cdt.Value >= DateTime.Now.AddDays(-30)
                };
            }).ToList();

            if (tab == "kampanya")
            {
                var onlyDisc = result.Where(r => r.disc > 0).ToList();
                return Json(onlyDisc.Count > 0 ? onlyDisc : result);
            }
            return Json(result);
        }
        catch (Exception)
        {
            return Json(new List<object>());
        }
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        string query, 
        int? numberType = 10, 
        string? brands = null, 
        string? categories = null, 
        int page = 1, 
        int pageSize = 12,
        string? stock = null,
        int? warehouse = null,
        string? sort = null,
        bool bought = false,
        bool ext = false)
    {
        try
        {
            query = query ?? "";
            // Arama/filtre yoksa: portal "Ürün Arama" varsayılan listesi (stoktaki ürünler)
            bool defaultListing = string.IsNullOrWhiteSpace(query) && string.IsNullOrWhiteSpace(brands) && string.IsNullOrWhiteSpace(categories);

        string cleanedQuery = "";
        string term = "";
        string cleanTerm = "";
        if (!string.IsNullOrWhiteSpace(query))
        {
            query = query.Trim();
            term = query.ToLower();
            cleanedQuery = query.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").ToUpper();
            cleanTerm = cleanedQuery.ToLower();
        }
        ViewBag.NumberType = numberType;

        // Normalizing search modes:
        // 10: Tüm Ürünler (Any)
        // 0: Article Number
        // 1: OE Number
        // 2: Trade Number
        // 3: Comparable Number
        // 4: Replacement Number
        // 5: Replaced Number
        // 6: GTIN/EAN
        // 7: Suitable Number
        // 8: IAM Number
        int searchMode = numberType ?? 10;

        // Step 1: Query global DB with tenant LEFT JOIN / UNION (forcing 0 stock for non-tenant products)
        var productsSource = _context.Products.FromSqlRaw(StorefrontProductsUnionSql).AsNoTracking();

        IQueryable<Product> baseQuery;

        if (!string.IsNullOrWhiteSpace(query))
        {
            var likePattern = $"%{query}%";
            var cleanLikePattern = $"%{cleanedQuery}%";
            var cleanPrefixPattern = $"{cleanedQuery}%";

            if (searchMode == 0 || searchMode == 2 || searchMode == 8) // Article Number, Trade Number, or IAM Number
            {
                var directMatched = await productsSource
                    .Where(p =>
                        p.CleanedProductNumber == cleanedQuery ||
                        (p.CleanedProductNumber != null && EF.Functions.ILike(p.CleanedProductNumber, cleanLikePattern)) ||
                        (p.ProductNumber != null && EF.Functions.ILike(p.ProductNumber, likePattern)) ||
                        (p.ProductKey != null && EF.Functions.ILike(p.ProductKey, cleanLikePattern)) ||
                        (p.CloneProductKey != null && EF.Functions.ILike(p.CloneProductKey, cleanLikePattern)))
                    .Select(p => new { p.ProductKey, p.CloneProductKey })
                    .Take(1000)
                    .ToListAsync();

                var matchedKeys = directMatched.Select(x => x.ProductKey).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
                var cloneMasterKeys = directMatched.Where(x => !string.IsNullOrEmpty(x.CloneProductKey)).Select(x => x.CloneProductKey!).Distinct().ToList();
                var allClusterKeys = matchedKeys.Union(cloneMasterKeys).Distinct().ToList();

                baseQuery = productsSource.Where(p =>
                    allClusterKeys.Contains(p.ProductKey) ||
                    (p.CloneProductKey != null && allClusterKeys.Contains(p.CloneProductKey))
                );
            }
            else if (searchMode == 1 || searchMode == 3 || searchMode == 4 || searchMode == 5 || searchMode == 7) // Reference / OE / Cross Numbers
            {
                // Exact equality uses IX_OEMNumbers_p*_CleanedOemNumber in ~0.5ms even with bind parameters!
                var matchingProductKeys = await _context.Oemnumbers
                    .AsNoTracking()
                    .Where(o => o.CleanedOemNumber == cleanedQuery)
                    .Select(o => o.ProductKey)
                    .Where(k => k != null && k != "")
                    .Distinct()
                    .Take(1000)
                    .ToListAsync();

                var directMatched = matchingProductKeys.Count > 0
                    ? await productsSource
                        .Where(p => matchingProductKeys.Contains(p.ProductKey))
                        .Select(p => new { p.ProductKey, p.CloneProductKey })
                        .Take(1000)
                        .ToListAsync()
                    : new();

                var matchedKeys = directMatched.Select(x => x.ProductKey).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
                var cloneMasterKeys = directMatched.Where(x => !string.IsNullOrEmpty(x.CloneProductKey)).Select(x => x.CloneProductKey!).Distinct().ToList();
                var allClusterKeys = matchingProductKeys.Union(matchedKeys).Union(cloneMasterKeys).Distinct().ToList();

                baseQuery = productsSource.Where(p =>
                    allClusterKeys.Contains(p.ProductKey) ||
                    (p.CloneProductKey != null && allClusterKeys.Contains(p.CloneProductKey))
                );
            }
            else if (searchMode == 6) // GTIN/EAN
            {
                var directMatched = await productsSource
                    .Where(p => p.EanNumber == cleanedQuery || (p.EanNumber != null && EF.Functions.ILike(p.EanNumber, cleanLikePattern)))
                    .Select(p => new { p.ProductKey, p.CloneProductKey })
                    .Take(1000)
                    .ToListAsync();

                var matchedKeys = directMatched.Select(x => x.ProductKey).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
                var cloneMasterKeys = directMatched.Where(x => !string.IsNullOrEmpty(x.CloneProductKey)).Select(x => x.CloneProductKey!).Distinct().ToList();
                var allClusterKeys = matchedKeys.Union(cloneMasterKeys).Distinct().ToList();

                baseQuery = productsSource.Where(p =>
                    allClusterKeys.Contains(p.ProductKey) ||
                    (p.CloneProductKey != null && allClusterKeys.Contains(p.CloneProductKey))
                );
            }
            else // Tüm ürünler (Any) - searchMode == 10
            {
                // 1. Ultra-fast indexed OEM exact lookup (19.7M rows in 0.54ms via IX_OEMNumbers_p*_CleanedOemNumber)
                var oemProductKeys = cleanedQuery.Length >= 3
                    ? await _context.Oemnumbers
                        .AsNoTracking()
                        .Where(o => o.CleanedOemNumber == cleanedQuery)
                        .Select(o => o.ProductKey)
                        .Where(k => k != null && k != "")
                        .Distinct()
                        .Take(1000)
                        .ToListAsync()
                    : new List<string?>();

                // 2. Fast-path exact B-Tree lookup first (~0.3ms across 767K rows for part/OE/EAN numbers!)
                var directMatched = await productsSource
                    .Where(p =>
                        p.CleanedProductNumber == cleanedQuery ||
                        p.EanNumber == cleanedQuery ||
                        (oemProductKeys.Count > 0 && oemProductKeys.Contains(p.ProductKey)))
                    .Select(p => new { p.ProductKey, p.CloneProductKey })
                    .Take(1000)
                    .ToListAsync();

                // 3. Broad GIN Trigram fallback only if exact part/OE lookup returned no matches (e.g. text/brand search like "yağ filtresi")
                if (!directMatched.Any())
                {
                    directMatched = await productsSource
                        .Where(p =>
                            (p.CleanedProductNumber != null && EF.Functions.ILike(p.CleanedProductNumber, cleanLikePattern)) ||
                            (p.ProductNumber != null && EF.Functions.ILike(p.ProductNumber, likePattern)) ||
                            (p.ProductName != null && EF.Functions.ILike(p.ProductName, likePattern)) ||
                            (p.BrandName != null && EF.Functions.ILike(p.BrandName, likePattern)) ||
                            (p.ProductKey != null && EF.Functions.ILike(p.ProductKey, cleanLikePattern)) ||
                            (p.CloneProductKey != null && EF.Functions.ILike(p.CloneProductKey, cleanLikePattern)))
                        .Select(p => new { p.ProductKey, p.CloneProductKey })
                        .Take(1000)
                        .ToListAsync();
                }

                var matchedKeys = directMatched.Select(x => x.ProductKey).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
                var cloneMasterKeys = directMatched.Where(x => !string.IsNullOrEmpty(x.CloneProductKey)).Select(x => x.CloneProductKey!).Distinct().ToList();
                var allClusterKeys = matchedKeys.Union(cloneMasterKeys).Union(oemProductKeys).Distinct().ToList();

                // 4. Yerine geçen ürün (Supersession) yönlendirmesi: eski kod arandığında güncel kodu da sonuçlara ekle
                var supRows = await _context.ProductSupersessions
                    .AsNoTracking()
                    .Where(s =>
                        (cleanedQuery.Length >= 2 && s.CleanedOldNumber == cleanedQuery) ||
                        (allClusterKeys.Count > 0 && (allClusterKeys.Contains(s.OldProductKey) || allClusterKeys.Contains(s.NewProductKey))))
                    .Take(50)
                    .ToListAsync();
                if (supRows.Count > 0)
                {
                    foreach (var sr in supRows)
                    {
                        if (!string.IsNullOrEmpty(sr.NewProductKey) && !allClusterKeys.Contains(sr.NewProductKey))
                            allClusterKeys.Add(sr.NewProductKey);
                        if (!string.IsNullOrEmpty(sr.OldProductKey) && !allClusterKeys.Contains(sr.OldProductKey))
                            allClusterKeys.Add(sr.OldProductKey);
                    }
                    var hitSup = supRows.FirstOrDefault(s =>
                        (!string.IsNullOrEmpty(s.CleanedOldNumber) && s.CleanedOldNumber == cleanedQuery) ||
                        matchedKeys.Contains(s.OldProductKey));
                    if (hitSup != null)
                        ViewBag.SupersededNotice = $"Aradığınız kod ({hitSup.OldProductNumber ?? query}) yerine geçen güncel parça: {hitSup.NewProductNumber ?? hitSup.NewProductKey}";
                }

                // 5. 2. seviye IAM -> OEM -> IAM çapraz referans genişletmesi (dar kod aramalarında)
                if (allClusterKeys.Count > 0 && allClusterKeys.Count <= 25)
                {
                    var seedOems = await _context.Oemnumbers
                        .AsNoTracking()
                        .Where(o => o.ProductKey != null && allClusterKeys.Contains(o.ProductKey) && o.CleanedOemNumber != null && o.CleanedOemNumber != "")
                        .Select(o => o.CleanedOemNumber!)
                        .Distinct()
                        .Take(40)
                        .ToListAsync();
                    if (seedOems.Count > 0)
                    {
                        var crossKeys = await _context.Oemnumbers
                            .AsNoTracking()
                            .Where(o => o.ProductKey != null && o.CleanedOemNumber != null && seedOems.Contains(o.CleanedOemNumber))
                            .Select(o => o.ProductKey!)
                            .Distinct()
                            .Take(150)
                            .ToListAsync();
                        foreach (var ck in crossKeys)
                            if (!allClusterKeys.Contains(ck)) allClusterKeys.Add(ck);
                    }
                }

                baseQuery = productsSource.Where(p =>
                    allClusterKeys.Contains(p.ProductKey) ||
                    (p.CloneProductKey != null && allClusterKeys.Contains(p.CloneProductKey))
                );
            }
        }
        else
        {
            baseQuery = productsSource;
        }

        baseQuery = baseQuery.Where(p => p.IsActive == true && !p.IsDeleted);
        // Marka / ürün grubu seçenekleri stok, depo ve marka daraltmasından etkilenmez: tüm markalar listelensin
        var optionsQuery = baseQuery;

        // Portal filtreleri: stok durumu, depo, daha önce alınanlar, sıralama
        stock = (stock ?? "").Trim().ToLowerInvariant();
        sort = (sort ?? "").Trim().ToLowerInvariant();
        if (stock == "s") baseQuery = baseQuery.Where(p => (p.QuantityInStock ?? 0) > 0);
        else if (stock == "l") baseQuery = baseQuery.Where(p => (p.QuantityInStock ?? 0) > 0 && (p.QuantityInStock ?? 0) <= 5);
        else if (stock == "t") baseQuery = baseQuery.Where(p => (p.QuantityInStock ?? 0) <= 0);
        if (warehouse.HasValue && warehouse.Value > 0)
        {
            var whId = warehouse.Value;
            baseQuery = baseQuery.Where(p => _context.Inventories.Any(i => i.ProductKey == p.ProductKey && i.WarehouseId == whId && (i.StockQuantity ?? 0) > 0));
        }
        if (bought)
        {
            int boughtUid = int.TryParse(User.FindFirst("UserId")?.Value, out var buid) ? buid : 0;
            var boughtKeys = boughtUid > 0
                ? await _context.OrderItems.AsNoTracking()
                    .Where(i => i.ProductKey != null && i.Order != null && i.Order.UserId == boughtUid)
                    .Select(i => i.ProductKey!).Distinct().Take(5000).ToListAsync()
                : new List<string>();
            baseQuery = baseQuery.Where(p => boughtKeys.Contains(p.ProductKey));
        }
        ViewBag.FStock = stock; ViewBag.FWarehouse = warehouse; ViewBag.FSort = sort; ViewBag.FBought = bought;

        IOrderedQueryable<Product> ApplySort(IQueryable<Product> q) =>
            sort == "a" ? q.OrderBy(p => (p.BasePrice ?? 0m) <= 0m).ThenBy(p => p.BasePrice).ThenBy(p => p.ProductKey)
            : sort == "d" ? q.OrderBy(p => (p.BasePrice ?? 0m) <= 0m).ThenByDescending(p => p.BasePrice).ThenBy(p => p.ProductKey)
            : sort == "s" ? q.OrderByDescending(p => p.QuantityInStock ?? 0).ThenBy(p => p.ProductKey)
            : defaultListing
                ? q.OrderByDescending(p => (p.QuantityInStock ?? 0) > 0).ThenBy(p => p.ProductId % 9973).ThenBy(p => p.ProductKey)
                : q.OrderByDescending(p => (p.QuantityInStock ?? 0) > 0).ThenBy(p => p.IsInTdc).ThenBy(p => p.ProductKey);
        baseQuery = baseQuery.Include(p => p.Manufacturer);

        // Step 2: Harici RapidAPI sorgusu yalnızca yerel aramadan 0 sonuç döndüğünde
        // Search.cshtml tarafında kullanıcıya bilgi verilerek asenkron (FetchExternalPart) tetiklenir.

        // Step 3: Parse comma-separated brand and category filters
        var selectedBrandsList = new List<string>();
        if (!string.IsNullOrWhiteSpace(brands))
        {
            selectedBrandsList = brands.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(b => b.Trim())
                .ToList();
        }

        var selectedCategoriesList = new List<string>();
        if (!string.IsNullOrWhiteSpace(categories))
        {
            selectedCategoriesList = categories.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(c => c.Trim())
                .ToList();
        }

        // Step 4-7: Single-query materialization when text query is provided (eliminates 6 redundant UNION scans!)
        int matchingCount;
        int filteredCount;
        int actualTotalCount;
        bool isCapped = false;
        List<string> uniqueBrands;
        List<string> uniqueCategories;
        List<Product> products;

        if (page < 1) page = 1;
        if (pageSize < 5) pageSize = 25;

        {
            var matchingQuery = baseQuery;
            if (selectedBrandsList.Any())
            {
                matchingQuery = matchingQuery.Where(p => selectedBrandsList.Contains(p.BrandName));
            }
            if (selectedCategoriesList.Any())
            {
                matchingQuery = matchingQuery.Where(p => selectedCategoriesList.Contains(p.ProductName) || (p.ProductGroup != null && selectedCategoriesList.Contains(p.ProductGroup)) || (p.ProductGroupDescription != null && selectedCategoriesList.Contains(p.ProductGroupDescription)));
            }

            int filteredN = await matchingQuery.CountAsync();
            matchingCount = (!string.IsNullOrWhiteSpace(query) && (selectedBrandsList.Any() || selectedCategoriesList.Any()))
                ? await baseQuery.CountAsync()
                : filteredN;

            // Filtre seçenekleri: seçili marka/grup daraltmasından etkilenmez (çoklu seçim çalışsın)
            uniqueBrands = (await optionsQuery
                .Where(p => p.BrandName != null && p.BrandName != "")
                .Select(p => p.BrandName)
                .Distinct()
                .Take(3000)
                .ToListAsync())
                .Select(b => b!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(b => b)
                .ToList();

            // Ürün grubu: gerçek ürün grupları (ProductGroupDescription); yoksa ürün adlarına düş
            uniqueCategories = (await optionsQuery
                .Where(p => p.ProductGroupDescription != null && p.ProductGroupDescription != "")
                .Select(p => p.ProductGroupDescription)
                .Distinct()
                .Take(3000)
                .ToListAsync())
                .Select(c => c!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();
            if (!uniqueCategories.Any())
            {
                uniqueCategories = (await optionsQuery
                    .Where(p => p.ProductName != null && p.ProductName != "" && p.ProductName != p.ProductNumber && p.ProductName != p.BrandName + " " + p.ProductNumber)
                    .Select(p => p.ProductName)
                    .Distinct()
                    .Take(400)
                    .ToListAsync())
                    .Select(c => c!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(c => c)
                    .ToList();
            }

            filteredCount = filteredN;
            actualTotalCount = filteredCount;
            if (filteredCount > 5000)
            {
                isCapped = true;
                filteredCount = 5000;
            }
            if (page * pageSize > 5000)
            {
                page = 5000 / pageSize;
                if (page < 1) page = 1;
            }

            products = await ApplySort(matchingQuery)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }

        ViewBag.UniqueBrands = uniqueBrands;
        ViewBag.UniqueCategories = uniqueCategories;

        // Step 8: Build the view model and populate pagination metadata
        var viewModel = await BuildProductListViewModel(products, query);
            viewModel.Page = page;
            viewModel.PageSize = pageSize;
            viewModel.TotalItems = matchingCount;
            viewModel.FilteredItems = filteredCount;
            viewModel.ActualTotalCount = actualTotalCount;
            viewModel.IsCapped = isCapped;
            viewModel.SelectedBrands = selectedBrandsList;
            viewModel.SelectedCategories = selectedCategoriesList;

            // Log search history dynamically to dbo.OemSearchHistory
            if (!string.IsNullOrWhiteSpace(query))
            {
                try
                {
                    var identityUserIdStr = User.FindFirst("UserId")?.Value;
                    int? dbUserId = null;
                    if (int.TryParse(identityUserIdStr, out int identityUserId))
                    {
                        var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == identityUserId);
                        if (userProfile != null)
                        {
                            dbUserId = userProfile.UserId;
                        }
                    }

                    var tenantService = HttpContext.RequestServices.GetRequiredService<ITenantService>();
                    var activeTenantId = tenantService.GetCurrentTenant()?.TenantId;

                    var searchLog = new OemSearchHistory
                    {
                        OemNumber = query.Trim(),
                        Query = query.Trim(),
                        ResultCount = matchingCount,
                        IsFound = matchingCount > 0,
                        SearchDate = DateTime.UtcNow,
                        UserId = dbUserId,
                        TenantId = activeTenantId
                    };

                    _context.OemSearchHistories.Add(searchLog);
                    await _context.SaveChangesAsync();
                }
                catch (Exception logEx)
                {
                    _logger.LogError(logEx, "Error logging search history for query: {Query}", query);
                }
            }

            bool noNarrowingFilters = string.IsNullOrWhiteSpace(brands)
                && string.IsNullOrWhiteSpace(categories)
                && string.IsNullOrEmpty(stock)
                && !warehouse.HasValue
                && !bought;
            ViewBag.CanExternalSearch = !ext
                && matchingCount == 0
                && noNarrowingFilters
                && cleanedQuery.Length >= 4
                && cleanedQuery.Any(char.IsDigit);
            ViewBag.ExternalSearchAttempted = ext;

            return View(viewModel);
        }
        catch (Exception ex)
        {
            try
            {
                var logDir = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                var errorPath = Path.Combine(logDir, "search_error_log.txt");
                var errMsg = $"[{DateTime.Now}] Global Search Error: {ex.Message}\nStack: {ex.StackTrace}\nInner: {ex.InnerException?.Message}\n\n";
                System.IO.File.AppendAllText(errorPath, errMsg);
            }
            catch {}
            throw;
        }
    }

    /// <summary>
    /// Yerel aramada 0 kayıt döndüğünde istemci tarafından asenkron çağrılır:
    /// RapidAPI/TecDoc kataloğunu sorgular, bulunan ürünleri ve OEM eşleşmelerini veritabanına kaydeder.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> FetchExternalPart(string? query, int? numberType = 10)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Json(new { found = 0, synced = false });

        var trimmed = query.Trim();
        var cleanedQuery = trimmed.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").ToUpperInvariant();
        if (cleanedQuery.Length < 4 || !cleanedQuery.Any(char.IsDigit))
            return Json(new { found = 0, synced = false });

        int searchMode = numberType ?? 10;
        bool fetchAll = (searchMode == 10);
        var tasks = new List<Task<List<RapidApiArticleDto>>>();

        if (fetchAll || searchMode == 0)
        {
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var res = await _catalogService.GetArticleDetailsByNoAsync(trimmed);
                    return res?.Articles?.Select(d => new RapidApiArticleDto
                    {
                        ArticleId = d.ArticleId,
                        ArticleNumber = d.ArticleNo ?? "",
                        ArticleNo = d.ArticleNo,
                        BrandName = d.SupplierName ?? "",
                        SupplierName = d.SupplierName,
                        SupplierId = d.SupplierId,
                        GenericArticleName = d.ArticleProductName ?? "Bilinmeyen Ürün",
                        ArticleProductName = d.ArticleProductName,
                        ArticleMediaType = d.ArticleMediaType,
                        ArticleMediaFileName = d.ArticleMediaFileName,
                        S3Image = d.S3Image,
                        EanNo = null,
                        OemNo = d.OemNo?.Select(o => new RapidApiOemDto
                        {
                            OemBrand = o.OemBrand,
                            OemDisplayNo = o.OemDisplayNo
                        }).ToList()
                    }).ToList() ?? new List<RapidApiArticleDto>();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "FetchExternalPart GetArticleDetailsByNoAsync failed for {Query}", cleanedQuery);
                    return new List<RapidApiArticleDto>();
                }
            }));
        }

        if (fetchAll || searchMode == 1)
        {
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var res = await _catalogService.SearchArticlesByOemAsync(cleanedQuery);
                    return res?.Select(o => new RapidApiArticleDto
                    {
                        ArticleId = o.ArticleId,
                        ArticleNumber = o.ArticleNo ?? "",
                        ArticleNo = o.ArticleNo,
                        BrandName = o.SupplierName ?? "",
                        SupplierName = o.SupplierName,
                        SupplierId = o.SupplierId,
                        GenericArticleName = o.ArticleProductName ?? "Bilinmeyen Ürün",
                        ArticleProductName = o.ArticleProductName,
                        ArticleMediaType = o.ArticleMediaType,
                        ArticleMediaFileName = o.ArticleMediaFileName,
                        S3Image = o.S3Image,
                        OemNo = !string.IsNullOrEmpty(o.ArticleSearchNo) ? new List<RapidApiOemDto>
                        {
                            new RapidApiOemDto { OemBrand = o.ManufacturerName, OemDisplayNo = o.ArticleSearchNo }
                        } : null
                    }).ToList() ?? new List<RapidApiArticleDto>();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "FetchExternalPart SearchArticlesByOemAsync failed for {Query}", cleanedQuery);
                    return new List<RapidApiArticleDto>();
                }
            }));
        }

        var typeMappings = new Dictionary<int, string>
        {
            { 0, "ArticleNumber" },
            { 1, "OemNumber" },
            { 2, "TradeNumber" },
            { 3, "ComparableNumber" },
            { 4, "ReplacementNumber" },
            { 5, "ReplacedNumber" },
            { 6, "GTIN" },
            { 7, "SuitableNumber" },
            { 8, "IAMNumber" }
        };

        foreach (var kvp in typeMappings)
        {
            bool isCritical = kvp.Key == 0 || kvp.Key == 1 || kvp.Key == 6;
            if ((fetchAll && isCritical) || searchMode == kvp.Key)
            {
                var typeName = kvp.Value;
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        var res = await _catalogService.SearchArticlesByArticleNoV2Async(cleanedQuery, typeName);
                        return res?.Articles?.Select(a => new RapidApiArticleDto
                        {
                            ArticleId = a.ArticleId,
                            ArticleNumber = a.ArticleNo ?? "",
                            ArticleNo = a.ArticleNo,
                            BrandName = a.SupplierName ?? "",
                            SupplierName = a.SupplierName,
                            SupplierId = a.SupplierId,
                            GenericArticleName = a.ArticleProductName ?? "Bilinmeyen Ürün",
                            ArticleProductName = a.ArticleProductName,
                            ArticleMediaType = a.ArticleMediaType,
                            ArticleMediaFileName = a.ArticleMediaFileName,
                            S3Image = a.S3Image,
                            OemNo = !string.IsNullOrEmpty(a.ArticleSearchNo) ? new List<RapidApiOemDto>
                            {
                                new RapidApiOemDto { OemBrand = "GENERIC", OemDisplayNo = a.ArticleSearchNo }
                            } : null
                        }).ToList() ?? new List<RapidApiArticleDto>();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "FetchExternalPart SearchArticlesByArticleNoV2Async ({Type}) failed for {Query}", typeName, cleanedQuery);
                        return new List<RapidApiArticleDto>();
                    }
                }));
            }
        }

        try
        {
            await Task.WhenAll(tasks);
            var combined = tasks.SelectMany(t => t.Result)
                .Where(a => !string.IsNullOrWhiteSpace(a.ArticleNumber) && !string.IsNullOrWhiteSpace(a.BrandName))
                .ToList();

            if (!combined.Any())
                return Json(new { found = 0, synced = false });

            var uniqueArticles = combined
                .GroupBy(a => new
                {
                    Brand = (a.BrandName ?? "").Trim().ToUpperInvariant(),
                    No = (a.ArticleNumber ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").ToUpperInvariant()
                })
                .Select(g =>
                {
                    var first = g.First();
                    var allOems = g
                        .Where(x => x.OemNo != null)
                        .SelectMany(x => x.OemNo!)
                        .GroupBy(o => o.OemDisplayNo?.Trim().ToUpperInvariant())
                        .Where(go => !string.IsNullOrWhiteSpace(go.Key))
                        .Select(go => go.First())
                        .ToList();
                    first.OemNo = allOems.Any() ? allOems : null;
                    return first;
                })
                .ToList();

            await _catalogService.SyncArticlesAndOemsToDbAsync(uniqueArticles, cleanedQuery);
            return Json(new { found = uniqueArticles.Count, synced = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "FetchExternalPart failed for query: {Query}", query);
            return Json(new { found = 0, synced = false, error = "external_unavailable" });
        }
    }

    /// <summary>Ürün kartındaki "›" detay paneli: OEM numaraları, muadiller, depo stokları, açıklama (Detay sayfasıyla aynı kaynaklar).</summary>
    [HttpGet]
    public async Task<IActionResult> ProductDrawer(string? productKey)
    {
        if (string.IsNullOrWhiteSpace(productKey)) return BadRequest();
        try
        {
            var p = await _context.Products.AsNoTracking()
                .Where(x => x.ProductKey == productKey)
                .Select(x => new { x.ProductKey, x.ProductNumber, x.ProductName, x.BrandName, x.ProductGroupDescription, x.CloneProductKey })
                .FirstOrDefaultAsync();
            if (p == null) return NotFound();

            // Klon ürünlerde veriler ana (master) üründe tutulur
            var keys = new List<string> { productKey };
            if (!string.IsNullOrWhiteSpace(p.CloneProductKey))
            {
                var ck = p.CloneProductKey!;
                var mk = await _context.Products.AsNoTracking()
                    .Where(x => x.ProductKey == ck || x.ProductNumber == ck)
                    .Select(x => x.ProductKey).FirstOrDefaultAsync();
                if (!string.IsNullOrEmpty(mk) && !keys.Contains(mk)) keys.Add(mk);
                if (!keys.Contains(ck)) keys.Add(ck);
            }

            async Task<List<Oemnumber>> LoadOems() => await _context.Oemnumbers.AsNoTracking()
                .Where(o => o.ProductKey != null && keys.Contains(o.ProductKey) && o.OemNumber != null && o.OemNumber != "")
                .Take(400).ToListAsync();

            var oemRows = await LoadOems();
            List<ProductAnalogue> analogues = new();

            // Veri yoksa Detay sayfasındaki senkronizasyonu (TecDoc'tan OEM/muadil çekip kaydetme) çalıştır
            if (oemRows.Count == 0)
            {
                try
                {
                    if (await Details(null, productKey, false) is ViewResult vr)
                    {
                        analogues = (ViewBag.Analogues as List<ProductAnalogue>) ?? new List<ProductAnalogue>();
                        if (vr.Model is ProductDetailViewModel dvm && dvm.Product?.Oemnumbers != null)
                            oemRows = dvm.Product.Oemnumbers.Where(o => !string.IsNullOrWhiteSpace(o.OemNumber)).ToList();
                        if (oemRows.Count == 0) oemRows = await LoadOems();
                    }
                }
                catch (Exception ex) { _logger.LogWarning(ex, "ProductDrawer sync failed for {Key}", productKey); }
            }

            var oems = oemRows
                .GroupBy(o => ((o.Manufacturer ?? "").Trim() + "|" + (o.OemNumber ?? "").Trim()).ToUpperInvariant())
                .Select(g => g.First())
                .OrderBy(o => o.Manufacturer).ThenBy(o => o.OemNumber)
                .Take(80)
                .Select(o => new { m = (o.Manufacturer ?? "").Trim(), n = (o.OemNumber ?? "").Trim() })
                .ToList();

            // Muadiller: (1) kayıtlı analog bağlantıları, (2) aynı OEM numarasını paylaşan diğer ürünler
            var eqKeys = new List<string>();
            var eqRows = new List<(string key, string? brand, string? code, string? name, int? stock)>();
            var srcAn = await _context.ProductAnalogues.AsNoTracking()
                .Where(a => keys.Contains(a.SourceProductKey))
                .Select(a => new { key = a.TargetProduct.ProductKey, brand = a.TargetProduct.BrandName, code = a.TargetProduct.ProductNumber, name = a.TargetProduct.ProductName, stock = a.TargetProduct.QuantityInStock })
                .Take(40).ToListAsync();
            foreach (var a in srcAn) if (!string.IsNullOrEmpty(a.key) && !keys.Contains(a.key) && !eqKeys.Contains(a.key)) { eqKeys.Add(a.key); eqRows.Add((a.key, a.brand, a.code, a.name, a.stock)); }

            var cleaned = oemRows
                .Select(o => string.IsNullOrWhiteSpace(o.CleanedOemNumber) ? System.Text.RegularExpressions.Regex.Replace(o.OemNumber ?? "", "[^A-Za-z0-9]", "").ToUpperInvariant() : o.CleanedOemNumber!)
                .Where(c => c.Length >= 4).Distinct().Take(60).ToList();
            if (cleaned.Count > 0)
            {
                var sharedKeys = await _context.Oemnumbers.AsNoTracking()
                    .Where(o => o.CleanedOemNumber != null && cleaned.Contains(o.CleanedOemNumber) && o.ProductKey != null && !keys.Contains(o.ProductKey))
                    .Select(o => o.ProductKey!).Distinct().Take(120).ToListAsync();
                if (sharedKeys.Count > 0)
                {
                    var sp = await _context.Products.AsNoTracking()
                        .Where(x => sharedKeys.Contains(x.ProductKey) && x.IsActive == true && !x.IsDeleted)
                        .OrderByDescending(x => (x.QuantityInStock ?? 0) > 0).ThenBy(x => x.BrandName)
                        .Select(x => new { x.ProductKey, x.BrandName, x.ProductNumber, x.ProductName, x.QuantityInStock })
                        .Take(40).ToListAsync();
                    foreach (var x in sp) if (!eqKeys.Contains(x.ProductKey)) { eqKeys.Add(x.ProductKey); eqRows.Add((x.ProductKey, x.BrandName, x.ProductNumber, x.ProductName, x.QuantityInStock)); }
                }
            }
            if (analogues.Count > 0)
                foreach (var a in analogues)
                {
                    var t = a.TargetProduct; if (t?.ProductKey == null || keys.Contains(t.ProductKey) || eqKeys.Contains(t.ProductKey)) continue;
                    eqKeys.Add(t.ProductKey); eqRows.Add((t.ProductKey, t.BrandName, t.ProductNumber, t.ProductName, t.QuantityInStock));
                }
            var eq = eqRows.Take(40).Select(r => new { key = r.key, brand = r.brand ?? "", code = r.code ?? "", name = r.name ?? "", stock = r.stock ?? 0 }).ToList();

            var depots = await (from inv in _context.Inventories.AsNoTracking()
                                join w in _context.SupplierWarehouses.AsNoTracking() on inv.WarehouseId equals w.WarehouseId
                                where inv.ProductKey == productKey
                                group inv by w.WarehouseName into g
                                select new { name = g.Key, qty = g.Sum(z => z.StockQuantity ?? 0) })
                               .OrderBy(x => x.name).Take(10).ToListAsync();

            return Json(new { key = p.ProductKey, oem = oems, equiv = eq, depots, group = p.ProductGroupDescription });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ProductDrawer failed for {Key}", productKey);
            return Json(new { key = productKey, oem = new object[0], equiv = new object[0], depots = new object[0], group = (string?)null, error = true });
        }
    }

    [HttpGet("Home/Details")]
    [HttpGet("Home/Details/{*id}")]
    public async Task<IActionResult> Details(string? id, string? productKey, bool print = false)
    {
        if (string.IsNullOrEmpty(id)) id = productKey;
        if (string.IsNullOrEmpty(id)) return NotFound();
        ViewBag.Print = print;
        var logDir = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        var logPath = Path.Combine(logDir, "details_log.txt");

        var product = await GetProductOrCloneFromMasterAsync(id);
        if (product == null) return NotFound();

        // Reload with all includes for complete detail rendering
        product = await _context.Products
            .AsSplitQuery()
            .Include(p => p.AllSupplier)
            .Include(p => p.AllImages)
            .Include(p => p.Manufacturer)
            .Include(p => p.ProductCriteriaValues)
                .ThenInclude(c => c.CriteriaType)
            .Include(p => p.Oemnumbers)
            .Include(p => p.ProductVehicleCompats)
                .ThenInclude(c => c.Manufacturer)
            .Include(p => p.ProductVehicleCompats)
                .ThenInclude(c => c.Model)
            .Include(p => p.ProductVehicleCompats)
                .ThenInclude(c => c.Vehicle)
            .Include(p => p.TaxRate)
            .FirstOrDefaultAsync(m => m.ProductKey == id);

        if (product == null) return NotFound();

        // Dynamically resolve Manufacturer if not loaded but BrandName exists
        if (product.Manufacturer == null && !string.IsNullOrWhiteSpace(product.BrandName))
        {
            var brandLower = product.BrandName.Trim().ToLower();
            product.Manufacturer = await _context.Manufacturers
                .FirstOrDefaultAsync(x => x.CompanyName.ToLower() == brandLower || x.ShortName.ToLower() == brandLower);
        }

        // Diagnostic File Logging
        try
        {
            var logMessage = $"[{DateTime.Now}] Details hit for ProductKey: {id}, ProductId: {product.ProductId}, ProductNumber: {product.ProductNumber}, Current OEM Count: {product.Oemnumbers?.Count ?? 0}\n";
            await LogToFileAsync(logPath, logMessage);
        }
        catch {}

        if (product.IsInTdc)
        {
            long articleId = product.ProductId;
            var articleDb = await _context.Articles.FirstOrDefaultAsync(a => a.ProductKey == product.ProductKey);

            // 1. Try to resolve the real Global ArticleId from the database Articles table
            if (articleId < 1000000)
            {
                try
                {
                    if (articleDb != null && articleDb.GenericArticleId > 0)
                    {
                        articleId = articleDb.GenericArticleId.Value;
                        await LogToFileAsync(logPath, $"[{DateTime.Now}] Resolved ArticleId: {articleId} from Articles database table for ProductKey: {product.ProductKey}\n");
                    }
                }
                catch (Exception ex)
                {
                    await LogToFileAsync(logPath, $"[{DateTime.Now}] Exception reading Articles table: {ex.Message}\n");
                }
            }

            // 2. If still a local ID, dynamically search RapidAPI to find the real Global ArticleId
            if (articleId < 1000000 && !string.IsNullOrEmpty(product.ProductNumber))
            {
                await LogToFileAsync(logPath, $"[{DateTime.Now}] Local ProductId is {articleId} (Identity Key). Resolving real Global ArticleId by searching ProductNumber '{product.ProductNumber}'...\n");
                
                // Lookup Method 1: SearchArticlesByArticleNoAsync (Robust and fully tested endpoint!)
                try
                {
                    await LogToFileAsync(logPath, $"[{DateTime.Now}] Attempting lookup via SearchArticlesByArticleNoAsync...\n");
                    var searchRes = await _catalogService.SearchArticlesByArticleNoAsync(product.ProductNumber);
                    if (searchRes?.Articles != null && searchRes.Articles.Any())
                    {
                        var matchedArticle = searchRes.Articles.FirstOrDefault(a => 
                            string.Equals(a.BrandName, product.BrandName, StringComparison.OrdinalIgnoreCase) || 
                            string.Equals(a.ArticleNumber, product.ProductNumber, StringComparison.OrdinalIgnoreCase) ||
                            (a.ArticleNo != null && string.Equals(a.ArticleNo, product.ProductNumber, StringComparison.OrdinalIgnoreCase))
                        );

                        if (matchedArticle != null && matchedArticle.ArticleId > 0)
                        {
                            articleId = matchedArticle.ArticleId;
                            await LogToFileAsync(logPath, $"[{DateTime.Now}] Successfully resolved Global ArticleId: {articleId} via SearchArticlesByArticleNoAsync\n");
                            
                            // Optimization: If the search response already includes OEM numbers, cache them immediately!
                            if (matchedArticle.OemNo != null && matchedArticle.OemNo.Any())
                            {
                                await LogToFileAsync(logPath, $"[{DateTime.Now}] Search response contains {matchedArticle.OemNo.Count} OEM numbers! Caching them immediately...\n");
                                var newOems = new List<Oemnumber>();
                                var uniqueOemDtos = matchedArticle.OemNo
                                    .Where(o => !string.IsNullOrWhiteSpace(o.OemDisplayNo))
                                    .GroupBy(o => o.OemDisplayNo.Trim(), StringComparer.OrdinalIgnoreCase)
                                    .Select(g => g.First())
                                    .ToList();

                                foreach (var oemDto in uniqueOemDtos)
                                {
                                    var cleanedOem = oemDto.OemDisplayNo.Trim();
                                    bool exists = await _context.Oemnumbers.AnyAsync(o => o.ProductKey == product.ProductKey && o.OemNumber == cleanedOem);
                                    bool alreadyAdded = newOems.Any(o => string.Equals(o.OemNumber, cleanedOem, StringComparison.OrdinalIgnoreCase));

                                    if (!exists && !alreadyAdded)
                                    {
                                        var newOem = new Oemnumber
                                        {
                                            ProductKey = product.ProductKey,
                                            OemNumber = cleanedOem,
                                            Manufacturer = oemDto.OemBrand ?? "GENERIC",
                                            ReferenceType = "OEM",
                                            SearchLevel = "OEM"
                                        };
                                        _context.Oemnumbers.Add(newOem);
                                        newOems.Add(newOem);
                                    }
                                }

                                if (newOems.Any())
                                {
                                    await _context.SaveChangesAsync();
                                    await LogToFileAsync(logPath, $"[{DateTime.Now}] Saved {newOems.Count} OEM numbers from search payload to DB!\n");
                                    foreach (var o in newOems)
                                    {
                                        product.Oemnumbers.Add(o);
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    await LogToFileAsync(logPath, $"[{DateTime.Now}] Exception in SearchArticlesByArticleNoAsync: {ex.Message}\n");
                }

                // Lookup Method 2: Fallback to SearchArticlesByNumberAsync if still not resolved
                if (articleId < 1000000)
                {
                    try
                    {
                        await LogToFileAsync(logPath, $"[{DateTime.Now}] Attempting fallback via SearchArticlesByNumberAsync...\n");
                        var searchResults = await _catalogService.SearchArticlesByNumberAsync(product.ProductNumber);
                        
                        var matchedArticle = searchResults?.FirstOrDefault(a => 
                            (string.Equals(a.BrandName, product.BrandName, StringComparison.OrdinalIgnoreCase) || 
                             string.Equals(a.ArticleNumber, product.ProductNumber, StringComparison.OrdinalIgnoreCase)) && a.ArticleId > 0
                        );

                        if (matchedArticle != null && matchedArticle.ArticleId > 0)
                        {
                            articleId = matchedArticle.ArticleId;
                            await LogToFileAsync(logPath, $"[{DateTime.Now}] Resolved ArticleId: {articleId} via fallback SearchArticlesByNumberAsync\n");
                        }
                    }
                    catch (Exception ex)
                    {
                        await LogToFileAsync(logPath, $"[{DateTime.Now}] Exception in fallback SearchArticlesByNumberAsync: {ex.Message}\n");
                    }
                }
            }

            // 3. Dynamic OEM Synchronization (Only if OEM numbers are missing and product not already synced)
            bool isAlreadySynced = articleDb != null && articleDb.SpecificationsCount != null;
            if (!isAlreadySynced && (product.Oemnumbers == null || !product.Oemnumbers.Any()) && articleId > 100000)
            {
                try
                {
                    await LogToFileAsync(logPath, $"[{DateTime.Now}] Starting RapidAPI sync for resolved ArticleId: {articleId}...\n");
                    
                    var oemArticles = await _catalogService.GetOemsByArticleIdsAsync(new List<int> { (int)articleId });
                    
                    await LogToFileAsync(logPath, $"[{DateTime.Now}] API returned {(oemArticles == null ? "NULL" : oemArticles.Count.ToString())} articles.\n");
                    
                    var firstArticle = oemArticles?.FirstOrDefault();
                    if (firstArticle?.OemNo != null && firstArticle.OemNo.Any())
                    {
                        await LogToFileAsync(logPath, $"[{DateTime.Now}] Found {firstArticle.OemNo.Count} OEM numbers in API response.\n");
                        var newOems = new List<Oemnumber>();

                        // Deduplicate API response OEM numbers to prevent database unique index conflicts
                        var uniqueOemDtos = firstArticle.OemNo
                            .Where(o => !string.IsNullOrWhiteSpace(o.OemDisplayNo))
                            .GroupBy(o => o.OemDisplayNo.Trim(), StringComparer.OrdinalIgnoreCase)
                            .Select(g => g.First())
                            .ToList();

                        foreach (var oemDto in uniqueOemDtos)
                        {
                            var cleanedOem = oemDto.OemDisplayNo.Trim();
                            bool exists = await _context.Oemnumbers.AnyAsync(o => o.ProductKey == product.ProductKey && o.OemNumber == cleanedOem);
                            bool alreadyAdded = newOems.Any(o => string.Equals(o.OemNumber, cleanedOem, StringComparison.OrdinalIgnoreCase));

                            if (!exists && !alreadyAdded)
                            {
                                var newOem = new Oemnumber
                                {
                                    ProductKey = product.ProductKey,
                                    OemNumber = cleanedOem,
                                    Manufacturer = oemDto.OemBrand ?? "GENERIC",
                                    ReferenceType = "OEM",
                                    SearchLevel = "OEM"
                                };
                                _context.Oemnumbers.Add(newOem);
                                newOems.Add(newOem);
                            }
                        }

                        if (newOems.Any())
                        {
                            await LogToFileAsync(logPath, $"[{DateTime.Now}] Saving {newOems.Count} new OEM numbers to DB...\n");
                            await _context.SaveChangesAsync();
                            await LogToFileAsync(logPath, $"[{DateTime.Now}] DB save successful!\n");
                            foreach (var o in newOems)
                            {
                                product.Oemnumbers.Add(o);
                            }
                        }
                        else
                        {
                            await LogToFileAsync(logPath, $"[{DateTime.Now}] All OEM numbers from API already exist in DB.\n");
                        }
                    }
                    else
                    {
                        await LogToFileAsync(logPath, $"[{DateTime.Now}] API returned 0 OEM numbers for resolved article {articleId}.\n");
                    }
                }
                catch (Exception ex)
                {
                    await LogToFileAsync(logPath, $"[{DateTime.Now}] EXCEPTION in OEM sync: {ex.Message}\nStack: {ex.StackTrace}\nInnerException: {ex.InnerException?.Message}\n");
                    _logger.LogError(ex, "Error dynamically loading OEM numbers for ProductKey: {ProductKey}", id);
                }
            }

            // 4. GTIN/EAN & Technical Criteria (Kriterler) & Gallery & Analogues Dynamic Synchronization
            bool isSyncNeeded = !isAlreadySynced;

            if (isSyncNeeded && articleId > 100000)
            {
                try
                {
                    await LogToFileAsync(logPath, $"[{DateTime.Now}] Complete article sync is needed. Fetching complete details for ArticleId: {articleId}...\n");
                    var details = await _catalogService.GetCompleteArticleDetailAsync((int)articleId);
                    if (details != null)
                    {
                        await _catalogService.SyncCompleteArticleDetailToProductAsync(product.ProductKey!, details);
                        await LogToFileAsync(logPath, $"[{DateTime.Now}] Complete article details successfully synchronized!\n");
                        
                        // Re-fetch product to get the completely synchronized state including all populated relations and newly inserted records
                        var refreshedProduct = await _context.Products
                            .AsSplitQuery()
                            .Include(p => p.AllSupplier)
                            .Include(p => p.AllImages)
                            .Include(p => p.Manufacturer)
                            .Include(p => p.ProductCriteriaValues)
                                .ThenInclude(c => c.CriteriaType)
                            .Include(p => p.Oemnumbers)
                            .Include(p => p.ProductVehicleCompats)
                                .ThenInclude(c => c.Manufacturer)
                            .Include(p => p.ProductVehicleCompats)
                                .ThenInclude(c => c.Model)
                            .Include(p => p.ProductVehicleCompats)
                                .ThenInclude(c => c.Vehicle)
                            .Include(p => p.TaxRate)
                            .FirstOrDefaultAsync(m => m.ProductKey == product.ProductKey);
                            
                        if (refreshedProduct != null)
                        {
                            product = refreshedProduct;
                        }
                    }
                    else
                    {
                        await LogToFileAsync(logPath, $"[{DateTime.Now}] Complete details returned NULL for ArticleId {articleId}.\n");
                    }
                }
                catch (Exception ex)
                {
                    var innerMsg = ex.InnerException != null ? $"\nInnerException: {ex.InnerException.Message}" : "";
                    await LogToFileAsync(logPath, $"[{DateTime.Now}] EXCEPTION in Complete article sync: {ex.Message}{innerMsg}\nStack: {ex.StackTrace}\n");
                }
            }
            else
            {
                await LogToFileAsync(logPath, $"[{DateTime.Now}] All details are already present or ArticleId is invalid. Skipping complete sync.\n");
            }
        }
        else
        {
            await LogToFileAsync(logPath, $"[{DateTime.Now}] Product is local custom product (IsInTdc = false). Skipping API lookup.\n");
            if (!string.IsNullOrEmpty(product.CloneProductKey))
            {
                await LogToFileAsync(logPath, $"[{DateTime.Now}] Cloned product detected. Virtualizing metadata from master: {product.CloneProductKey}\n");
                
                // 1. Virtualize OEM references
                product.Oemnumbers = await _context.Oemnumbers
                    .Where(o => o.ProductKey == product.CloneProductKey)
                    .ToListAsync();
                    
                // 2. Virtualize Vehicle Compatibilities
                product.ProductVehicleCompats = await _context.ProductVehicleCompats
                    .Where(c => c.ProductKey == product.CloneProductKey)
                    .Include(c => c.Manufacturer)
                    .Include(c => c.Model)
                    .Include(c => c.Vehicle)
                    .ToListAsync();
                    
                // 3. Virtualize Technical Specifications / Criteria Values
                product.ProductCriteriaValues = await _context.ProductCriteriaValues
                    .Where(v => v.ProductKey == product.CloneProductKey)
                    .Include(v => v.CriteriaType)
                    .ToListAsync();
                    
                // 4. Virtualize Images (Hybrid Fallback)
                if (product.AllImages == null || !product.AllImages.Any())
                {
                    product.AllImages = await _context.AllImages
                        .Where(img => img.ProductKey == product.CloneProductKey)
                        .ToListAsync();
                }
            }
        }

        PriceResult price;
        bool isLoggedIn = User.Identity?.IsAuthenticated ?? false;

        if (isLoggedIn)
        {
            var userIdStr = User.FindFirst("UserId")?.Value;
            int.TryParse(userIdStr, out int userId);
            price = await _priceService.CalculatePriceAsync(product.ProductKey!, userId);
        }
        else
        {
            price = await _priceService.CalculatePriceForGroupAsync(product.ProductKey!, 0);
        }

        ViewBag.Analogues = await _context.ProductAnalogues
            .Where(a => a.SourceProductKey == product.ProductKey)
            .Include(a => a.TargetProduct)
                .ThenInclude(p => p.AllImages)
            .Include(a => a.TargetProduct)
                .ThenInclude(p => p.AllSupplier)
            .ToListAsync();

        // Yerine geçen ürün (Supersessions), Set/Kit içeriği (Components) ve Tamamlayıcı Aksesuarlar (Accessories)
        var pkLookup = product.ProductKey!;
        var supByKeys = await _context.ProductSupersessions.AsNoTracking()
            .Where(s => s.OldProductKey == pkLookup)
            .ToListAsync();
        var supNewKeys = supByKeys.Select(s => s.NewProductKey).Distinct().ToList();
        ViewBag.SupersededBy = supNewKeys.Count > 0
            ? await _context.Products.AsNoTracking().Where(p => !p.IsDeleted && p.ProductKey != null && supNewKeys.Contains(p.ProductKey)).ToListAsync()
            : new List<Product>();

        var compRows = await _context.ProductComponents.AsNoTracking()
            .Where(c => c.ParentProductKey == pkLookup)
            .OrderBy(c => c.SeqNo)
            .ToListAsync();
        var compKeys = compRows.Select(c => c.ComponentProductKey).Distinct().ToList();
        var compProds = compKeys.Count > 0
            ? await _context.Products.AsNoTracking().Where(p => !p.IsDeleted && p.ProductKey != null && compKeys.Contains(p.ProductKey)).ToDictionaryAsync(p => p.ProductKey!)
            : new Dictionary<string, Product>();
        ViewBag.KitComponents = compRows
            .Where(c => compProds.ContainsKey(c.ComponentProductKey))
            .Select(c => (Product: compProds[c.ComponentProductKey], Quantity: c.Quantity, Note: c.Note))
            .ToList();

        var accRows = await _context.ProductAccessories.AsNoTracking()
            .Where(a => a.ProductKey == pkLookup)
            .OrderBy(a => a.SeqNo)
            .ToListAsync();
        var accKeys = accRows.Select(a => a.AccessoryProductKey).Distinct().ToList();
        var accProds = accKeys.Count > 0
            ? await _context.Products.AsNoTracking().Where(p => !p.IsDeleted && p.IsActive == true && p.ProductKey != null && accKeys.Contains(p.ProductKey)).ToDictionaryAsync(p => p.ProductKey!)
            : new Dictionary<string, Product>();
        ViewBag.Accessories = accRows
            .Where(a => accProds.ContainsKey(a.AccessoryProductKey))
            .Select(a => (Product: accProds[a.AccessoryProductKey], Note: a.Note))
            .ToList();

        var viewModel = new ProductDetailViewModel
        {
            Product = product,
            Price = price,
            IsLoggedIn = isLoggedIn
        };

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> GetBrands(int typeId = 1)
    {
        try
        {
            var brands = await _catalogService.GetManufacturersAsync(typeId);
            return Json(brands.Select(b => new { 
                id = b.Id, 
                name = b.Name,
                logo = b.LogoPath,
                isPopular = b.IsPopular
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetBrands Error");
            return StatusCode(500, new { error = ex.Message, stackTrace = ex.StackTrace, inner = ex.InnerException?.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetAllSuppliers()
    {
        try
        {
            var suppliers = await _context.AllSuppliers
                .Where(s => s.IsActive)
                .OrderBy(s => s.SupplierName)
                .Select(s => new { id = s.SupplierId, name = s.SupplierName })
                .ToListAsync();
            return Json(suppliers);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAllSuppliers Error");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetAllProductNames()
    {
        try
        {
            var names = await _context.Products
                .Where(p => p.IsActive == true && p.ProductGroup != null && p.ProductGroup != "")
                .Select(p => p.ProductGroup)
                .Distinct()
                .OrderBy(n => n)
                .ToListAsync();
            return Json(names);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAllProductNames Error");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetModels(int manufacturerId, int typeId = 1)
    {
        var models = await _catalogService.GetModelsAsync(manufacturerId, typeId);
        return Json(models.Select(m => new { 
            model_id = m.Id, 
            model_name = m.Name
        }));
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetEngines(int modelId, int manufacturerId, int typeId = 1)
    {
        // Ensure engines are loaded from API and synced to local DB if not present
        await _catalogService.GetEnginesAsync(modelId, manufacturerId, typeId);

        // modelId ve manufacturerId artık Global ID'leri (OldId) olarak geliyor
        var vehicles = await _context.Vehicles
            .Where(v => v.ModelOldId == modelId && v.ManufacturerOldId == manufacturerId && v.IsActive)
            .ToListAsync();

        return Json(vehicles.Select(v => {
            var powerInfo = !string.IsNullOrEmpty(v.KWPower) ? $"{v.KWPower} kW / {v.Hpower} hp" : $"{v.Hpower} hp";
            var engineCode = !string.IsNullOrEmpty(v.EngineType) ? $" [{v.EngineType}]" : "";
            var fuel = !string.IsNullOrEmpty(v.FuelType) ? $" {v.FuelType}" : "";
            var period = !string.IsNullOrEmpty(v.ProductionPeriod) ? $" ({v.ProductionPeriod})" : "";
            
            return new { 
                engine_id = v.VehicleOldId ?? v.VehicleId, 
                engine_name = $"{v.EShortName} ({powerInfo}){fuel}{engineCode}{period}"
            };
        }));
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetVehicleDetails(int vehicleId)
    {
        var v = await _context.Vehicles
            .Include(v => v.Manufacturer)
            .Include(v => v.Model)
            .FirstOrDefaultAsync(v => v.VehicleOldId == vehicleId);

        if (v == null)
        {
            v = await _context.Vehicles
                .Include(v => v.Manufacturer)
                .Include(v => v.Model)
                .FirstOrDefaultAsync(v => v.VehicleId == vehicleId);
        }

        if (v != null && (string.IsNullOrEmpty(v.Hpower) || v.FuelType == "Bilinmiyor" || string.IsNullOrEmpty(v.EngineType)) && v.ModelOldId.HasValue && v.ManufacturerOldId.HasValue)
        {
            try
            {
                await _catalogService.GetEnginesAsync(v.ModelOldId.Value, v.ManufacturerOldId.Value);
                v = await _context.Vehicles
                    .Include(x => x.Manufacturer)
                    .Include(x => x.Model)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.VehicleId == v.VehicleId);
            }
            catch { }
        }

        if (v == null) return NotFound();

        return Json(new {
            manufacturer = v.Manufacturer?.CompanyName,
            model = v.Model?.ModelName,
            engine = v.EngineDesc ?? v.EShortName,
            period = v.ProductionPeriod,
            power = !string.IsNullOrEmpty(v.KWPower) && !string.IsNullOrEmpty(v.Hpower) ? $"{v.KWPower} kW / {v.Hpower} HP" : (!string.IsNullOrEmpty(v.Hpower) ? $"{v.Hpower} HP" : v.KWPower),
            fuel = v.FuelType != "Bilinmiyor" ? v.FuelType : null,
            engineType = v.EngineType,
            bodyType = v.BodyType,
            driveType = v.DriveType,
            cylinders = v.NumberOfCylinders,
            valves = v.NumberOfValves,
            capacity = v.CapacityTech
        });
    }

    [HttpGet]
    public async Task<IActionResult> FilterByVehicle(int? brandId, int? modelId, int? engineId)
    {
        if (!engineId.HasValue) return RedirectToAction("Index");

        // 1. Get compatible article numbers from API
        var apiArticles = await _catalogService.GetArticlesForVehicleAsync(engineId.Value);
        var articleNumbers = apiArticles
            .Select(a => (a.ArticleNumber ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper())
            .Where(no => !string.IsNullOrEmpty(no))
            .ToList();

        // 2. Filter products by these numbers (global + local union)
        var productsQuery = _context.Products.FromSqlRaw(StorefrontProductsUnionSql);

        var products = await productsQuery
            .Where(p => p.IsActive == true && !p.IsDeleted && p.CleanedProductNumber != null && articleNumbers.Contains(p.CleanedProductNumber))
            .Include(p => p.Manufacturer)
            .OrderByDescending(p => (p.QuantityInStock ?? 0) > 0)
            .ThenBy(p => p.ProductKey)
            .Take(100)
            .ToListAsync();

        string title = "Araç Arama Sonuçları";
        var viewModel = await BuildProductListViewModel(products, title);
        
        return View("Search", viewModel);
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> SearchByVin(string vin)
    {
        if (string.IsNullOrWhiteSpace(vin))
        {
            return Json(new { success = false, message = "Lütfen geçerli bir Şasi No (VIN) girin." });
        }

        var cleanVin = vin.Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");
        if (cleanVin.Length < 11)
        {
            return Json(new { success = false, message = "Şasi numarası (VIN) en az 11 (standart 17) karakter olmalıdır." });
        }

        try
        {
            // 1. Decode ISO 3779 VIN attributes (WMI, VDS, Chassis Code, Model Year)
            string wmi = cleanVin.Length >= 3 ? cleanVin.Substring(0, 3) : "";
            string vds = cleanVin.Length >= 9 ? cleanVin.Substring(3, 6) : "";
            string vis = cleanVin.Length > 9 ? cleanVin.Substring(9) : "";
            string? chassisCode = null;
            if (cleanVin.Length >= 8)
            {
                if (cleanVin.Substring(3, 3) == "ZZZ")
                {
                    chassisCode = cleanVin.Substring(6, 2); // e.g. VSSZZZ5FZLR... -> "5F"
                }
                else
                {
                    chassisCode = cleanVin.Substring(3, 3).Trim('Z');
                }
            }

            int? decodedYear = null;
            if (cleanVin.Length >= 10)
            {
                char yearChar = cleanVin[9];
                decodedYear = yearChar switch
                {
                    'A' => 2010, 'B' => 2011, 'C' => 2012, 'D' => 2013, 'E' => 2014,
                    'F' => 2015, 'G' => 2016, 'H' => 2017, 'J' => 2018, 'K' => 2019,
                    'L' => 2020, 'M' => 2021, 'N' => 2022, 'P' => 2023, 'R' => 2024,
                    'S' => 2025, 'T' => 2026,
                    '1' => 2001, '2' => 2002, '3' => 2003, '4' => 2004, '5' => 2005,
                    '6' => 2006, '7' => 2007, '8' => 2008, '9' => 2009,
                    'Y' => 2000, 'X' => 1999, 'W' => 1998, 'V' => 1997,
                    _ => null
                };
            }

            string decodedCountry = wmi.Length >= 2 ? (wmi[0] switch
            {
                'V' when wmi.StartsWith("VS") => "İspanya (Avrupa)",
                'V' when wmi.StartsWith("VF") || wmi.StartsWith("VR") => "Fransa (Avrupa)",
                'W' => "Almanya (Avrupa)",
                'Z' => "İtalya (Avrupa)",
                'T' when wmi.StartsWith("TM") => "Çekya (Avrupa)",
                'T' when wmi.StartsWith("TR") => "Macaristan (Avrupa)",
                'N' when wmi.StartsWith("NM") || wmi.StartsWith("NL") => "Türkiye",
                'S' when wmi[1] >= 'A' && wmi[1] <= 'M' => "Birleşik Krallık",
                'S' when wmi[1] >= 'N' && wmi[1] <= 'T' => "Almanya",
                'S' when wmi[1] >= 'U' && wmi[1] <= 'Z' => "Polonya",
                'U' when wmi.StartsWith("UU") => "Romanya",
                'J' => "Japonya",
                'K' => "Güney Kore",
                'L' => "Çin",
                '1' or '4' or '5' => "ABD",
                '2' => "Kanada",
                '3' => "Meksika",
                _ => "Avrupa / Global"
            }) : "Global";

            var res = await _catalogService.CheckVinAsync(cleanVin);
            if (res?.Data?.MatchingVehicles?.Array != null && res.Data.MatchingVehicles.Array.Any())
            {
                var apiVehicles = res.Data.MatchingVehicles.Array;
                var apiModels = res.Data.MatchingModels?.Array ?? new List<RapidApiVinMatchingModelDto>();
                var apiManus = res.Data.MatchingManufacturers?.Array ?? new List<RapidApiVinMatchingManufacturerDto>();

                // Identify which models match the decoded chassis code (e.g. "5F" in "LEON (5F1)" / "LEON ST (5F8)")
                var matchedModelIds = new HashSet<int>();
                if (!string.IsNullOrEmpty(chassisCode) && chassisCode.Length >= 2)
                {
                    foreach (var m in apiModels)
                    {
                        if (!string.IsNullOrEmpty(m.ModelName) && m.ModelName.Contains(chassisCode, StringComparison.OrdinalIgnoreCase))
                        {
                            matchedModelIds.Add(m.ModelId);
                        }
                    }
                }

                // Determine which models to sync full engine specs for (prioritize chassis-matched models)
                var modelsToSync = apiModels
                    .OrderByDescending(m => matchedModelIds.Contains(m.ModelId))
                    .Take(3)
                    .ToList();

                if (!modelsToSync.Any())
                {
                    modelsToSync = apiVehicles
                        .GroupBy(v => new { v.ModelId, v.ManuId })
                        .Select(g => new RapidApiVinMatchingModelDto { ModelId = g.Key.ModelId, ManuId = g.Key.ManuId, ModelName = g.First().CarName })
                        .Take(2)
                        .ToList();
                }

                // Ensure Manufacturers and Models exist in local DB, then sync their engines via GetEnginesAsync
                try
                {
                    foreach (var mDto in modelsToSync)
                    {
                        var manuName = apiManus.FirstOrDefault(x => x.ManuId == mDto.ManuId)?.ManuName
                                       ?? apiVehicles.FirstOrDefault(x => x.ManuId == mDto.ManuId)?.CarName?.Split(' ')[0]
                                       ?? "Bilinmeyen Marka";

                        var dbManu = await _context.Manufacturers.FirstOrDefaultAsync(m => m.ManufacturerOldId == mDto.ManuId);
                        if (dbManu == null)
                        {
                            dbManu = new Manufacturer
                            {
                                CompanyName = manuName.ToUpperInvariant(),
                                ShortName = manuName.ToUpperInvariant(),
                                ManufacturerOldId = mDto.ManuId,
                                IsInTdc = true,
                                IsActive = true
                            };
                            _context.Manufacturers.Add(dbManu);
                            await _context.SaveChangesAsync();
                        }

                        var dbModel = await _context.VehicleModels.FirstOrDefaultAsync(m => m.ModelOldId == mDto.ModelId);
                        if (dbModel == null)
                        {
                            dbModel = new VehicleModel
                            {
                                ManufacturerId = dbManu.ManufacturerId,
                                ManufacturerOldId = mDto.ManuId,
                                ModelOldId = mDto.ModelId,
                                ModelName = mDto.ModelName ?? "Bilinmeyen Model",
                                GroupLabel = mDto.ModelName ?? "Bilinmeyen Model",
                                VehicleTypeId = 1,
                                IsActive = true
                            };
                            _context.VehicleModels.Add(dbModel);
                            await _context.SaveChangesAsync();
                        }

                        // Sync full engine specs for this model into local DB
                        await _catalogService.GetEnginesAsync(mDto.ModelId, mDto.ManuId);
                    }
                }
                catch (Exception syncEx)
                {
                    _logger.LogWarning(syncEx, "Non-fatal warning syncing models/engines during SearchByVin for {Vin}", cleanVin);
                }

                // Load synced vehicles from local DB to enrich the VIN candidates with real HP/kW/EngineCode/Fuel/Years
                var candidateVehicleIds = apiVehicles.Select(v => (int?)v.VehicleId).ToList();
                var dbVehiclesMap = await _context.Vehicles
                    .AsNoTracking()
                    .Where(v => candidateVehicleIds.Contains(v.VehicleOldId))
                    .GroupBy(v => v.VehicleOldId!.Value)
                    .ToDictionaryAsync(g => g.Key, g => g.First());

                static int? ParseYear(string? dateStr)
                {
                    if (string.IsNullOrWhiteSpace(dateStr) || dateStr.Length < 4) return null;
                    if (int.TryParse(dateStr.Substring(0, 4), out var y) && y >= 1950 && y <= 2035) return y;
                    return null;
                }

                static string FormatPeriod(string? start, string? end, string? fallback)
                {
                    var y1 = ParseYear(start);
                    var y2 = ParseYear(end);
                    if (y1.HasValue)
                    {
                        string m1 = (start != null && start.Length >= 7) ? start.Substring(5, 2) + "." : "";
                        string m2 = (end != null && end.Length >= 7) ? end.Substring(5, 2) + "." : "";
                        return y2.HasValue ? $"{m1}{y1} - {m2}{y2}" : $"{m1}{y1} - Günümüz";
                    }
                    return fallback ?? "";
                }

                var enrichedList = apiVehicles.Select(av =>
                {
                    dbVehiclesMap.TryGetValue(av.VehicleId, out var dbV);
                    var modelInfo = apiModels.FirstOrDefault(m => m.ModelId == av.ModelId);
                    var manuInfo = apiManus.FirstOrDefault(m => m.ManuId == av.ManuId);

                    string brandName = manuInfo?.ManuName ?? av.CarName?.Split(' ')[0] ?? "Bilinmeyen";
                    string modelName = modelInfo?.ModelName ?? av.CarName ?? "";
                    string engineName = av.VehicleTypeDescription ?? dbV?.EngineDesc ?? dbV?.EShortName ?? "";

                    int? startYear = ParseYear(dbV?.ConstructionIntervalStart);
                    int? endYear = ParseYear(dbV?.ConstructionIntervalEnd);

                    bool isChassisMatch = matchedModelIds.Count == 0 || matchedModelIds.Contains(av.ModelId)
                                          || (!string.IsNullOrEmpty(chassisCode) && (av.CarName ?? "").Contains(chassisCode, StringComparison.OrdinalIgnoreCase));

                    bool isYearMatch = !decodedYear.HasValue || !startYear.HasValue
                                       || (decodedYear.Value >= startYear.Value && (!endYear.HasValue || decodedYear.Value <= endYear.Value));

                    string? kw = dbV?.KWPower;
                    string? hp = dbV?.Hpower;
                    string powerText = (!string.IsNullOrEmpty(kw) && !string.IsNullOrEmpty(hp))
                        ? $"{kw} kW / {hp} HP"
                        : (!string.IsNullOrEmpty(hp) ? $"{hp} HP" : "");

                    string periodText = FormatPeriod(dbV?.ConstructionIntervalStart, dbV?.ConstructionIntervalEnd, dbV?.ProductionPeriod);

                    return new
                    {
                        vehicleId = av.VehicleId,
                        modelId = av.ModelId,
                        modelName = modelName,
                        brandId = av.ManuId,
                        brandName = brandName,
                        carName = av.CarName ?? $"{brandName} {modelName} {engineName}".Trim(),
                        engineName = engineName,
                        powerKw = kw ?? "",
                        powerHp = hp ?? "",
                        powerText = powerText,
                        fuelType = (dbV?.FuelType != null && dbV.FuelType != "Bilinmiyor") ? dbV.FuelType : "",
                        engineCodes = dbV?.EngineType ?? "",
                        bodyType = dbV?.BodyType ?? "",
                        driveType = dbV?.DriveType ?? "",
                        capacityTech = dbV?.CapacityTech ?? "",
                        productionPeriod = periodText,
                        isChassisMatch = isChassisMatch,
                        isYearMatch = isYearMatch,
                        hasSpecs = !string.IsNullOrEmpty(hp) || !string.IsNullOrEmpty(dbV?.EngineType)
                    };
                }).ToList();

                // Smart Filtering:
                // 1) If we have candidates matching BOTH chassisCode (e.g. "5F") AND decodedYear (e.g. 2020) with synced specs, prioritize them!
                var filteredCandidates = enrichedList.Where(c => c.isChassisMatch && c.isYearMatch && c.hasSpecs).ToList();
                if (!filteredCandidates.Any())
                    filteredCandidates = enrichedList.Where(c => c.isChassisMatch && c.isYearMatch).ToList();
                if (!filteredCandidates.Any())
                    filteredCandidates = enrichedList.Where(c => c.isChassisMatch).ToList();
                if (!filteredCandidates.Any())
                    filteredCandidates = enrichedList;

                var bestMatch = filteredCandidates
                    .OrderByDescending(c => c.isChassisMatch)
                    .ThenByDescending(c => c.isYearMatch)
                    .ThenByDescending(c => c.hasSpecs)
                    .First();

                // Ensure the bestMatch exists in local DB if it wasn't part of the synced models
                if (!dbVehiclesMap.ContainsKey(bestMatch.vehicleId))
                {
                    try
                    {
                        await _catalogService.GetEnginesAsync(bestMatch.modelId, bestMatch.brandId);
                    }
                    catch { }
                }

                string primaryManufacturer = apiManus.FirstOrDefault(m => m.ManuId == bestMatch.brandId)?.ManuName ?? bestMatch.brandName;
                string primaryModelFamily = !string.IsNullOrEmpty(chassisCode) && matchedModelIds.Any()
                    ? string.Join(" / ", apiModels.Where(m => matchedModelIds.Contains(m.ModelId)).Select(m => m.ModelName))
                    : bestMatch.modelName;

                return Json(new
                {
                    success = true,
                    vin = cleanVin,
                    vinInfo = new
                    {
                        wmi = wmi,
                        vds = vds,
                        vis = vis,
                        chassisCode = chassisCode ?? "",
                        modelYear = decodedYear,
                        country = decodedCountry,
                        manufacturer = primaryManufacturer,
                        modelFamily = primaryModelFamily,
                        totalRawCount = apiVehicles.Count,
                        filteredCount = filteredCandidates.Count
                    },
                    vehicleId = bestMatch.vehicleId,
                    modelId = bestMatch.modelId,
                    brandId = bestMatch.brandId,
                    carName = bestMatch.carName,
                    candidates = filteredCandidates,
                    allCandidates = enrichedList
                });
            }
            else
            {
                return Json(new { success = false, message = "Girilen şasi numarasına ait araç katalogda bulunamadı. Lütfen 17 haneli şasi numarasını kontrol edin." });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SearchByVin for VIN: {Vin}", vin);
            return Json(new { success = false, message = "Sorgulama sırasında bir hata oluştu: " + ex.Message });
        }
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetCategories(int? brandId, int? modelId, int? engineId, int typeId = 1)
    {
        // Kullanıcının istediği hiyerarşik yapı:
        // 1. engineId (VehicleOldId) varsa onu kullan
        // 2. Yoksa modelId (ModelOldId) varsa onu kullan
        // 3. Yoksa brandId (ManufacturerOldId) varsa onu kullan
        
        int targetId = 0;
        if (engineId.HasValue && engineId.Value > 0) targetId = engineId.Value;
        else if (modelId.HasValue && modelId.Value > 0) targetId = modelId.Value;
        else if (brandId.HasValue && brandId.Value > 0) targetId = brandId.Value;

        if (targetId == 0) return Json(new List<object>());

        var categories = await _catalogService.GetCategoriesAsync(brandId, modelId, engineId, typeId);
        
        return Json(categories.Select(c => new { 
            id = c.Id, 
            name = c.Name,
            parentId = c.ParentId,
            hasChildren = c.HasChildren
        }));
    }

    [HttpGet]
    public async Task<IActionResult> GetArticlesByCategory(int vehicleId, int categoryId, int typeId = 1)
    {
        var vehicle = await _context.Vehicles
            .Include(v => v.Manufacturer)
            .Include(v => v.Model)
            .FirstOrDefaultAsync(v => v.VehicleOldId == vehicleId);

        if (vehicle == null)
        {
            vehicle = await _context.Vehicles
                .Include(v => v.Manufacturer)
                .Include(v => v.Model)
                .FirstOrDefaultAsync(v => v.VehicleId == vehicleId);
        }

        var apiArticles = await _catalogService.GetArticlesForVehicleAndCategoryAsync(vehicleId, categoryId, typeId);
        var articleNumbers = apiArticles
            .Select(a => (a.ArticleNumber ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper())
            .Where(no => !string.IsNullOrEmpty(no))
            .ToList();

        // Load products matching category and vehicle (global + local union)
        var productsQuery = _context.Products.FromSqlRaw(StorefrontProductsUnionSql);

        var products = await productsQuery
            .Where(p => p.IsActive == true && !p.IsDeleted && p.CleanedProductNumber != null && articleNumbers.Contains(p.CleanedProductNumber))
            .Include(p => p.Manufacturer)
            .OrderByDescending(p => (p.QuantityInStock ?? 0) > 0)
            .ThenBy(p => p.IsInTdc)
            .ThenBy(p => p.ProductKey)
            .Take(100)
            .ToListAsync();

        var combinedProducts = products;

        var allLocalProducts = combinedProducts;

        var keyMap = new Dictionary<string, string>();
        foreach (var p in allLocalProducts)
        {
            if (p.ProductKey != null)
            {
                if (!string.IsNullOrEmpty(p.CloneProductKey))
                {
                    var master = allLocalProducts.FirstOrDefault(m => m.ProductKey == p.CloneProductKey);
                    if (master != null && master.ProductNumber != null)
                    {
                        var normNo = master.ProductNumber.Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                        if (articleNumbers.Contains(normNo))
                        {
                            keyMap[normNo] = p.ProductKey;
                        }
                    }
                }

                if (p.ProductNumber != null)
                {
                    var normNo = p.ProductNumber.Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                    if (articleNumbers.Contains(normNo) && !keyMap.ContainsKey(normNo))
                    {
                        keyMap[normNo] = p.ProductKey;
                    }
                }
            }
        }
        ViewBag.ProductKeysMap = keyMap;

        // Diagnostic File Logging
        try
        {
            var logPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "details_log.txt");
            var logMsg = $"[{DateTime.Now}] GetArticlesByCategory: vehicleId={vehicleId}, categoryId={categoryId}\n" +
                         $"ArticleNumbers count: {articleNumbers.Count}, first few: {string.Join(", ", articleNumbers.Take(5))}\n" +
                         $"keyMap keys count: {keyMap.Count}, first few keys: {string.Join(", ", keyMap.Keys.Take(5))}\n" +
                         $"Is '31129' in keyMap? {keyMap.ContainsKey("31129")}\n";
            await LogToFileAsync(logPath, logMsg);
        }
        catch {}

        string title = "Kategori Sonuçları";
        
        var category = await _context.ProductGroups.FirstOrDefaultAsync(g => g.GroupId == categoryId);
        if (category != null) title = category.GroupName;
        else if (apiArticles.Any()) title = apiArticles.First().GenericArticleName;

        var localListViewModel = await BuildProductListViewModel(combinedProducts, title);

        var viewModel = new CategoryArticlesViewModel
        {
            CategoryName = title,
            VehicleId = vehicleId,
            CategoryId = categoryId,
            SelectedVehicle = vehicle,
            Articles = apiArticles ?? new(),
            LocalProducts = localListViewModel.Products
        };
        
        return View("CategoryResults", viewModel);
    }


    [HttpGet]
    public async Task<IActionResult> GetCriteria(int typeId, int productId, int vehicleId, int? supplierId = null)
    {
        // Eğer supplierId gelmediyse, o kategori/araç için ilk makul supplier'ı bulmaya çalışalım
        if (!supplierId.HasValue)
        {
            var apiArticles = await _catalogService.GetArticlesForVehicleAndCategoryAsync(vehicleId, productId, typeId);
            supplierId = apiArticles.FirstOrDefault(a => a.SupplierId.HasValue)?.SupplierId ?? 434; // Fallback to Brembo if none found
        }

        var criteria = await _catalogService.GetArticleCriteriaAsync(typeId, productId, vehicleId, supplierId.Value);
        return Json(criteria);
    }

    private async Task<ProductListViewModel> BuildProductListViewModel(List<Product> products, string query)
    {
        var viewModel = new ProductListViewModel { Query = query };
        int userId = 0;
        bool isLoggedIn = User.Identity?.IsAuthenticated ?? false;
        int? customerId = null;

        if (isLoggedIn)
        {
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (int.TryParse(userIdStr, out userId) && userId > 0)
            {
                var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.UserId == userId);
                if (userProfile != null)
                {
                    customerId = userProfile.CustomerId;
                }
            }
        }

        // Load Warehouses for the Customer or default global ones
        List<SupplierWarehouse> warehouses = new();
        if (customerId.HasValue)
        {
            warehouses = await _context.SupplierWarehouses
                .Where(w => w.CustomerId == customerId.Value && w.IsActive)
                .OrderBy(w => w.Priority)
                .ToListAsync();
        }

        if (!warehouses.Any())
        {
            warehouses = await _context.SupplierWarehouses
                .Where(w => w.CustomerId == null && w.IsActive)
                .OrderBy(w => w.Priority)
                .ToListAsync();
        }
        viewModel.Warehouses = warehouses;

        var productKeys = products.Select(p => p.ProductKey).Where(k => k != null).Distinct().ToList();
        var cloneKeys = products.Select(p => p.CloneProductKey).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
        var imageLookupKeys = productKeys.Union(cloneKeys).Distinct().ToList();
        var warehouseIds = warehouses.Select(w => w.WarehouseId).ToList();

        // Batch load inventory records for these products and warehouses
        var allInventories = await _context.Inventories
            .AsNoTracking()
            .Where(i => productKeys.Contains(i.ProductKey) && i.WarehouseId != null && warehouseIds.Contains(i.WarehouseId.Value))
            .ToListAsync();

        // Batch load OEM numbers matching the query using indexed CleanedOemNumber exact match (~0.5ms!)
        var cleanQuery = (query ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").ToUpper();
        var allMatchedOems = new List<Oemnumber>();
        if (!string.IsNullOrWhiteSpace(cleanQuery) && productKeys.Any())
        {
            allMatchedOems = await _context.Oemnumbers
                .AsNoTracking()
                .Where(o => productKeys.Contains(o.ProductKey) && o.CleanedOemNumber == cleanQuery)
                .ToListAsync();
        }

        // Batch load criteria values with type info
        var allCriteria = await _context.ProductCriteriaValues
            .AsNoTracking()
            .Include(c => c.CriteriaType)
            .Where(c => productKeys.Contains(c.ProductKey))
            .ToListAsync();

        // Batch load images (including cloned master product keys for fallback)
        var allImages = await _context.AllImages
            .AsNoTracking()
            .Where(img => imageLookupKeys.Contains(img.ProductKey))
            .OrderByDescending(img => img.IsPrimary == true)
            .ThenBy(img => img.DisplayOrder)
            .ToListAsync();

        foreach (var p in products)
        {
            var price = isLoggedIn 
                ? await _priceService.CalculatePriceAsync(p.ProductKey!, userId)
                : await _priceService.CalculatePriceForGroupAsync(p.ProductKey!, 0);

            var primaryImage = allImages
                .Where(img => img.ProductKey == p.ProductKey && !string.IsNullOrEmpty(img.ImageUrl))
                .Select(img => img.ImageUrl)
                .FirstOrDefault()
                ?? (!string.IsNullOrEmpty(p.CloneProductKey)
                    ? allImages
                        .Where(img => img.ProductKey == p.CloneProductKey && !string.IsNullOrEmpty(img.ImageUrl))
                        .Select(img => img.ImageUrl)
                        .FirstOrDefault()
                    : null)
                ?? "/images/no-image.png";

            // Find matching OEM number
            var matchedOems = allMatchedOems.Where(o => o.ProductKey == p.ProductKey).ToList();
            string foundVia = "";
            if (!string.IsNullOrWhiteSpace(cleanQuery))
            {
                if (matchedOems.Any())
                {
                    var first = matchedOems.First();
                    string refType = first.ReferenceType ?? "OE-Numarası";
                    if (refType.Equals("OEM", StringComparison.OrdinalIgnoreCase)) refType = "OE-Numarası";
                    else if (refType.Equals("Comparable", StringComparison.OrdinalIgnoreCase)) refType = "Karşılaştırma numarası";
                    else if (refType.Equals("Trade", StringComparison.OrdinalIgnoreCase)) refType = "Kullanım numarası";

                    var oemNumbersStr = string.Join(", ", matchedOems.Select(o => o.OemNumber).Distinct());
                    foundVia = $"Şunun aracılığıyla bulundu {refType} ({oemNumbersStr})";
                }
                else
                {
                    if ((p.ProductNumber ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper().Contains(cleanQuery))
                    {
                        foundVia = $"Şunun aracılığıyla bulundu Ürün numarası ({p.ProductNumber})";
                    }
                    else if (!string.IsNullOrEmpty(p.CloneProductKey))
                    {
                        foundVia = $"Lokal Ürün (Eşdeğer / Klon)";
                    }
                }
            }

            // Criteria
            var criteriaList = allCriteria
                .Where(c => c.ProductKey == p.ProductKey)
                .Select(c => $"{c.CriteriaType.CriteriaName}: {c.CriteriaValue}")
                .ToList();

            // Calculate stocks per warehouse
            var warehouseStocks = warehouses.ToDictionary(
                w => w.WarehouseId,
                w => allInventories
                    .Where(i => i.ProductKey == p.ProductKey && i.WarehouseId == w.WarehouseId)
                    .Sum(i => i.StockQuantity ?? 0)
            );

            viewModel.Products.Add(new ProductItemViewModel
            {
                ProductKey = p.ProductKey,
                ProductNumber = p.ProductNumber ?? "",
                ProductName = p.ProductName,
                BrandName = p.BrandName ?? "",
                Price = price,
                ImageUrl = primaryImage,
                FoundVia = foundVia,
                Criteria = criteriaList,
                PackagingUnitText = p.PackagingUnit.HasValue && p.PackagingUnit.Value > 0 ? $"Paketleme birimi: {p.PackagingUnit}" : null,
                QuantityPerPackagingUnitText = p.QuantityPerPackagingUnit.HasValue && p.QuantityPerPackagingUnit.Value > 0 ? $"Paketleme Birimi Başına Miktar: {p.QuantityPerPackagingUnit}" : null,
                QuantityInStock = p.QuantityInStock,
                WarehouseStocks = warehouseStocks
            });
        }
        return viewModel;
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        var model = new ErrorViewModel 
        { 
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier 
        };

        var exceptionHandlerPathFeature = HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>();
        if (exceptionHandlerPathFeature != null)
        {
            var exception = exceptionHandlerPathFeature.Error;
            model.ErrorMessage = exception.Message;
            model.StackTrace = exception.StackTrace;
            model.InnerExceptionMessage = exception.InnerException?.Message;

            try
            {
                var logDir = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                var errorPath = Path.Combine(logDir, "global_error_log.txt");
                var errMsg = $"[{DateTime.Now}] Unhandled Exception at {exceptionHandlerPathFeature.Path}: {exception.Message}\nStack: {exception.StackTrace}\nInner: {exception.InnerException?.Message}\n\n";
                System.IO.File.AppendAllText(errorPath, errMsg);
            }
            catch {}
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> GetBrandDetails(string brandName)
    {
        if (string.IsNullOrWhiteSpace(brandName)) return BadRequest();
        var m = await _context.Manufacturers
            .FirstOrDefaultAsync(x => x.CompanyName.ToLower() == brandName.ToLower() || x.ShortName.ToLower() == brandName.ToLower());
        if (m == null) return NotFound();
        return Json(new {
            companyName = m.CompanyName,
            shortName = m.ShortName ?? m.CompanyName,
            website = m.Website ?? "-",
            email = m.Email ?? "-",
            telephone = m.Telephone ?? "-",
            fax = m.Fax ?? "-",
            country = m.Country ?? "Türkiye",
            city = m.City ?? "",
            district = m.District ?? "",
            address = m.Address ?? m.Street ?? "Adres bilgisi bulunamadı."
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetOemNumbers(string productKey)
    {
        if (string.IsNullOrWhiteSpace(productKey)) return BadRequest();
        var oems = await _context.Oemnumbers
            .Where(o => o.ProductKey == productKey)
            .Select(o => new {
                manufacturer = o.Manufacturer ?? "GENERIC",
                oemNumber = o.OemNumber ?? ""
            })
            .ToListAsync();

        if (!oems.Any())
        {
            int lastUnderscore = productKey.LastIndexOf('_');
            if (lastUnderscore > 0)
            {
                string cleanedProductNumber = productKey.Substring(lastUnderscore + 1);
                try
                {
                    var searchRes = await _catalogService.SearchArticlesByArticleNoAsync(cleanedProductNumber);
                    if (searchRes?.Articles != null && searchRes.Articles.Any())
                    {
                        var matchedArticle = searchRes.Articles.FirstOrDefault(a => 
                            string.Equals(a.ArticleNumber.Replace(" ", "").Replace("-", "").Replace(".", "").ToLower(), cleanedProductNumber.ToLower(), StringComparison.OrdinalIgnoreCase)
                        ) ?? searchRes.Articles.FirstOrDefault();

                        if (matchedArticle != null && matchedArticle.OemNo != null && matchedArticle.OemNo.Any())
                        {
                            return Json(matchedArticle.OemNo.Select(o => new {
                                manufacturer = o.OemBrand ?? "GENERIC",
                                oemNumber = o.OemDisplayNo ?? ""
                            }));
                        }
                    }
                }
                catch {}
            }
        }

        return Json(oems);
    }

    [HttpGet]
    public async Task<IActionResult> GetCompatibleVehicles(string productKey)
    {
        if (string.IsNullOrWhiteSpace(productKey)) return BadRequest("ProductKey is required");

        try
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == productKey);
            if (product == null) return NotFound("Product not found");

            // Resolve Master / Cloned Product if applicable
            Product? masterProduct = null;
            if (!string.IsNullOrEmpty(product.CloneProductKey))
            {
                masterProduct = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == product.CloneProductKey || p.ProductNumber == product.CloneProductKey);
            }

            var resultList = new List<object>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var cars = new List<RapidApiCompatibleCarDto>();

            // 1. TecDoc / Catalog compatibility lookup for product itself (if TDC product or no clone)
            string searchArtNo = product.ProductNumber;
            string brandName = product.BrandName;
            int supplierId = product.AllSupplierId ?? 0;

            if (!string.IsNullOrWhiteSpace(searchArtNo) && (product.IsInTdc == true || masterProduct == null))
            {
                if (supplierId == 0)
                {
                    var searchRes = await _catalogService.SearchArticlesByArticleNoAsync(searchArtNo);
                    if (searchRes != null && searchRes.Articles != null && searchRes.Articles.Any())
                    {
                        var match = searchRes.Articles.FirstOrDefault(a => 
                            string.Equals(a.BrandName, brandName, StringComparison.OrdinalIgnoreCase)) 
                            ?? searchRes.Articles.FirstOrDefault();

                        if (match != null)
                        {
                            supplierId = match.SupplierId ?? 0;
                        }
                    }
                }

                if (supplierId > 0)
                {
                    var apiCars = await _catalogService.GetCompatibleVehiclesByNoAsync(searchArtNo, supplierId);
                    if (apiCars != null && apiCars.Any())
                    {
                        cars.AddRange(apiCars);
                    }
                }
            }

            // Fallback / Master lookup: if no catalog cars found and product is cloned, query catalog using master product
            if (!cars.Any() && masterProduct != null && !string.IsNullOrWhiteSpace(masterProduct.ProductNumber))
            {
                string mArtNo = masterProduct.ProductNumber;
                string mBrand = masterProduct.BrandName;
                int mSupplierId = masterProduct.AllSupplierId ?? 0;

                if (mSupplierId == 0)
                {
                    var searchRes = await _catalogService.SearchArticlesByArticleNoAsync(mArtNo);
                    if (searchRes != null && searchRes.Articles != null && searchRes.Articles.Any())
                    {
                        var match = searchRes.Articles.FirstOrDefault(a => 
                            string.Equals(a.BrandName, mBrand, StringComparison.OrdinalIgnoreCase)) 
                            ?? searchRes.Articles.FirstOrDefault();

                        if (match != null)
                        {
                            mSupplierId = match.SupplierId ?? 0;
                        }
                    }
                }

                if (mSupplierId > 0)
                {
                    var masterCars = await _catalogService.GetCompatibleVehiclesByNoAsync(mArtNo, mSupplierId);
                    if (masterCars != null && masterCars.Any())
                    {
                        cars.AddRange(masterCars);
                    }
                }
            }

            if (cars.Any())
            {
                foreach (var c in cars)
                {
                    var mfg = string.IsNullOrWhiteSpace(c.ManufacturerName) ? "DİĞER" : c.ManufacturerName.Trim().ToUpperInvariant();
                    var model = string.IsNullOrWhiteSpace(c.ModelName) ? "Diğer Model" : c.ModelName.Trim();
                    var engine = string.IsNullOrWhiteSpace(c.TypeEngineName) ? "Standart Motor" : c.TypeEngineName.Trim();
                    var key = $"{mfg}_{model}_{engine}_{c.VehicleId}";

                    if (!seenKeys.Contains(key))
                    {
                        seenKeys.Add(key);
                        resultList.Add(new {
                            vehicleId = c.VehicleId,
                            modelId = c.ModelId,
                            manufacturerName = mfg,
                            modelName = model,
                            typeEngineName = engine,
                            constructionIntervalStart = c.ConstructionIntervalStart,
                            constructionIntervalEnd = c.ConstructionIntervalEnd
                        });
                    }
                }
            }

            // 2. Local Database ProductVehicleCompats lookup
            var targetKeys = new List<string> { productKey };
            if (!string.IsNullOrEmpty(product.CloneProductKey) && !targetKeys.Contains(product.CloneProductKey))
            {
                targetKeys.Add(product.CloneProductKey);
            }
            if (masterProduct != null && !string.IsNullOrEmpty(masterProduct.ProductKey) && !targetKeys.Contains(masterProduct.ProductKey))
            {
                targetKeys.Add(masterProduct.ProductKey);
            }

            var localCompats = await _context.ProductVehicleCompats
                .Include(c => c.Manufacturer)
                .Include(c => c.Model)
                .Include(c => c.Vehicle)
                .Where(c => targetKeys.Contains(c.ProductKey))
                .ToListAsync();

            foreach (var lc in localCompats)
            {
                var mfg = (lc.Manufacturer?.CompanyName ?? lc.Manufacturer?.ShortName ?? "DİĞER").Trim().ToUpperInvariant();
                var model = (lc.Model?.ModelName ?? "Diğer Model").Trim();
                var engine = (lc.Vehicle?.EShortName ?? lc.Vehicle?.EngineType ?? "Standart Motor").Trim();
                var key = $"{mfg}_{model}_{engine}_{lc.VehicleId}";

                if (!seenKeys.Contains(key))
                {
                    seenKeys.Add(key);
                    resultList.Add(new {
                        vehicleId = lc.VehicleId ?? 0,
                        modelId = lc.ModelId ?? 0,
                        manufacturerName = mfg,
                        modelName = model,
                        typeEngineName = engine,
                        constructionIntervalStart = lc.Vehicle?.ConstructionIntervalStart ?? lc.Vehicle?.ProductionPeriod,
                        constructionIntervalEnd = lc.Vehicle?.ConstructionIntervalEnd,
                        kw = lc.Vehicle?.PowerKw ?? lc.Vehicle?.KWPower,
                        hp = lc.Vehicle?.PowerPs ?? lc.Vehicle?.Hpower,
                        cc = lc.Vehicle?.CapacityTech,
                        code = lc.Vehicle?.EngineType
                    });
                }
            }

            // 3. Hâlâ araç yoksa: muadil ve aynı OEM numarasını paylaşan ürünlerin araç uyumluluğu
            if (resultList.Count == 0)
            {
                var relKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var analogKeys = await _context.ProductAnalogues.AsNoTracking()
                    .Where(a => a.SourceProductKey != null && targetKeys.Contains(a.SourceProductKey) && a.TargetProductKey != null)
                    .Select(a => a.TargetProductKey!).Take(80).ToListAsync();
                foreach (var k in analogKeys) relKeys.Add(k);

                var myOems = await _context.Oemnumbers.AsNoTracking()
                    .Where(o => o.ProductKey != null && targetKeys.Contains(o.ProductKey) && o.CleanedOemNumber != null)
                    .Select(o => o.CleanedOemNumber!).Distinct().Take(60).ToListAsync();
                if (myOems.Count > 0)
                {
                    var shared = await _context.Oemnumbers.AsNoTracking()
                        .Where(o => o.CleanedOemNumber != null && myOems.Contains(o.CleanedOemNumber) && o.ProductKey != null && !targetKeys.Contains(o.ProductKey))
                        .Select(o => o.ProductKey!).Distinct().Take(120).ToListAsync();
                    foreach (var k in shared) relKeys.Add(k);
                }
                relKeys.RemoveWhere(k => targetKeys.Contains(k));

                if (relKeys.Count > 0)
                {
                    var relList = relKeys.Take(200).ToList();
                    var relCompats = await _context.ProductVehicleCompats.AsNoTracking()
                        .Include(c => c.Manufacturer).Include(c => c.Model).Include(c => c.Vehicle)
                        .Where(c => c.ProductKey != null && relList.Contains(c.ProductKey))
                        .Take(1500).ToListAsync();
                    foreach (var lc in relCompats)
                    {
                        var mfg = (lc.Manufacturer?.CompanyName ?? lc.Manufacturer?.ShortName ?? lc.VehicleBrand ?? "DİĞER").Trim().ToUpperInvariant();
                        var model = (lc.Model?.ModelName ?? "Diğer Model").Trim();
                        var engine = (lc.Vehicle?.EShortName ?? lc.Vehicle?.EngineType ?? "Standart Motor").Trim();
                        var key = $"{mfg}_{model}_{engine}_{lc.VehicleId}";
                        if (seenKeys.Add(key))
                        {
                            resultList.Add(new {
                                vehicleId = lc.VehicleId ?? 0,
                                modelId = lc.ModelId ?? 0,
                                manufacturerName = mfg,
                                modelName = model,
                                typeEngineName = engine,
                                constructionIntervalStart = lc.Vehicle?.ConstructionIntervalStart ?? lc.Vehicle?.ProductionPeriod,
                                constructionIntervalEnd = lc.Vehicle?.ConstructionIntervalEnd,
                                kw = lc.Vehicle?.PowerKw ?? lc.Vehicle?.KWPower,
                                hp = lc.Vehicle?.PowerPs ?? lc.Vehicle?.Hpower,
                                cc = lc.Vehicle?.CapacityTech,
                                code = lc.Vehicle?.EngineType
                            });
                        }
                    }

                    // Yerelde de yoksa katalogdan: TecDoc'ta kayıtlı en fazla 3 ilişkili üründen
                    if (resultList.Count == 0)
                    {
                        var tdcRel = await _context.Products.AsNoTracking()
                            .Where(p => relList.Contains(p.ProductKey) && p.IsInTdc == true && p.ProductNumber != null && p.AllSupplierId != null && p.AllSupplierId > 0)
                            .OrderBy(p => p.ProductKey).Take(3).ToListAsync();
                        foreach (var rp in tdcRel)
                        {
                            try
                            {
                                var rc = await _catalogService.GetCompatibleVehiclesByNoAsync(rp.ProductNumber!, rp.AllSupplierId ?? 0);
                                if (rc == null) continue;
                                foreach (var c in rc)
                                {
                                    var mfg = string.IsNullOrWhiteSpace(c.ManufacturerName) ? "DİĞER" : c.ManufacturerName.Trim().ToUpperInvariant();
                                    var model = string.IsNullOrWhiteSpace(c.ModelName) ? "Diğer Model" : c.ModelName.Trim();
                                    var engine = string.IsNullOrWhiteSpace(c.TypeEngineName) ? "Standart Motor" : c.TypeEngineName.Trim();
                                    if (seenKeys.Add($"{mfg}_{model}_{engine}_{c.VehicleId}"))
                                        resultList.Add(new { vehicleId = c.VehicleId, modelId = c.ModelId, manufacturerName = mfg, modelName = model, typeEngineName = engine, constructionIntervalStart = c.ConstructionIntervalStart, constructionIntervalEnd = c.ConstructionIntervalEnd });
                                }
                                if (resultList.Count > 0) break;
                            }
                            catch (Exception rex) { _logger.LogWarning(rex, "Related vehicle lookup failed for {Key}", rp.ProductKey); }
                        }
                    }
                }
            }

            return Json(resultList);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCompatibleVehicles for {ProductKey}", productKey);
            return Json(new List<object>());
        }
    }

    private static string TranslateCriteriaValue(string name, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        
        string nameLower = name.Trim().ToLowerInvariant();
        string valTrim = value.Trim();

        switch (nameLower)
        {
            case "montaj tarafı":
            case "montaj yonu":
            case "montaj yönü":
            case "fitting position":
                if (valTrim == "251") return "Tahrikli aks";
                if (valTrim == "250") return "Arka aks";
                if (valTrim == "252") return "Ön aks";
                if (valTrim == "253") return "Arka aks";
                break;

            case "malzeme":
            case "material":
                if (valTrim == "29") return "ACM (Polyacryl-Kautschuk)";
                if (valTrim == "5") return "NBR (Nitril-Bütadien-Kauçuk)";
                if (valTrim == "6") return "FPM (Flor-Kauçuk)";
                break;

            case "helezon türü":
            case "helezon turu":
            case "type of twist":
                if (valTrim == "WD") return "Sağ ve Sol yön (Değişken dönüşlü)"; // "Değişken dönüşlü" or "Sağ ve Sol yön (Değişken dönüşlü)"
                if (valTrim == "RD") return "Sağ dönüşlü";
                if (valTrim == "LD") return "Sol dönüşlü";
                break;

            case "toz koruması":
            case "toz korumasi":
            case "dust cover":
                if (valTrim == "0") return "Toz koruma dudağı ile";
                if (valTrim == "1") return "Toz koruma dudağı olmadan";
                break;
        }

        return value;
    }

    private async Task LogToFileAsync(string path, string contents)
    {
        try
        {
            await System.IO.File.AppendAllTextAsync(path, contents);
        }
        catch
        {
            // Suppress permission errors in production environments
        }
    }

    [HttpGet("Home/DbStatus")]
    public async Task<IActionResult> DbStatus()
    {
        var results = new List<string>();
        string[] dbPartitions = { "globalv7_muzcuk1", "globalv7_muzcuk2", "globalv7_muzcuk5" };
        
        // Check local table OEMNumbers if it exists
        try
        {
            var conn = _context.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
            {
                await conn.OpenAsync();
            }
            results.Add("Connection to main database opened successfully.");
            
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT name, type_desc FROM sys.indexes WHERE object_id = OBJECT_ID('OEMNumbers')";
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    results.Add("Indexes on local OEMNumbers:");
                    while (await reader.ReadAsync())
                    {
                        results.Add($"  - Index: {reader.GetString(0)} ({reader.GetString(1)})");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            results.Add($"Error checking local indexes: {ex.Message}");
        }

        // Check each partition database
        foreach (var dbName in dbPartitions)
        {
            results.Add($"\n--- Partition Database: {dbName} ---");
            try
            {
                var conn = _context.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open)
                {
                    await conn.OpenAsync();
                }
                
                // Check if DB exists and user can access it
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = $"SELECT DB_ID('{dbName}')";
                    var dbId = await cmd.ExecuteScalarAsync();
                    if (dbId == DBNull.Value || dbId == null)
                    {
                        results.Add($"Database {dbName} is NOT accessible or does not exist for this connection.");
                        continue;
                    }
                    results.Add($"Database {dbName} exists (ID: {dbId}).");
                }
                
                // Check computed column CleanedOemNumber
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = $@"
                        EXEC {dbName}.sys.sp_executesql N'
                            SELECT c.name, c.is_computed 
                            FROM sys.columns c
                            WHERE c.object_id = OBJECT_ID(''dbo.OEMNumbers'') AND c.name = ''CleanedOemNumber''';";
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            results.Add($"  CleanedOemNumber exists. Computed: {reader.GetBoolean(1)}");
                        }
                        else
                        {
                            results.Add("  CleanedOemNumber does NOT exist!");
                        }
                    }
                }
                
                // Check CleanedOemNumber index
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = $@"
                        EXEC {dbName}.sys.sp_executesql N'
                            SELECT i.name, i.type_desc 
                            FROM sys.indexes i
                            WHERE i.object_id = OBJECT_ID(''dbo.OEMNumbers'') AND i.name = ''IX_OEMNumbers_CleanedOemNumber''';";
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            results.Add($"  IX_OEMNumbers_CleanedOemNumber exists ({reader.GetString(1)}).");
                        }
                        else
                        {
                            results.Add("  IX_OEMNumbers_CleanedOemNumber does NOT exist!");
                        }
                    }
                }
                
                // Try to create the index and catch errors
                try
                {
                    results.Add("  Attempting to run DDL to verify/create index...");
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandTimeout = 300;
                        cmd.CommandText = $@"
                            EXEC {dbName}.sys.sp_executesql N'
                                IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = ''CleanedOemNumber'' AND object_id = OBJECT_ID(''dbo.OEMNumbers''))
                                BEGIN
                                    ALTER TABLE dbo.OEMNumbers ADD CleanedOemNumber AS (CONVERT([varchar](50),replace(replace(replace([oem_number],'' '',''''),''-'',''''),''.'','''')));
                                END
                                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = ''IX_OEMNumbers_CleanedOemNumber'' AND object_id = OBJECT_ID(''dbo.OEMNumbers''))
                                BEGIN
                                    CREATE NONCLUSTERED INDEX IX_OEMNumbers_CleanedOemNumber ON dbo.OEMNumbers(CleanedOemNumber);
                                END';";
                        await cmd.ExecuteNonQueryAsync();
                        results.Add("  DDL executed successfully (index exists or was created).");
                    }
                }
                catch (Exception ex)
                {
                    results.Add($"  DDL Execution Failed: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                results.Add($"Error checking {dbName}: {ex.Message}");
            }
        }
        
        return Content(string.Join("\n", results), "text/plain; charset=utf-8");
    }

    private async Task<Product?> GetProductOrCloneFromMasterAsync(string productKey)
    {
        var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == productKey);
        if (product == null)
        {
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
        return product;
    }
}

