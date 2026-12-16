using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using EMP.Services;
using EMP.Services.External;
using System.Text.Json;
using System.Text;
using System.IO;
using Microsoft.Extensions.DependencyInjection;

namespace EMP.Controllers;

[Authorize(Roles = "SuperAdmin,Admin")]

[Route("yoneticim")]

[Route("Admin")]

public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IDataImportService _importService;
    private readonly ICatalogService _catalogService;
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly ILogger<AdminController> _logger;

    public AdminController(ApplicationDbContext context, IDataImportService importService, ICatalogService catalogService, IWebHostEnvironment webHostEnvironment, ILogger<AdminController> logger)
    {
        _context = context;
        _importService = importService;
        _catalogService = catalogService;
        _webHostEnvironment = webHostEnvironment;
        _logger = logger;
    }

    [HttpGet]
    [Route("GetApiProductData")]
    public async Task<JsonResult> GetApiProductData(string articleNumber)
    {
        if (string.IsNullOrEmpty(articleNumber)) return Json(new { success = false });

        var results = await _catalogService.SearchArticlesByNumberAsync(articleNumber);
        var firstMatch = results.FirstOrDefault();

        if (firstMatch != null)
        {
            int? resolvedCatId = null;
            if (!string.IsNullOrWhiteSpace(firstMatch.GenericArticleName))
            {
                resolvedCatId = await ResolveCategoryIdByTitleAsync(firstMatch.GenericArticleName);
            }

            return Json(new 
            { 
                success = true, 
                brandName = firstMatch.BrandName,
                productName = firstMatch.GenericArticleName,
                articleId = firstMatch.ArticleId,
                categoryId = resolvedCatId,
                genericArticleId = resolvedCatId
            });
        }

        return Json(new { success = false, message = "Ürün dış katalogda bulunamadı." });
    }

    [HttpGet]
    [Route("SearchMasterProducts")]
    public async Task<JsonResult> SearchMasterProducts(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Json(new List<object>());
        }

        var cleanQuery = query.Replace(" ", "").Replace("-", "").ToUpper();

        var productsSource = _context.Products.FromSqlRaw(@"
            SELECT m.* 
            FROM dbo.""Products"" m
            LEFT JOIN ""Products"" t ON m.product_key = t.product_key
            WHERE t.product_key IS NULL
            UNION ALL
            SELECT * FROM ""Products""");

        var products = await productsSource
            .Where(p => p.IsInTdc && p.IsActive == true && 
                        (p.ProductNumber.Replace(" ", "").Replace("-", "").ToUpper().Contains(cleanQuery) ||
                         p.ProductName.ToUpper().Contains(query.ToUpper()) ||
                         (p.BrandName != null && p.BrandName.ToUpper().Contains(query.ToUpper())) ||
                         _context.Oemnumbers.Any(o => o.ProductKey == p.ProductKey && o.OemNumber.Replace(" ", "").Replace("-", "").ToUpper().Contains(cleanQuery))))
            .Take(20)
            .Select(p => new
            {
                productKey = p.ProductKey,
                productNumber = p.ProductNumber,
                brandName = p.BrandName,
                productName = p.ProductName,
                genericArticleId = _context.Articles.Where(a => a.ProductKey == p.ProductKey).Select(a => a.GenericArticleId).FirstOrDefault()
            })
            .ToListAsync();

        return Json(products);
    }

    [HttpGet]
    [Route("GetMasterProductCloneDetails")]
    public async Task<JsonResult> GetMasterProductCloneDetails(string productKey)
    {
        if (string.IsNullOrWhiteSpace(productKey))
        {
            return Json(new { success = false, message = "Ürün anahtarı boş olamaz." });
        }

        var productsSource = _context.Products.FromSqlRaw(@"
            SELECT m.* 
            FROM dbo.""Products"" m
            LEFT JOIN ""Products"" t ON m.product_key = t.product_key
            WHERE t.product_key IS NULL
            UNION ALL
            SELECT * FROM ""Products""");

        var master = await productsSource.FirstOrDefaultAsync(p => p.ProductKey == productKey);
        if (master == null)
        {
            return Json(new { success = false, message = "Master ürün bulunamadı." });
        }

        var article = await _context.Articles.FirstOrDefaultAsync(a => a.ProductKey == productKey);
        var oeList = await _context.Oemnumbers
            .Where(o => o.ProductKey == productKey && !string.IsNullOrEmpty(o.OemNumber))
            .Select(o => new { manufacturerName = o.Manufacturer ?? "", oeNumber = o.OemNumber ?? "" })
            .ToListAsync();

        var criteriaList = await _context.ProductCriteriaValues
            .Include(v => v.CriteriaType)
            .Where(v => v.ProductKey == productKey)
            .Select(v => new { criteriaTypeId = v.CriteriaTypeId, criteriaName = v.CriteriaType != null ? v.CriteriaType.CriteriaName : "", value = v.CriteriaValue ?? "" })
            .ToListAsync();

        // Akıllı Kategori Çözümleme (Klonlama için hiyerarşik kategori tespiti)
        int? resolvedCategoryId = null;

        // 1. master.CategoryIds içinde geçerli bir CategoryId var mı?
        if (!string.IsNullOrEmpty(master.CategoryIds))
        {
            var parts = master.CategoryIds.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                if (int.TryParse(part.Trim(), out var parsedId) && parsedId > 0)
                {
                    if (await _context.Categories.AnyAsync(c => c.CategoryId == parsedId && c.IsActive))
                    {
                        resolvedCategoryId = parsedId;
                        break;
                    }
                }
            }
        }

        // 2. article.GenericArticleId geçerli bir CategoryId mi?
        if (!resolvedCategoryId.HasValue && article?.GenericArticleId != null && article.GenericArticleId > 0)
        {
            if (await _context.Categories.AnyAsync(c => c.CategoryId == article.GenericArticleId.Value && c.IsActive))
            {
                resolvedCategoryId = article.GenericArticleId.Value;
            }
        }

        // 3. Fallback: Ürün başlığı veya adından akıllı kategori eşleme
        if (!resolvedCategoryId.HasValue)
        {
            string candidateTitle = (article?.ProductTitle ?? master.ProductName ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(candidateTitle))
            {
                resolvedCategoryId = await ResolveCategoryIdByTitleAsync(candidateTitle);
            }
        }

        // 4. Fallback 2: OEM Numaraları üzerinden eşdeğer ürünlerden kategori tespiti
        if (!resolvedCategoryId.HasValue && !string.IsNullOrEmpty(master.ProductKey))
        {
            try
            {
                var oemNumbers = await _context.Oemnumbers
                    .Where(o => o.ProductKey == master.ProductKey && o.CleanedOemNumber != null && o.CleanedOemNumber.Length >= 5)
                    .Select(o => o.CleanedOemNumber!)
                    .Distinct()
                    .Take(10)
                    .ToListAsync();

                if (oemNumbers.Any())
                {
                    var matchProductKeys = await _context.Oemnumbers
                        .Where(o => oemNumbers.Contains(o.CleanedOemNumber!) && o.ProductKey != master.ProductKey)
                        .Select(o => o.ProductKey)
                        .Distinct()
                        .Take(20)
                        .ToListAsync();

                    if (matchProductKeys.Any())
                    {
                        var matchingProduct = await _context.Products
                            .Where(p => matchProductKeys.Contains(p.ProductKey) && !string.IsNullOrEmpty(p.CategoryIds))
                            .Select(p => new { p.CategoryIds, p.ProductName })
                            .FirstOrDefaultAsync();

                        if (matchingProduct != null)
                        {
                            var parts = matchingProduct.CategoryIds!.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length > 0 && int.TryParse(parts[0], out var cId) && cId > 0)
                            {
                                resolvedCategoryId = cId;
                                if ((string.IsNullOrWhiteSpace(master.ProductName) || master.ProductName == master.ProductNumber) && !string.IsNullOrWhiteSpace(matchingProduct.ProductName))
                                {
                                    master.ProductName = matchingProduct.ProductName;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OEM fallback lookup failed for {ProductKey}", master.ProductKey);
            }
        }

        // 5. JIT / On-Demand RapidAPI Lookup: Hala çözümlenememişse RapidAPI'den anlık sorgula
        if (!resolvedCategoryId.HasValue && !string.IsNullOrWhiteSpace(master.ProductNumber))
        {
            try
            {
                var apiArticles = await _catalogService.SearchArticlesByNumberAsync(master.ProductNumber.Trim());
                var firstApi = apiArticles?.FirstOrDefault();
                if (firstApi != null && !string.IsNullOrWhiteSpace(firstApi.GenericArticleName))
                {
                    resolvedCategoryId = await ResolveCategoryIdByTitleAsync(firstApi.GenericArticleName);
                    if (string.IsNullOrWhiteSpace(master.ProductName) || master.ProductName == master.ProductNumber)
                    {
                        master.ProductName = firstApi.GenericArticleName;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "On-demand API lookup failed for {ProductNumber}", master.ProductNumber);
            }
        }

        // 6. Auto-healing: Eğer kategori çözümlendiyse ve master üründe CategoryIds boş idiyse tam hiyerarşi zinciriyle veritabanını güncelle
        if (resolvedCategoryId.HasValue && string.IsNullOrEmpty(master.CategoryIds))
        {
            try
            {
                master.CategoryIds = await GetCategoryAncestorChainAsync(resolvedCategoryId.Value);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Auto-healing CategoryIds failed for {ProductKey}", master.ProductKey);
            }
        }

        return Json(new
        {
            success = true,
            productKey = master.ProductKey,
            productNumber = master.ProductNumber,
            productName = master.ProductName,
            brandName = master.BrandName,
            allSupplierId = master.AllSupplierId,
            manufacturerId = master.ManufacturerId,
            categoryId = resolvedCategoryId,
            genericArticleId = resolvedCategoryId ?? article?.GenericArticleId,
            productTitle = article?.ProductTitle ?? master.ProductName,
            productSubTitle = article?.ProductSubTitle,
            oeReferences = oeList,
            criteria = criteriaList
        });
    }

    [HttpGet]
    [Route("DownloadBackup")]
    public async Task<IActionResult> DownloadBackup()
    {
        var tenantService = HttpContext.RequestServices.GetRequiredService<ITenantService>();
        var activeTenant = tenantService.GetCurrentTenant();
        
        if (activeTenant == null)
        {
            return BadRequest("Aktif kiracı bulunamadı.");
        }

        string schemaName = activeTenant.SchemaName ?? "dbo";
        string backupFileName = $"{activeTenant.TenantId}_backup_{DateTime.Now:yyyyMMdd_HHmmss}.sql";

        try
        {
            var sqlDumpBuilder = new StringBuilder();
            sqlDumpBuilder.AppendLine($"-- AutoPartsDB Tenant Backup");
            sqlDumpBuilder.AppendLine($"-- Tenant ID: {activeTenant.TenantId}");
            sqlDumpBuilder.AppendLine($"-- Schema: {schemaName}");
            sqlDumpBuilder.AppendLine($"-- Date: {DateTime.Now}");
            sqlDumpBuilder.AppendLine();
            sqlDumpBuilder.AppendLine($"CREATE SCHEMA IF NOT EXISTS \"{schemaName}\";");
            sqlDumpBuilder.AppendLine($"SET search_path TO \"{schemaName}\", shared, public;");
            sqlDumpBuilder.AppendLine();

            var tenantTables = new List<string>
            {
                "Products", "Inventories", "ProductCriteriaValues", "Users", 
                "Orders", "OrderItems", "Addresses", "AccountTransactions",
                "CustomerAccounts", "Customers", "CustomerGroups", "CustomerGroupPricings",
                "Discounts", "Invoices", "Payments", "SupplierWarehouses", "SupplierWarehouseShelves"
            };

            using (var conn = _context.Database.GetDbConnection())
            {
                if (conn.State != System.Data.ConnectionState.Open)
                {
                    await conn.OpenAsync();
                }

                foreach (var table in tenantTables)
                {
                    using (var checkCmd = conn.CreateCommand())
                    {
                        checkCmd.CommandText = $"SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = '{schemaName}' AND table_name = '{table}');";
                        var exists = (bool?)await checkCmd.ExecuteScalarAsync() ?? false;
                        if (!exists) continue;
                    }

                    sqlDumpBuilder.AppendLine($"-- Table: {table}");
                    sqlDumpBuilder.AppendLine($"TRUNCATE TABLE \"{schemaName}\".\"{table}\" CASCADE;");

                    var columns = new List<string>();
                    using (var colCmd = conn.CreateCommand())
                    {
                        colCmd.CommandText = $"SELECT column_name FROM information_schema.columns WHERE table_schema = '{schemaName}' AND table_name = '{table}' ORDER BY ordinal_position;";
                        using (var reader = await colCmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                columns.Add(reader.GetString(0));
                            }
                        }
                    }

                    if (columns.Count == 0) continue;

                    string colList = string.Join(", ", columns.Select(c => $"\"{c}\""));

                    using (var rowCmd = conn.CreateCommand())
                    {
                        rowCmd.CommandText = $"SELECT {colList} FROM \"{schemaName}\".\"{table}\";";
                        using (var reader = await rowCmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                var values = new List<string>();
                                for (int i = 0; i < reader.FieldCount; i++)
                                {
                                    if (reader.IsDBNull(i))
                                    {
                                        values.Add("NULL");
                                    }
                                    else
                                    {
                                        var val = reader.GetValue(i);
                                        if (val is string str)
                                        {
                                            values.Add($"'{str.Replace("'", "''")}'");
                                        }
                                        else if (val is DateTime dt)
                                        {
                                            values.Add($"'{dt:yyyy-MM-dd HH:mm:ss.ffffff}'");
                                        }
                                        else if (val is bool b)
                                        {
                                            values.Add(b ? "true" : "false");
                                        }
                                        else if (val is decimal || val is double || val is float || val is int || val is long || val is short)
                                        {
                                            values.Add(val.ToString()!.Replace(",", "."));
                                        }
                                        else
                                        {
                                            values.Add($"'{val.ToString()!.Replace("'", "''")}'");
                                        }
                                    }
                                }
                                sqlDumpBuilder.AppendLine($"INSERT INTO \"{schemaName}\".\"{table}\" ({colList}) VALUES ({string.Join(", ", values)});");
                            }
                        }
                    }
                    sqlDumpBuilder.AppendLine();
                }
            }

            var fileBytes = Encoding.UTF8.GetBytes(sqlDumpBuilder.ToString());
            return File(fileBytes, "application/sql", backupFileName);
        }
        catch (Exception ex)
        {
            return BadRequest($"Yedekleme başarısız oldu: {ex.Message}");
        }
    }

    [HttpGet]
    [Route("GetGlobalCloneSuggestion")]
    public async Task<JsonResult> GetGlobalCloneSuggestion(string brand, string partNumber)
    {
        if (string.IsNullOrEmpty(brand) || string.IsNullOrEmpty(partNumber))
        {
            return Json(new { success = false });
        }

        var cleanNum = partNumber.Replace(" ", "").Replace("-", "").ToUpper();

        var suggestion = await _context.GlobalCloneMappings
            .Where(m => m.LocalBrand.ToUpper() == brand.ToUpper() && 
                        m.LocalPartNumber.Replace(" ", "").Replace("-", "").ToUpper() == cleanNum)
            .OrderByDescending(m => m.MappedAt)
            .Select(m => m.MasterProductKey)
            .FirstOrDefaultAsync();

        if (suggestion != null)
        {
            var productsSource = _context.Products.FromSqlRaw(@"
                SELECT m.* 
                FROM dbo.""Products"" m
                LEFT JOIN ""Products"" t ON m.product_key = t.product_key
                WHERE t.product_key IS NULL
                UNION ALL
                SELECT * FROM ""Products""");

            var info = await productsSource
                .Where(p => p.ProductKey == suggestion)
                .Select(p => p.BrandName + " - " + p.ProductNumber + " (" + p.ProductName + ")")
                .FirstOrDefaultAsync();

            return Json(new { success = true, masterProductKey = suggestion, masterProductInfo = info });
        }

        return Json(new { success = false });
    }

    [Route("VeriAktarimMerkezi")]
    public IActionResult ImportCenter() => View();

    [HttpPost]
    [Route("KategorileriAktar")]
    public async Task<IActionResult> ImportCategories()
    {
        var result = await _importService.ImportCategoriesAsync();
        TempData["ImportResult"] = JsonSerializer.Serialize(result);
        return RedirectToAction("ImportCenter");
    }

    [HttpPost]
    [Route("MarkalariAktar")]
    public async Task<IActionResult> ImportBrands()
    {
        var result = await _importService.ImportBrandsAsync();
        TempData["ImportResult"] = JsonSerializer.Serialize(result);
        return RedirectToAction("ImportCenter");
    }

    [HttpPost]
    [Route("AraclariAktar")]
    public async Task<IActionResult> ImportVehicles()
    {
        var result = await _importService.ImportVehiclesAsync();
        TempData["ImportResult"] = JsonSerializer.Serialize(result);
        return RedirectToAction("ImportCenter");
    }

    [HttpPost]
    [Route("TedarikcileriAktar")]
    public async Task<IActionResult> ImportSuppliers()
    {
        var result = await _importService.ImportSuppliersAsync();
        TempData["ImportResult"] = JsonSerializer.Serialize(result);
        return RedirectToAction("ImportCenter");
    }

    [Route("TumTedarikciler")]
    public async Task<IActionResult> AllSuppliers(string? source, string? search)
    {
        var query = _context.AllSuppliers.AsQueryable();

        // 1. Source filter (global / tecdoc / local / all)
        if (!string.IsNullOrEmpty(source))
        {
            if (source.Equals("global", StringComparison.OrdinalIgnoreCase) || source.Equals("tecdoc", StringComparison.OrdinalIgnoreCase))
                query = query.Where(s => s.IsInTdc);
            else if (source.Equals("local", StringComparison.OrdinalIgnoreCase))
                query = query.Where(s => !s.IsInTdc);
        }

        // 2. Search
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            query = query.Where(s => s.SupplierName.Contains(search) || 
                                     (s.SupplierMatchCode != null && s.SupplierMatchCode.Contains(search)));
        }

        // KPI Counts
        ViewBag.TotalCount = await _context.AllSuppliers.CountAsync();
        ViewBag.TecDocCount = await _context.AllSuppliers.CountAsync(s => s.IsInTdc);
        ViewBag.GlobalCount = ViewBag.TecDocCount;
        ViewBag.LocalCount = await _context.AllSuppliers.CountAsync(s => !s.IsInTdc);
        ViewBag.CurrentSource = source ?? "";
        ViewBag.CurrentSearch = search ?? "";

        var suppliers = await query
            .OrderBy(s => s.SupplierName)
            .ToListAsync();

        return View(suppliers);
    }

    [HttpGet]
    [Route("TedarikciEkle")]
    public IActionResult CreateSupplier()
    {
        var supplier = new AllSupplier
        {
            IsInTdc = false, // Lokal tedarikçi olarak başlar
            IsActive = true,
            IsPopular = false,
            CreatedAt = DateTime.Now
        };
        return View("SupplierForm", supplier);
    }

    [HttpGet]
    [Route("TedarikciDuzenle/{id}")]
    public async Task<IActionResult> EditSupplier(int id)
    {
        var supplier = await _context.AllSuppliers.FindAsync(id);
        if (supplier == null)
        {
            TempData["Error"] = "Tedarikçi bulunamadı.";
            return RedirectToAction(nameof(AllSuppliers));
        }

        // GÜVENLİK ENGELİ: Global tedarikçileri düzenlenemez!
        if (supplier.IsInTdc)
        {
            TempData["Error"] = "Güvenlik Engeli: Global sistemine kayıtlı tedarikçiler düzenlenemez! Yalnızca lokal tedarikçiler üzerinde değişiklik yapılabilir.";
            return RedirectToAction(nameof(AllSuppliers));
        }

        return View("SupplierForm", supplier);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("TedarikciKaydet")]
    public async Task<IActionResult> SaveSupplier(AllSupplier model, bool isEdit)
    {
        if (!ModelState.IsValid)
        {
            return View("SupplierForm", model);
        }

        if (isEdit)
        {
            // Edit mode
            var supplier = await _context.AllSuppliers.FindAsync(model.SupplierId);
            if (supplier == null)
            {
                TempData["Error"] = "Güncellenmek istenen tedarikçi bulunamadı.";
                return RedirectToAction(nameof(AllSuppliers));
            }

            // GÜVENLİK ENGELİ: Global tedarikçileri değiştirilemez!
            if (supplier.IsInTdc)
            {
                TempData["Error"] = "Güvenlik Engeli: Global sistemine kayıtlı tedarikçiler değiştirilemez!";
                return RedirectToAction(nameof(AllSuppliers));
            }

            supplier.SupplierName = model.SupplierName;
            supplier.SupplierMatchCode = model.SupplierMatchCode;
            supplier.SupplierLogoName = model.SupplierLogoName;
            supplier.S3Image = model.S3Image;
            supplier.IsActive = model.IsActive;
            supplier.IsPopular = model.IsPopular;
            supplier.Street = model.Street;
            supplier.City = model.City;
            supplier.PostalCode = model.PostalCode;
            supplier.Phone = model.Phone;
            supplier.Email = model.Email;
            supplier.Website = model.Website;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Lokal tedarikçi başarıyla güncellendi.";
        }
        else
        {
            // Create mode
            // Check if SupplierId is specified
            if (model.SupplierId == 0)
            {
                // Auto-generate: Max(SupplierId) + 1
                int maxId = 0;
                if (await _context.AllSuppliers.AnyAsync())
                {
                    maxId = await _context.AllSuppliers.MaxAsync(s => s.SupplierId);
                }
                model.SupplierId = maxId + 1;
            }
            else
            {
                // Check if manually specified ID already exists
                var exists = await _context.AllSuppliers.AnyAsync(s => s.SupplierId == model.SupplierId);
                if (exists)
                {
                    ModelState.AddModelError("SupplierId", "Bu ID'ye sahip bir tedarikçi zaten mevcut. Lütfen benzersiz bir ID girin veya boş bırakın.");
                    return View("SupplierForm", model);
                }
            }

            model.IsInTdc = model.IsInTdc; // Lokal tedarikçi (false)
            model.CreatedAt = DateTime.Now;
            _context.AllSuppliers.Add(model);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Yeni lokal tedarikçi başarıyla eklendi.";
        }

        return RedirectToAction(nameof(AllSuppliers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("TedarikciSil/{id}")]
    public async Task<IActionResult> DeleteSupplier(int id)
    {
        var supplier = await _context.AllSuppliers.FindAsync(id);
        if (supplier == null)
        {
            TempData["Error"] = "Silinmek istenen tedarikçi bulunamadı.";
            return RedirectToAction(nameof(AllSuppliers));
        }

        // GÜVENLİK ENGELİ: Global tedarikçileri kesinlikle silinemez!
        if (supplier.IsInTdc)
        {
            TempData["Error"] = "Güvenlik Engeli: Global sistemine kayıtlı tedarikçiler kesinlikle silinemez!";
            return RedirectToAction(nameof(AllSuppliers));
        }

        // Lokal tedarikçiye bağlı aktif ürün kontrolü
        var hasProducts = await _context.Products.AnyAsync(p => p.AllSupplierId == id && !p.IsDeleted);
        if (hasProducts)
        {
            TempData["Error"] = $"'{supplier.SupplierName}' adlı lokal tedarikçiye bağlı aktif ürünler bulunmaktadır. Tedarikçiyi silmeden önce ürünlerini silmeli veya başka bir tedarikçiye aktarmalısınız.";
            return RedirectToAction(nameof(AllSuppliers));
        }

        _context.AllSuppliers.Remove(supplier);
        await _context.SaveChangesAsync();
        
        TempData["Success"] = $"'{supplier.SupplierName}' adlı lokal tedarikçi başarıyla silindi.";
        return RedirectToAction(nameof(AllSuppliers));
    }

    [HttpPost]
    [Route("HizliTedarikciEkle")]
    public async Task<IActionResult> QuickCreateSupplier(string supplierName, string? matchCode)
    {
        if (string.IsNullOrWhiteSpace(supplierName))
        {
            return Json(new { success = false, message = "Tedarikçi / Marka adı boş bırakılamaz." });
        }

        var trimmedName = supplierName.Trim();
        var existing = await _context.AllSuppliers
            .FirstOrDefaultAsync(s => s.SupplierName.ToLower() == trimmedName.ToLower());

        if (existing != null)
        {
            return Json(new 
            { 
                success = true, 
                supplierId = existing.SupplierId, 
                supplierName = existing.SupplierName, 
                isExisting = true, 
                isInTdc = existing.IsInTdc,
                message = $"'{existing.SupplierName}' adlı marka/tedarikçi zaten mevcut, seçildi." 
            });
        }

        int maxId = 0;
        if (await _context.AllSuppliers.AnyAsync())
        {
            maxId = await _context.AllSuppliers.MaxAsync(s => s.SupplierId);
        }

        var newSupplier = new AllSupplier
        {
            SupplierId = maxId + 1,
            SupplierName = trimmedName.ToUpper(),
            SupplierMatchCode = !string.IsNullOrWhiteSpace(matchCode) ? matchCode.Trim().ToUpper() : null,
            IsInTdc = false, // Lokal tedarikçi
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        _context.AllSuppliers.Add(newSupplier);
        await _context.SaveChangesAsync();

        return Json(new 
        { 
            success = true, 
            supplierId = newSupplier.SupplierId, 
            supplierName = newSupplier.SupplierName, 
            isExisting = false, 
            isInTdc = false,
            message = $"'{newSupplier.SupplierName}' adlı yeni lokal marka/tedarikçi başarıyla oluşturuldu ve seçildi." 
        });
    }

    [HttpPost]
    [Route("DownloadManufacturerLogos")]
    public async Task<IActionResult> DownloadManufacturerLogos()
    {
        var result = await _importService.DownloadManufacturerLogosAsync();
        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(ImportCenter));
    }

    [HttpPost]
    [Route("ToggleManufacturerStatus")]
    public async Task<IActionResult> ToggleManufacturerStatus(int id, string type, bool value)
    {
        var manufacturer = await _context.Manufacturers.FindAsync(id);
        if (manufacturer == null) return NotFound();

        if (type == "popular")
            manufacturer.IsPopular = value;
        else if (type == "active")
            manufacturer.IsActive = value;

        await _context.SaveChangesAsync();
        return Json(new { success = true });
    }

    [HttpPost]
    [Route("ToggleSupplierStatus")]
    public async Task<IActionResult> ToggleSupplierStatus(int id, string type, bool value)
    {
        var supplier = await _context.AllSuppliers.FindAsync(id);
        if (supplier == null) return NotFound();

        if (type == "popular")
            supplier.IsPopular = value;
        else if (type == "active")
            supplier.IsActive = value;

        await _context.SaveChangesAsync();
        return Json(new { success = true });
    }

    [Route("LogoIndir")]
    public async Task<IActionResult> DownloadSupplierLogos(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            // Eğer URL gelmezse varsayılan bir uyarı verilebilir veya boş geçilebilir
            return RedirectToAction("ImportCenter");
        }
        var result = await _importService.DownloadSupplierLogosAsync(url);
        TempData["ImportResult"] = JsonSerializer.Serialize(result);
        return RedirectToAction("ImportCenter");
    }

    [HttpPost]
    [Route("UrunleriAktar")]
    public async Task<IActionResult> ImportProducts()
    {
        var result = await _importService.ImportProductsAsync();
        TempData["ImportResult"] = JsonSerializer.Serialize(result);
        return RedirectToAction("ImportCenter");
    }

    [HttpGet]
    [Route("SyncOpelData")]
    public async Task<IActionResult> SyncOpelData()
    {
        try
        {
            // 1. Sync Manufacturers first to ensure Opel is in our DB
            var manufacturers = await _catalogService.GetManufacturersAsync();
            var opel = manufacturers.FirstOrDefault(m => m.Name.Contains("OPEL", StringComparison.OrdinalIgnoreCase));
            
            if (opel == null) return Content("Opel manufacturer not found in API response.");

            // 2. Sync Models for Opel (this automatically triggers SyncModelsAsync in the service)
            var models = await _catalogService.GetModelsAsync(opel.Id);
            
            // 3. Sync Engines for the first 5 models as a quick test
            int syncCount = 0;
            foreach (var model in models.Take(5))
            {
                await _catalogService.GetEnginesAsync(model.Id, opel.Id);
                syncCount++;
            }

            return Content($"Başarılı! Opel (ID: {opel.Id}) - {models.Count} model ve ilk {syncCount} modelin motor seçenekleri senkronize edildi.");
        }
        catch (Exception ex)
        {
            return Content("Senkronizasyon hatası: " + ex.Message + "\n" + ex.StackTrace);
        }
    }

    [HttpGet]
    [Route("SyncAllActiveVehicles")]
    public async Task<IActionResult> SyncAllActiveVehicles()
    {
        try
        {
            // 1. Sadece aktif olan markaları getir
            var activeManufacturers = await _context.Manufacturers
                .Where(m => m.IsActive == true && m.ManufacturerOldId != null)
                .ToListAsync();

            if (!activeManufacturers.Any()) return Content("Aktif marka bulunamadı. Lütfen önce markaları aktarın ve bazılarını aktif yapın.");

            int totalModelsSynced = 0;
            int totalVehiclesSynced = 0;
            int manufacturersProcessed = 0;

            foreach (var m in activeManufacturers)
            {
                _logger.LogInformation("Checking vehicles for {Brand} (ID: {Id})...", m.CompanyName, m.ManufacturerOldId);
                
                // 1. Önce veritabanında bu markanın modelleri var mı kontrol et
                var existingModels = await _context.VehicleModels
                    .Where(vm => vm.ManufacturerOldId == m.ManufacturerOldId)
                    .ToListAsync();

                List<RapidApiModelDto> models;
                if (existingModels.Any())
                {
                    _logger.LogInformation("{Brand} için yerel veritabanında {Count} model bulundu, API atlanıyor.", m.CompanyName, existingModels.Count);
                    models = existingModels.Select(em => new RapidApiModelDto { 
                        Id = em.ModelOldId ?? 0, 
                        Name = em.ModelName ?? "" 
                    }).ToList();
                }
                else
                {
                    _logger.LogInformation("{Brand} için API'den modeller çekiliyor...", m.CompanyName);
                    models = await _catalogService.GetModelsAsync(m.ManufacturerOldId!.Value);
                    totalModelsSynced += models.Count;
                }

                // 2. Her model için motorları kontrol et
                foreach (var model in models)
                {
                    var existingEngines = await _context.Vehicles
                        .Where(v => v.ModelOldId == model.Id)
                        .AnyAsync();

                    if (existingEngines)
                    {
                        // Bu modelin motorları zaten var, atla
                        continue;
                    }

                    _logger.LogInformation("Model {ModelName} (ID: {ModelId}) için motorlar çekiliyor...", model.Name, model.Id);
                    var engines = await _catalogService.GetEnginesAsync(model.Id, m.ManufacturerOldId.Value);
                    totalVehiclesSynced += engines.Count;
                }

                manufacturersProcessed++;
            }

            return Content($"İşlem Tamamlandı!\n" +
                           $"- İşlenen Marka Sayısı: {manufacturersProcessed}\n" +
                           $"- Senkronize Edilen Model Sayısı: {totalModelsSynced}\n" +
                           $"- Senkronize Edilen Motor/Varyant Sayısı: {totalVehiclesSynced}\n" +
                           $"Veritabanınız güncellendi.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Toplu araç senkronizasyonu sırasında hata oluştu.");
            return Content("Toplu senkronizasyon hatası: " + ex.Message);
        }
    }

    [Route("")]
    [Route("Index")]
    public async Task<IActionResult> Index(bool classic = false)
    {
        // Süper admin ENDER1 yönetim paneline yönlenir; ?classic=true eski genel bakışı gösterir.
        if (!classic && User.IsInRole("SuperAdmin"))
            return RedirectToAction("Index", "AdminApp");

        var today = DateTime.Today;
        var firstDayOfMonth = new DateTime(today.Year, today.Month, 1);

        var model = new DashboardViewModel
        {
            TotalProducts = await _context.Products.CountAsync(),
            TotalManufacturers = await _context.Manufacturers.CountAsync(),
            TotalCustomers = await _context.Customers.CountAsync(),
            TotalOrders = await _context.Orders.CountAsync(),
            PendingOrders = await _context.Orders.CountAsync(o => o.Status == "Pending"),
            TotalSales = await _context.Orders.Where(o => o.Status != "Cancelled").SumAsync(o => (decimal?)o.TotalAmount) ?? 0,
            
            TodaySales = await _context.Orders
                .Where(o => o.OrderDate >= today && o.Status != "Cancelled")
                .SumAsync(o => (decimal?)o.TotalAmount) ?? 0,
            
            ThisMonthSales = await _context.Orders
                .Where(o => o.OrderDate >= firstDayOfMonth && o.Status != "Cancelled")
                .SumAsync(o => (decimal?)o.TotalAmount) ?? 0,

            TotalCashBalance = await _context.CashDesks.SumAsync(d => (decimal?)d.CurrentBalance) ?? 0,
            
            LowStockAlerts = await _context.Products
                .Where(p => p.Inventories.Any(i => p.QuantityInStock <= i.ReorderLevel))
                .CountAsync(),
            
            AdminName = User.Identity?.Name ?? "Admin"
        };

        ViewBag.RecentOrders = await _context.Orders
            .Include(o => o.User)
            .OrderByDescending(o => o.OrderDate)
            .Take(5)
            .ToListAsync();

        // Chart Data: Last 7 Days Sales
        var last7Days = Enumerable.Range(0, 7)
            .Select(i => today.AddDays(-i))
            .OrderBy(d => d)
            .ToList();

        var salesData = new List<decimal>();
        foreach (var day in last7Days)
        {
            var nextDay = day.AddDays(1);
            var daySales = await _context.Orders
                .Where(o => o.OrderDate >= day && o.OrderDate < nextDay && o.Status != "Cancelled")
                .SumAsync(o => (decimal?)o.TotalAmount) ?? 0;
            salesData.Add(daySales);
        }
        ViewBag.SalesLabels = last7Days.Select(d => d.ToString("dd MMM")).ToList();
        ViewBag.SalesData = salesData;

        return View(model);
    }

    // --- Customer Management ---

    [Route("KritikStokRaporu")]
    public async Task<IActionResult> CriticalStockReport()
    {
        var criticalProducts = await _context.Products
            .Include(p => p.Inventories)
            .Include(p => p.Manufacturer)
            .Where(p => p.Inventories.Any(i => p.QuantityInStock <= i.ReorderLevel))
            .ToListAsync();
        
        return View(criticalProducts);
    }

    [Route("Musteriler")]
    public async Task<IActionResult> Customers()
    {
        ViewBag.Tenants = await _context.OurCustomers.Where(t => t.IsActive).OrderBy(t => t.Name).ToListAsync();
        var customers = await _context.Customers
            .Include(c => c.Group)
            .Include(c => c.Users)
            .Where(c => string.IsNullOrEmpty(c.CariType) || c.CariType == "Customer" || c.CariType == "Vendor" || c.CariType == "Both")
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();
        
        return View(customers);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriOnayla/{id}")]
    public async Task<IActionResult> ApproveCustomer(int id)
    {
        var customer = await _context.Customers.FindAsync(id);
        if (customer != null)
        {
            customer.IsActive = true;
            await _context.SaveChangesAsync();
            TempData["Success"] = $"\"{customer.CompanyName}\" adlı müşteri hesabı başarıyla onaylandı ve aktifleştirildi.";
        }
        return RedirectToAction("Customers");
    }

    [HttpGet]
    [Route("MusteriDuzenle/{id}")]
    public async Task<IActionResult> EditCustomer(int id)
    {
        var customer = await _context.Customers.FindAsync(id);
        if (customer == null) return NotFound();

        var model = new CustomerEditViewModel
        {
            CustomerId = customer.CustomerId,
            CompanyName = customer.CompanyName,
            TaxNumber = customer.TaxNumber,
            TaxOffice = customer.TaxOffice,
            GroupId = customer.GroupId ?? 0,
            IsActive = customer.IsActive ?? true,
            CustomerNo = customer.CustomerNo,
            City = customer.City,
            AccountingNo = customer.AccountingNo,
            AdvisorName = customer.AdvisorName,
            Groups = await _context.CustomerGroups.ToListAsync()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriDuzenle/{id}")]
    public async Task<IActionResult> EditCustomer(CustomerEditViewModel model)
    {
        if (ModelState.IsValid)
        {
            var customer = await _context.Customers.FindAsync(model.CustomerId);
            if (customer == null) return NotFound();

            customer.CompanyName = model.CompanyName;
            customer.TaxNumber = model.TaxNumber;
            customer.TaxOffice = model.TaxOffice;
            customer.GroupId = model.GroupId;
            customer.IsActive = model.IsActive;
            customer.CustomerNo = model.CustomerNo;
            customer.City = model.City;
            customer.AccountingNo = model.AccountingNo;
            customer.AdvisorName = model.AdvisorName;

            await _context.SaveChangesAsync();
            return RedirectToAction("Customers");
        }

        model.Groups = await _context.CustomerGroups.ToListAsync();
        return View(model);
    }

    [HttpGet]
    [Route("MusteriEkle")]
    public async Task<IActionResult> CreateCustomer()
    {
        var model = new RegisterViewModel();
        ViewBag.Groups = await _context.CustomerGroups.ToListAsync();
        
        // Load countries & initial cities of Turkey
        ViewBag.Countries = await _context.Countries.OrderBy(c => c.CountryName).ToListAsync();
        var tr = await _context.Countries.FirstOrDefaultAsync(c => c.BinaryCode == "TR");
        if (tr != null)
        {
            model.CountryId = tr.CountryId;
            ViewBag.Cities = await _context.Cities.Where(c => c.CountryId == tr.CountryId).OrderBy(c => c.CityName).ToListAsync();
        }
        else
        {
            ViewBag.Cities = new List<City>();
        }
        ViewBag.Districts = new List<District>();

        // Load employees
        ViewBag.Employees = await _context.Users
            .Where(u => u.CustomerId == null && !u.IsDeleted)
            .OrderBy(u => u.FirstName)
            .Select(u => new { UserId = u.UserId, FullName = u.FirstName + " " + u.LastName })
            .ToListAsync();
        
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriEkle")]
    public async Task<IActionResult> CreateCustomer(RegisterViewModel model)
    {
        if (ModelState.IsValid)
        {
            if (await _context.AuthUsers.AnyAsync(u => u.Email == model.Email))
            {
                ModelState.AddModelError("", "Bu e-posta adresi zaten kullanımda.");
                await PopulateCreateCustomerViewBags(model);
                return View(model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var customer = new Customer
                {
                    CompanyName = model.CompanyName,
                    GroupId = model.GroupId,
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    CustomerNo = model.CustomerNo,
                    AccountingNo = model.AccountingNo,
                    CountryId = model.CountryId,
                    CityId = model.CityId,
                    DistrictId = model.DistrictId,
                    DanismanId = model.DanismanId,
                    TaxNumber = model.TaxNumber,
                    TaxOffice = model.TaxOffice,
                    Phone = model.Phone,
                    Fax = model.Fax,
                    Address = model.Address,
                    Description = model.Description,
                    CreditLimit = model.CreditLimit,
                    StockGormeYetkisi = model.StockGormeYetkisi,
                    IhracatCalismaSartlari = model.IhracatCalismaSartlari,
                    PreferredCurrency = model.PreferredCurrency,
                    GeriyeDonukBorcKontrol = model.GeriyeDonukBorcKontrol,
                    SevkIrsaliyesiGonderilsinMi = model.SevkIrsaliyesiGonderilsinMi,
                    OdemeTuruId = model.OdemeTuruId,
                    Email = model.Email,
                    IsDeleted = false,
                    CariType = model.CariType ?? "Customer"
                };

                // Sync old City string value for backward compatibility
                if (model.CityId != null)
                {
                    var c = await _context.Cities.FindAsync(model.CityId);
                    if (c != null)
                    {
                        customer.City = c.CityName;
                    }
                }

                // Sync old AdvisorName string value for backward compatibility
                if (model.DanismanId != null)
                {
                    var adv = await _context.Users.FindAsync(model.DanismanId);
                    if (adv != null)
                    {
                        customer.AdvisorName = adv.FirstName + " " + adv.LastName;
                    }
                }

                _context.Customers.Add(customer);
                await _context.SaveChangesAsync();

                // Create default account
                var account = new CustomerAccount
                {
                    CustomerId = customer.CustomerId,
                    Currency = "TRY",
                    CurrentBalance = 0,
                    CreditLimit = 0,
                    LastUpdated = DateTime.Now
                };
                _context.CustomerAccounts.Add(account);
                await _context.SaveChangesAsync();

                var authUser = new AuthUser
                {
                    UserName = model.Email,
                    NormalizedUserName = model.Email.ToUpper(),
                    Email = model.Email,
                    NormalizedEmail = model.Email.ToUpper(),
                    EmailConfirmed = true,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password),
                    SecurityStamp = Guid.NewGuid().ToString(),
                    ConcurrencyStamp = Guid.NewGuid().ToString()
                };

                var role = await _context.AuthRoles.FirstOrDefaultAsync(r => r.RoleName == "Customer");
                if (role != null) authUser.Roles.Add(role);

                _context.AuthUsers.Add(authUser);
                await _context.SaveChangesAsync();

                var profile = new User
                {
                    FirstName = model.FirstName,
                    LastName = model.LastName,
                    Email = model.Email,
                    IdentityUserId = authUser.Id,
                    CustomerId = customer.CustomerId,
                    CreatedAt = DateTime.Now,
                    IsDeleted = false
                };
                _context.Users.Add(profile);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
                return RedirectToAction("Customers");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                var errMsg = ex.Message;
                if (ex.InnerException != null)
                {
                    errMsg += " | İç Hata: " + ex.InnerException.Message;
                    if (ex.InnerException.InnerException != null)
                    {
                        errMsg += " | Detay: " + ex.InnerException.InnerException.Message;
                    }
                }
                ModelState.AddModelError("", "Hata oluştu: " + errMsg);
            }
        }

        await PopulateCreateCustomerViewBags(model);
        return View(model);
    }

    [HttpPost]
    [Route("MusterileriIceriAktar")]
    public async Task<IActionResult> ImportCustomers([FromBody] ImportRequest<Customer> request)
    {
        if (!User.IsInRole("SuperAdmin"))
        {
            return Json(new { success = false, message = "Bu işlemi gerçekleştirmek için SuperAdmin yetkisine sahip olmalısınız." });
        }

        if (request == null || request.Data == null || !request.Data.Any())
        {
            return Json(new { success = false, message = "Aktarılacak müşteri verisi bulunamadı." });
        }

        // Dinamik olarak kiracı şemasını değiştir (SuperAdmin farklı firmaya yüklemek istemişse)
        if (!string.IsNullOrEmpty(request.TargetTenantId))
        {
            var tenantService = HttpContext.RequestServices.GetRequiredService<ITenantService>();
            var targetTenant = tenantService.GetTenantById(request.TargetTenantId);
            if (targetTenant != null && !string.IsNullOrEmpty(targetTenant.SchemaName))
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(targetTenant.SchemaName, "^[a-zA-Z_][a-zA-Z0-9_]*$"))
                {
                    var safeSearchPath = $"{targetTenant.SchemaName}, dbo, public";
                    await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('search_path', {safeSearchPath}, false);");
                }
            }
        }

        var models = request.Data;

        // Excel veya payload içerisindeki mükerrer kodlu veya isimli satırları temizleyip tekilleştiriyoruz
        var uniqueModels = models
            .Where(m => !string.IsNullOrWhiteSpace(m.CompanyName))
            .GroupBy(m => string.IsNullOrWhiteSpace(m.CustomerNo) ? m.CompanyName.Trim().ToUpper() : m.CustomerNo.Trim().ToUpper())
            .Select(g => g.First())
            .ToList();

        try
        {
            int addedCount = 0;
            int updatedCount = 0;

            foreach (var item in uniqueModels)
            {
                if (string.IsNullOrEmpty(item.CompanyName))
                    continue;

                // Müşteri No veya CompanyName ile eşleşen mevcut bir kayıt var mı kontrol et
                Customer? existing = null;
                if (!string.IsNullOrEmpty(item.CustomerNo))
                {
                    existing = await _context.Customers.FirstOrDefaultAsync(c => c.CustomerNo == item.CustomerNo && !c.IsDeleted);
                }
                if (existing == null)
                {
                    existing = await _context.Customers.FirstOrDefaultAsync(c => c.CompanyName == item.CompanyName && !c.IsDeleted);
                }

                if (existing != null)
                {
                    // Update existing
                    existing.CompanyName = item.CompanyName;
                    existing.TaxNumber = item.TaxNumber;
                    existing.TaxOffice = item.TaxOffice;
                    existing.Phone = item.Phone;
                    existing.Address = item.Address;
                    existing.City = item.City;
                    existing.AccountingNo = item.AccountingNo;
                    existing.Description = item.Description;
                    if (!string.IsNullOrEmpty(item.Email))
                    {
                        existing.Email = item.Email;
                    }
                    if (item.CreditLimit.HasValue)
                    {
                        existing.CreditLimit = item.CreditLimit;
                    }
                    
                    _context.Customers.Update(existing);
                    updatedCount++;
                }
                else
                {
                    // Create new customer
                    item.IsActive = true;
                    item.IsDeleted = false;
                    item.CreatedAt = DateTime.Now;
                    
                    _context.Customers.Add(item);
                    await _context.SaveChangesAsync(); // Save to get CustomerId

                    // 1. Create CustomerAccount
                    var account = new CustomerAccount
                    {
                        CustomerId = item.CustomerId,
                        Currency = item.PreferredCurrency ?? "TRY",
                        CurrentBalance = 0,
                        CreditLimit = item.CreditLimit ?? 0,
                        LastUpdated = DateTime.Now
                    };
                    _context.CustomerAccounts.Add(account);

                    // 2. Create AuthUser and local User profile if email is provided
                    if (!string.IsNullOrWhiteSpace(item.Email))
                    {
                        var email = item.Email.Trim();
                        // Check if AuthUser already exists
                        var authExists = await _context.AuthUsers.AnyAsync(u => u.Email == email);
                        if (!authExists)
                        {
                            var authUser = new AuthUser
                            {
                                UserName = email,
                                NormalizedUserName = email.ToUpper(),
                                Email = email,
                                NormalizedEmail = email.ToUpper(),
                                EmailConfirmed = true,
                                PasswordHash = BCrypt.Net.BCrypt.HashPassword("123456"), // Default password
                                SecurityStamp = Guid.NewGuid().ToString(),
                                ConcurrencyStamp = Guid.NewGuid().ToString()
                            };

                            var role = await _context.AuthRoles.FirstOrDefaultAsync(r => r.RoleName == "Customer");
                            if (role != null) authUser.Roles.Add(role);

                            _context.AuthUsers.Add(authUser);
                            await _context.SaveChangesAsync(); // Save to get AuthUser ID

                            var profile = new User
                            {
                                FirstName = item.CompanyName.Length > 40 ? item.CompanyName.Substring(0, 40) : item.CompanyName,
                                LastName = "Yetkilisi",
                                Email = email,
                                IdentityUserId = authUser.Id,
                                CustomerId = item.CustomerId,
                                CreatedAt = DateTime.Now,
                                IsDeleted = false,
                                Role = "Customer"
                            };
                            _context.Users.Add(profile);
                        }
                    }

                    addedCount++;
                }
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true, added = addedCount, updated = updatedCount });
        }
        catch (Exception ex)
        {
            var errMsg = ex.Message;
            if (ex.InnerException != null) errMsg += " | " + ex.InnerException.Message;
            return Json(new { success = false, message = "Hata oluştu: " + errMsg });
        }
    }

    private async Task PopulateCreateCustomerViewBags(RegisterViewModel model)
    {
        ViewBag.Groups = await _context.CustomerGroups.ToListAsync();
        ViewBag.Countries = await _context.Countries.OrderBy(c => c.CountryName).ToListAsync();
        
        if (model.CountryId != null)
        {
            ViewBag.Cities = await _context.Cities.Where(c => c.CountryId == model.CountryId).OrderBy(c => c.CityName).ToListAsync();
        }
        else
        {
            var tr = await _context.Countries.FirstOrDefaultAsync(c => c.BinaryCode == "TR");
            if (tr != null)
            {
                ViewBag.Cities = await _context.Cities.Where(c => c.CountryId == tr.CountryId).OrderBy(c => c.CityName).ToListAsync();
            }
            else
            {
                ViewBag.Cities = new List<City>();
            }
        }

        if (model.CityId != null)
        {
            ViewBag.Districts = await _context.Districts.Where(d => d.CityId == model.CityId).OrderBy(d => d.DistrictName).ToListAsync();
        }
        else
        {
            ViewBag.Districts = new List<District>();
        }

        // Load employees
        ViewBag.Employees = await _context.Users
            .Where(u => u.CustomerId == null && !u.IsDeleted)
            .OrderBy(u => u.FirstName)
            .Select(u => new { UserId = u.UserId, FullName = u.FirstName + " " + u.LastName })
            .ToListAsync();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriSil/{id}")]
    public async Task<IActionResult> DeleteCustomer(int id)
    {
        var customer = await _context.Customers
            .Include(c => c.Employees)
            .Include(c => c.Addresses)
            .Include(c => c.CustomerAccounts)
            .FirstOrDefaultAsync(c => c.CustomerId == id);

        if (customer == null) return NotFound();

        // Bağlı kullanıcı profili (User) ve AuthUser kayıtlarını bul
        var linkedUsers = await _context.Users
            .Include(u => u.IdentityUser)
            .Where(u => u.CustomerId == id)
            .ToListAsync();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // AuthUser ve User profillerini sil
            foreach (var user in linkedUsers)
            {
                if (user.IdentityUser != null)
                    _context.AuthUsers.Remove(user.IdentityUser);
                _context.Users.Remove(user);
            }

            // Bağlı hesap ve adres kayıtlarını sil
            _context.CustomerAccounts.RemoveRange(customer.CustomerAccounts);
            _context.Addresses.RemoveRange(customer.Addresses);

            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Success"] = $"{customer.CompanyName} başarıyla silindi.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Silme işlemi başarısız: " + ex.Message;
        }

        return RedirectToAction("Customers");
    }

    [Route("MusteriDetay/{id}")]
    public async Task<IActionResult> CustomerDetails(int id)
    {
        var customer = await _context.Customers
            .Include(c => c.Group)
            .Include(c => c.Users)
            .Include(c => c.Addresses)
            .Include(c => c.CustomerAccounts)
                .ThenInclude(a => a.AccountTransactions)
            .Include(c => c.CustomerTargets)
            .FirstOrDefaultAsync(c => c.CustomerId == id);

        if (customer == null) return NotFound();

        var userIds = customer.Users.Select(u => (int?)u.UserId).ToList();
        ViewBag.Orders = await _context.Orders
            .Where(o => o.UserId != null && userIds.Contains(o.UserId))
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();

        ViewBag.Groups = await _context.CustomerGroups.ToListAsync();
        
        // Geographical Lookups for Dropdowns
        ViewBag.Countries = await _context.Countries.OrderBy(c => c.CountryName).ToListAsync();
        
        var selectedCountryId = customer.CountryId;
        if (selectedCountryId == null)
        {
            var turkey = await _context.Countries.FirstOrDefaultAsync(c => c.BinaryCode == "TR");
            if (turkey != null)
            {
                selectedCountryId = turkey.CountryId;
                customer.CountryId = turkey.CountryId;
            }
        }
        
        if (selectedCountryId != null)
        {
            ViewBag.Cities = await _context.Cities.Where(c => c.CountryId == selectedCountryId).OrderBy(c => c.CityName).ToListAsync();
        }
        else
        {
            ViewBag.Cities = new List<City>();
        }

        if (customer.CityId != null)
        {
            ViewBag.Districts = await _context.Districts.Where(d => d.CityId == customer.CityId).OrderBy(d => d.DistrictName).ToListAsync();
        }
        else
        {
            ViewBag.Districts = new List<District>();
        }

        // Internal Users as Advisors (Danışman)
        ViewBag.Employees = await _context.Users
            .Where(u => u.CustomerId == null && !u.IsDeleted)
            .OrderBy(u => u.FirstName)
            .Select(u => new { UserId = u.UserId, FullName = u.FirstName + " " + u.LastName })
            .ToListAsync();
        
        return View(customer);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriDetayKaydet/{id}")]
    public async Task<IActionResult> SaveCustomerDetails(int id, Customer model)
    {
        var customer = await _context.Customers.FindAsync(id);
        if (customer == null) return NotFound();

        customer.CompanyName = model.CompanyName;
        customer.TaxNumber = model.TaxNumber;
        customer.TaxOffice = model.TaxOffice;
        customer.Phone = model.Phone;
        customer.Fax = model.Fax;
        customer.Address = model.Address;
        customer.Description = model.Description;
        customer.Email = model.Email;
        customer.CreditLimit = model.CreditLimit;
        
        customer.CountryId = model.CountryId;
        customer.CityId = model.CityId;
        customer.DistrictId = model.DistrictId;
        
        customer.StockGormeYetkisi = model.StockGormeYetkisi;
        customer.DanismanId = model.DanismanId;
        customer.IhracatCalismaSartlari = model.IhracatCalismaSartlari;
        
        customer.GroupId = model.GroupId;
        customer.PreferredCurrency = model.PreferredCurrency;
        customer.AccountingNo = model.AccountingNo;
        customer.CustomerNo = model.CustomerNo;
        
        customer.IsActive = model.IsActive;
        customer.CariType = model.CariType;
        customer.GeriyeDonukBorcKontrol = model.GeriyeDonukBorcKontrol;
        customer.SevkIrsaliyesiGonderilsinMi = model.SevkIrsaliyesiGonderilsinMi;
        customer.OdemeTuruId = model.OdemeTuruId;

        // Sync old AdvisorName string value for backward compatibility
        if (model.DanismanId != null)
        {
            var adv = await _context.Users.FindAsync(model.DanismanId);
            if (adv != null)
            {
                customer.AdvisorName = adv.FirstName + " " + adv.LastName;
            }
        }
        else
        {
            customer.AdvisorName = null;
        }

        // Sync old City string value for backward compatibility
        if (model.CityId != null)
        {
            var c = await _context.Cities.FindAsync(model.CityId);
            if (c != null)
            {
                customer.City = c.CityName;
            }
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = "Müşteri bilgileri başarıyla güncellendi.";
        return RedirectToAction(nameof(CustomerDetails), new { id = id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriAdresEkle/{customerId}")]
    public async Task<IActionResult> AddCustomerAddress(int customerId, string AddressName, string FullName, string CellPhone, string AddressLine1, string City, string District, string PostalCode, bool IsDefault)
    {
        var address = new Address
        {
            CustomerId = customerId,
            AddressName = AddressName,
            FullName = FullName,
            CellPhone = CellPhone,
            AddressLine1 = AddressLine1,
            City = City,
            District = District,
            PostalCode = PostalCode,
            IsDefault = IsDefault
        };

        if (IsDefault)
        {
            var otherAddresses = await _context.Addresses.Where(a => a.CustomerId == customerId).ToListAsync();
            foreach (var addr in otherAddresses)
            {
                addr.IsDefault = false;
            }
        }

        _context.Addresses.Add(address);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Sevk adresi başarıyla eklendi.";
        return RedirectToAction(nameof(CustomerDetails), new { id = customerId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriAdresSil/{addressId}")]
    public async Task<IActionResult> DeleteCustomerAddress(int addressId)
    {
        var address = await _context.Addresses.FindAsync(addressId);
        if (address == null) return NotFound();

        address.IsDeleted = true;
        await _context.SaveChangesAsync();
        TempData["Success"] = "Adres başarıyla silindi.";
        return RedirectToAction(nameof(CustomerDetails), new { id = address.CustomerId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriKullaniciEkle/{customerId}")]
    public async Task<IActionResult> AddCustomerUser(int customerId, string Name, string Email, string Username, string Phone, string Password)
    {
        if (await _context.AuthUsers.AnyAsync(u => u.Email == Email || u.UserName == Username))
        {
            TempData["Error"] = "Bu e-posta veya kullanıcı adı zaten kullanımda.";
            return RedirectToAction(nameof(CustomerDetails), new { id = customerId });
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var authUser = new AuthUser
            {
                UserName = Username,
                NormalizedUserName = Username.ToUpper(),
                Email = Email,
                NormalizedEmail = Email.ToUpper(),
                EmailConfirmed = true,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password),
                SecurityStamp = Guid.NewGuid().ToString(),
                ConcurrencyStamp = Guid.NewGuid().ToString()
            };

            var role = await _context.AuthRoles.FirstOrDefaultAsync(r => r.RoleName == "Customer");
            if (role != null) authUser.Roles.Add(role);

            _context.AuthUsers.Add(authUser);
            await _context.SaveChangesAsync();

            var names = Name.Split(' ');
            var firstName = names[0];
            var lastName = names.Length > 1 ? string.Join(" ", names.Skip(1)) : "-";

            var profile = new User
            {
                FirstName = firstName,
                LastName = lastName,
                Email = Email,
                IdentityUserId = authUser.Id,
                CustomerId = customerId,
                CreatedAt = DateTime.Now
            };
            _context.Users.Add(profile);
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
            TempData["Success"] = "Kullanıcı başarıyla eklendi.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            var errMsg = ex.Message;
            if (ex.InnerException != null)
            {
                errMsg += " | İç Hata: " + ex.InnerException.Message;
                if (ex.InnerException.InnerException != null)
                {
                    errMsg += " | Detay: " + ex.InnerException.InnerException.Message;
                }
            }
            TempData["Error"] = "Hata oluştu: " + errMsg;
        }

        return RedirectToAction(nameof(CustomerDetails), new { id = customerId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MusteriHedefKaydet/{customerId}")]
    public async Task<IActionResult> SaveCustomerTargets(int customerId, int year, string targetType, 
        decimal month1, decimal month2, decimal month3, decimal month4, decimal month5, decimal month6, 
        decimal month7, decimal month8, decimal month9, decimal month10, decimal month11, decimal month12)
    {
        var target = await _context.CustomerTargets.FirstOrDefaultAsync(t => 
            t.CustomerId == customerId && t.Year == year && t.TargetType == targetType);

        if (target == null)
        {
            target = new CustomerTarget
            {
                CustomerId = customerId,
                Year = year,
                TargetType = targetType
            };
            _context.CustomerTargets.Add(target);
        }

        target.Month1 = month1;
        target.Month2 = month2;
        target.Month3 = month3;
        target.Month4 = month4;
        target.Month5 = month5;
        target.Month6 = month6;
        target.Month7 = month7;
        target.Month8 = month8;
        target.Month9 = month9;
        target.Month10 = month10;
        target.Month11 = month11;
        target.Month12 = month12;
        target.CreatedAt = DateTime.Now;

        await _context.SaveChangesAsync();
        TempData["Success"] = $"{year} yılı {targetType} hedefleri başarıyla kaydedildi.";
        return RedirectToAction(nameof(CustomerDetails), new { id = customerId });
    }

    [Route("Api/GetCities/{countryId}")]
    public async Task<IActionResult> GetCities(int countryId)
    {
        var cities = await _context.Cities
            .Where(c => c.CountryId == countryId)
            .OrderBy(c => c.CityName)
            .Select(c => new { c.CityId, c.CityName })
            .ToListAsync();
        return Json(cities);
    }

    [Route("Api/GetDistricts/{cityId}")]
    public async Task<IActionResult> GetDistricts(int cityId)
    {
        var districts = await _context.Districts
            .Where(d => d.CityId == cityId)
            .OrderBy(d => d.DistrictName)
            .Select(d => new { d.DistrictId, d.DistrictName })
            .ToListAsync();
        return Json(districts);
    }

    // --- Employee Management ---

    [Route("Personel")]
    public async Task<IActionResult> Employees()
    {
        var employees = await _context.Employees
            .Include(e => e.User)
            .Include(e => e.Customer)
            .Include(e => e.Address)
            .OrderBy(e => e.Department)
            .ToListAsync();

        return View(employees);
    }

    [HttpGet]
    [Route("PersonelEkle")]
    public async Task<IActionResult> CreateEmployee()
    {
        var model = new EmployeeViewModel
        {
            Users = await _context.Users.ToListAsync(),
            Customers = await _context.Customers.ToListAsync()
        };
        return View("EmployeeForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("PersonelEkle")]
    public async Task<IActionResult> CreateEmployee(EmployeeViewModel model)
    {
        if (ModelState.IsValid)
        {
            var employee = new Employee
            {
                UserId = model.UserId,
                CustomerId = model.CustomerId,
                Title = model.Title,
                Department = model.Department,
                Salary = model.Salary,
                Notes = model.Notes
            };

            _context.Employees.Add(employee);
            await _context.SaveChangesAsync();
            return RedirectToAction("Employees");
        }

        model.Users = await _context.Users.ToListAsync();
        model.Customers = await _context.Customers.ToListAsync();
        return View("EmployeeForm", model);
    }

    [HttpGet]
    [Route("PersonelDuzenle/{id}")]
    public async Task<IActionResult> EditEmployee(int id)
    {
        var employee = await _context.Employees.FindAsync(id);
        if (employee == null) return NotFound();

        var model = new EmployeeViewModel
        {
            EmployeeId = employee.EmployeeId,
            UserId = employee.UserId ?? 0,
            CustomerId = employee.CustomerId,
            Title = employee.Title,
            Department = employee.Department,
            Salary = employee.Salary,
            Notes = employee.Notes,
            Users = await _context.Users.ToListAsync(),
            Customers = await _context.Customers.ToListAsync()
        };

        return View("EmployeeForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("PersonelDuzenle/{id}")]
    public async Task<IActionResult> EditEmployee(EmployeeViewModel model)
    {
        if (ModelState.IsValid)
        {
            var employee = await _context.Employees.FindAsync(model.EmployeeId);
            if (employee == null) return NotFound();

            employee.UserId = model.UserId;
            employee.CustomerId = model.CustomerId;
            employee.Title = model.Title;
            employee.Department = model.Department;
            employee.Salary = model.Salary;
            employee.Notes = model.Notes;

            _context.Employees.Update(employee);
            await _context.SaveChangesAsync();
            return RedirectToAction("Employees");
        }

        model.Users = await _context.Users.ToListAsync();
        model.Customers = await _context.Customers.ToListAsync();
        return View("EmployeeForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("PersonelSil/{id}")]
    public async Task<IActionResult> DeleteEmployee(int id)
    {
        var employee = await _context.Employees.FindAsync(id);
        if (employee != null)
        {
            _context.Employees.Remove(employee);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction("Employees");
    }

    // --- Customer Group Management ---

    [Route("MusteriGruplari")]
    public async Task<IActionResult> CustomerGroups()
    {
        var groups = await _context.CustomerGroups
            .Include(g => g.Customers)
            .ToListAsync();
        return View(groups);
    }

    [HttpGet]
    [Route("GrupEkle")]
    public IActionResult CreateCustomerGroup()
    {
        return View("CustomerGroupForm", new CustomerGroupViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("GrupEkle")]
    public async Task<IActionResult> CreateCustomerGroup(CustomerGroupViewModel model)
    {
        if (ModelState.IsValid)
        {
            var group = new CustomerGroup
            {
                GroupName = model.GroupName,
                DiscountRate = model.DiscountRate,
                Description = model.Description
            };

            _context.CustomerGroups.Add(group);
            await _context.SaveChangesAsync();
            return RedirectToAction("CustomerGroups");
        }
        return View("CustomerGroupForm", model);
    }

    [HttpGet]
    [Route("GrupDuzenle/{id}")]
    public async Task<IActionResult> EditCustomerGroup(int id)
    {
        var group = await _context.CustomerGroups.FindAsync(id);
        if (group == null) return NotFound();

        var model = new CustomerGroupViewModel
        {
            GroupId = group.GroupId,
            GroupName = group.GroupName,
            DiscountRate = group.DiscountRate,
            Description = group.Description
        };

        return View("CustomerGroupForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("GrupDuzenle/{id}")]
    public async Task<IActionResult> EditCustomerGroup(CustomerGroupViewModel model)
    {
        if (ModelState.IsValid)
        {
            var group = await _context.CustomerGroups.FindAsync(model.GroupId);
            if (group == null) return NotFound();

            group.GroupName = model.GroupName;
            group.DiscountRate = model.DiscountRate;
            group.Description = model.Description;

            _context.Update(group);
            await _context.SaveChangesAsync();
            return RedirectToAction("CustomerGroups");
        }
        return View("CustomerGroupForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("GrupSil/{id}")]
    public async Task<IActionResult> DeleteCustomerGroup(int id)
    {
        var group = await _context.CustomerGroups
            .Include(g => g.Customers)
            .FirstOrDefaultAsync(g => g.GroupId == id);

        if (group != null)
        {
            if (group.Customers.Any())
            {
                // Simple strategy: prevent deletion if customers exist
                TempData["Error"] = "Bu gruba bağlı müşteriler olduğu için silemezsiniz.";
                return RedirectToAction("CustomerGroups");
            }

            _context.CustomerGroups.Remove(group);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction("CustomerGroups");
    }

    // --- Financial Account Management ---

    [Route("MusteriHesaplari")]
    public async Task<IActionResult> CustomerAccounts()
    {
        var accounts = await _context.CustomerAccounts
            .Include(a => a.Customer)
            .OrderBy(a => a.Customer.CompanyName)
            .ToListAsync();
        return View(accounts);
    }

    [HttpGet]
    [Route("HesapDuzenle/{id}")]
    public async Task<IActionResult> EditAccount(int id)
    {
        var account = await _context.CustomerAccounts
            .Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.AccountId == id);
        
        if (account == null) return NotFound();
        return View(account);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("HesapDuzenle/{id}")]
    public async Task<IActionResult> EditAccount(CustomerAccount model)
    {
        var account = await _context.CustomerAccounts.FindAsync(model.AccountId);
        if (account == null) return NotFound();

        account.CurrentBalance = model.CurrentBalance;
        account.CreditLimit = model.CreditLimit;
        account.Currency = model.Currency;
        account.LastUpdated = DateTime.Now;

        await _context.SaveChangesAsync();
        return RedirectToAction("CustomerAccounts");
    }

    [HttpGet]
    [Route("HesapEkle/{customerId}")]
    public async Task<IActionResult> CreateAccount(int customerId)
    {
        var customer = await _context.Customers.FindAsync(customerId);
        if (customer == null) return NotFound();

        var model = new CustomerAccount { CustomerId = customerId, Currency = "USD" };
        ViewBag.CustomerName = customer.CompanyName;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("HesapEkle/{customerId}")]
    public async Task<IActionResult> CreateAccount(CustomerAccount model)
    {
        // Aynı para biriminde hesap var mı kontrolü
        var exists = await _context.CustomerAccounts.AnyAsync(a => a.CustomerId == model.CustomerId && a.Currency == model.Currency);
        if (exists)
        {
            ModelState.AddModelError("Currency", "Bu para biriminde zaten bir hesap mevcut.");
            var customer = await _context.Customers.FindAsync(model.CustomerId);
            ViewBag.CustomerName = customer?.CompanyName;
            return View(model);
        }

        model.CurrentBalance = 0;
        model.LastUpdated = DateTime.Now;
        _context.CustomerAccounts.Add(model);
        await _context.SaveChangesAsync();
        
        return RedirectToAction("CustomerAccounts");
    }

    // --- Pricing Rule Management ---

    [Route("FiyatKurallari")]
    public async Task<IActionResult> PricingRules()
    {
        var rules = await _context.CustomerGroupPricings
            .Include(p => p.Group)
            .Include(p => p.Product)
            .OrderByDescending(p => p.ValidFrom)
            .ToListAsync();
        return View(rules);
    }

    [HttpGet]
    [Route("FiyatKuralieEkle")]
    public async Task<IActionResult> CreatePricingRule()
    {
        var model = new CustomerGroupPricingViewModel
        {
            Groups = await _context.CustomerGroups.ToListAsync(),
            Products = await _context.Products.Take(100).ToListAsync() // Limit to 100 for search demo
        };
        return View("PricingRuleForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("FiyatKuralieEkle")]
    public async Task<IActionResult> CreatePricingRule(CustomerGroupPricingViewModel model)
    {
        if (ModelState.IsValid)
        {
            // Çakışma Kontrolü: Aynı ürün, aynı grup ve aktiflik durumu
            var existingRule = await _context.CustomerGroupPricings
                .AnyAsync(p => p.ProductKey == model.ProductKey && 
                               p.GroupId == model.GroupId && 
                               p.IsActive == true &&
                               ((p.ValidFrom <= model.ValidTo && p.ValidTo >= model.ValidFrom) || (p.ValidTo == null)));

            if (existingRule)
            {
                ModelState.AddModelError("", "Bu ürün ve grup için zaten tanımlanmış aktif bir fiyat kuralı mevcut. Önce eskisini pasife almalı veya tarihleri düzenlemelisiniz.");
            }
            else
            {
                var rule = new CustomerGroupPricing
                {
                    ProductKey = model.ProductKey,
                    GroupId = model.GroupId,
                    Price = model.Price,
                    Currency = model.Currency,
                    MinQuantity = model.MinQuantity,
                    ValidFrom = model.ValidFrom,
                    ValidTo = model.ValidTo,
                    IsActive = model.IsActive
                };

                _context.CustomerGroupPricings.Add(rule);
                await _context.SaveChangesAsync();
                return RedirectToAction("PricingRules");
            }
        }

        model.Groups = await _context.CustomerGroups.ToListAsync();
        model.Products = await _context.Products.OrderBy(p => p.ProductName).Take(100).ToListAsync();
        return View("PricingRuleForm", model);
    }

    [HttpGet]
    [Route("FiyatKurallariDuzenle/{id}")]
    public async Task<IActionResult> EditPricingRule(int id)
    {
        var rule = await _context.CustomerGroupPricings.FindAsync(id);
        if (rule == null) return NotFound();

        var model = new CustomerGroupPricingViewModel
        {
            GroupPricingId = rule.GroupPricingId,
            ProductKey = rule.ProductKey,
            GroupId = rule.GroupId ?? 0,
            Price = rule.Price ?? 0,
            Currency = rule.Currency,
            MinQuantity = rule.MinQuantity,
            ValidFrom = rule.ValidFrom,
            ValidTo = rule.ValidTo,
            IsActive = rule.IsActive ?? true,
            Groups = await _context.CustomerGroups.ToListAsync(),
            Products = await _context.Products.Take(100).ToListAsync()
        };

        return View("PricingRuleForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("FiyatKurallariDuzenle/{id}")]
    public async Task<IActionResult> EditPricingRule(CustomerGroupPricingViewModel model)
    {
        if (ModelState.IsValid)
        {
            var rule = await _context.CustomerGroupPricings.FindAsync(model.GroupPricingId);
            if (rule == null) return NotFound();

            rule.ProductKey = model.ProductKey;
            rule.GroupId = model.GroupId;
            rule.Price = model.Price;
            rule.Currency = model.Currency;
            rule.MinQuantity = model.MinQuantity;
            rule.ValidFrom = model.ValidFrom;
            rule.ValidTo = model.ValidTo;
            rule.IsActive = model.IsActive;

            await _context.SaveChangesAsync();
            return RedirectToAction("PricingRules");
        }

        model.Groups = await _context.CustomerGroups.ToListAsync();
        model.Products = await _context.Products.Take(100).ToListAsync();
        return View("PricingRuleForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("FiyatKurallariSil/{id}")]
    public async Task<IActionResult> DeletePricingRule(int id)
    {
        var rule = await _context.CustomerGroupPricings.FindAsync(id);
        if (rule != null)
        {
            _context.CustomerGroupPricings.Remove(rule);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction("PricingRules");
    }

    // --- Financial Transactions (Cari Hareketler) ---

    [Route("CariHareketler")]
    public async Task<IActionResult> AccountTransactions(int? accountId)
    {
        var query = _context.AccountTransactions
            .Include(t => t.Account)
            .ThenInclude(a => a.Customer)
            .Include(t => t.Invoice)
            .Include(t => t.Payment)
            .AsQueryable();

        if (accountId.HasValue)
        {
            query = query.Where(t => t.AccountId == accountId);
            ViewBag.SelectedAccount = await _context.CustomerAccounts.Include(a => a.Customer).FirstOrDefaultAsync(a => a.AccountId == accountId);
        }

        var transactions = await query.OrderByDescending(t => t.TransactionDate).ToListAsync();
        return View(transactions);
    }

    [HttpGet]
    [Route("YeniCariHareket")]
    public async Task<IActionResult> CreateTransaction(int? accountId)
    {
        var model = new ManualTransactionViewModel
        {
            AccountId = accountId ?? 0,
            AvailableAccounts = await _context.CustomerAccounts.Include(a => a.Customer).ToListAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("YeniCariHareket")]
    public async Task<IActionResult> CreateTransaction(ManualTransactionViewModel model)
    {
        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Kaydı oluştur
                var accountTransaction = new AccountTransaction
                {
                    AccountId = model.AccountId,
                    TransactionType = model.TransactionType,
                    Amount = model.Amount,
                    Currency = model.Currency,
                    Description = model.Description,
                    TransactionDate = DateTime.Now,
                    InvoiceId = model.InvoiceId,
                    PaymentId = model.PaymentId
                };

                _context.AccountTransactions.Add(accountTransaction);

                // 2. Müşteri Bakiyesini Güncelle
                var account = await _context.CustomerAccounts.FindAsync(model.AccountId);
                if (account != null)
                {
                    // Debit (Borç): Müşterinin bize olan borcu artar (Bakiye azalır/eksiye gider veya borç hanesi artar)
                    // Credit (Alacak): Müşteri ödeme yaptı, borcu azalır (Bakiye artar)
                    // Not: Bu mantık şirketin muhasebe diline göre değişebilir. 
                    // Genel B2B mantığı: Alacak (Credit) bakiye ekler, Borç (Debit) bakiye düşer.
                    if (model.TransactionType == "Credit")
                        account.CurrentBalance += model.Amount;
                    else
                        account.CurrentBalance -= model.Amount;

                    account.LastUpdated = DateTime.Now;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Cari hareket başarıyla kaydedildi.";
                return RedirectToAction("AccountTransactions", new { accountId = model.AccountId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "İşlem sırasında hata oluştu: " + ex.Message);
            }
        }

        model.AvailableAccounts = await _context.CustomerAccounts.Include(a => a.Customer).ToListAsync();
        return View(model);
    }

    // --- Manufacturer Management (Üreticiler) ---

    [Route("Ureticiler")]
    public async Task<IActionResult> Manufacturers(string? source, string? search)
    {
        var query = _context.Manufacturers.AsQueryable();

        // 1. Source filter (global / tecdoc / local / all)
        if (!string.IsNullOrEmpty(source))
        {
            if (source.Equals("global", StringComparison.OrdinalIgnoreCase) || source.Equals("tecdoc", StringComparison.OrdinalIgnoreCase))
                query = query.Where(m => m.IsInTdc);
            else if (source.Equals("local", StringComparison.OrdinalIgnoreCase))
                query = query.Where(m => !m.IsInTdc);
        }

        // 2. Search
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            query = query.Where(m => m.CompanyName.Contains(search) || 
                                     (m.ShortName != null && m.ShortName.Contains(search)));
        }

        // KPI Counts
        ViewBag.TotalCount = await _context.Manufacturers.CountAsync();
        ViewBag.TecDocCount = await _context.Manufacturers.CountAsync(m => m.IsInTdc);
        ViewBag.GlobalCount = ViewBag.TecDocCount;
        ViewBag.LocalCount = await _context.Manufacturers.CountAsync(m => !m.IsInTdc);
        ViewBag.CurrentSource = source ?? "";
        ViewBag.CurrentSearch = search ?? "";

        var manufacturers = await query
            .OrderBy(m => m.CompanyName)
            .ToListAsync();

        return View(manufacturers);
    }

    [HttpGet]
    [Route("UreticiEkle")]
    public async Task<IActionResult> CreateManufacturer()
    {
        var model = new ManufacturerViewModel
        {
            IsInTdc = false, // Lokal üretici olarak başlar
            IsActive = true,
            AllCategories = await _context.Categories.OrderBy(c => c.CategoryNameTr).ToListAsync()
        };
        return View("ManufacturerForm", model);
    }

    [HttpGet]
    [Route("UreticiDuzenle/{id}")]
    public async Task<IActionResult> EditManufacturer(int id)
    {
        var manufacturer = await _context.Manufacturers
            .Include(m => m.ManufacturerContacts)
            .Include(m => m.ManufacturerCategories)
                .ThenInclude(c => c.Category)
            .FirstOrDefaultAsync(m => m.ManufacturerId == id);

        if (manufacturer == null) return NotFound();

        // GÜVENLİK ENGELİ: Global üreticileri düzenlenemez!
        if (manufacturer.IsInTdc)
        {
            TempData["Error"] = "Güvenlik Engeli: Global sistemine kayıtlı üreticiler düzenlenemez! Yalnızca lokal üreticiler üzerinde değişiklik yapılabilir.";
            return RedirectToAction("Manufacturers");
        }

        var model = new ManufacturerViewModel
        {
            ManufacturerId = manufacturer.ManufacturerId,
            CompanyName = manufacturer.CompanyName,
            ShortName = manufacturer.ShortName,
            TaxNumber = manufacturer.TaxNumber,
            TaxOffice = manufacturer.TaxOffice,
            Website = manufacturer.Website,
            Email = manufacturer.Email,
            Telephone = manufacturer.Telephone,
            Fax = manufacturer.Fax,
            Country = manufacturer.Country,
            City = manufacturer.City,
            Address = manufacturer.Address,
            IsActive = manufacturer.IsActive ?? true,
            IsApproved = manufacturer.IsApproved ?? false,
            IsInTdc = manufacturer.IsInTdc,
            Contacts = manufacturer.ManufacturerContacts.Select(c => new ManufacturerContactViewModel
            {
                ContactId = c.ContactId,
                FullName = c.FullName,
                Position = c.Position,
                Email = c.Email,
                Phone = c.Phone,
                IsPrimary = c.IsPrimary ?? false
            }).ToList(),
            SpecializedCategories = manufacturer.ManufacturerCategories.Select(c => new ManufacturerCategoryViewModel
            {
                ManufacturerCategoryId = c.ManufacturerCategoryId,
                CategoryId = c.CategoryId,
                CategoryName = c.Category.CategoryNameTr,
                IsSpecialized = c.IsSpecialized ?? false
            }).ToList(),
            AllCategories = await _context.Categories.OrderBy(c => c.CategoryNameTr).ToListAsync()
        };

        return View("ManufacturerForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("UreticiKaydet")]
    public async Task<IActionResult> SaveManufacturer(ManufacturerViewModel model)
    {
        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                Manufacturer manufacturer;
                if (model.ManufacturerId > 0)
                {
                    manufacturer = await _context.Manufacturers
                        .Include(m => m.ManufacturerContacts)
                        .Include(m => m.ManufacturerCategories)
                        .FirstOrDefaultAsync(m => m.ManufacturerId == model.ManufacturerId);
                    
                    if (manufacturer == null) return NotFound();

                    // GÜVENLİK ENGELİ: Global üreticileri güncellenemez!
                    if (manufacturer.IsInTdc)
                    {
                        await transaction.RollbackAsync();
                        TempData["Error"] = "Güvenlik Engeli: Global sistemine kayıtlı üreticiler değiştirilemez!";
                        return RedirectToAction("Manufacturers");
                    }
                }
                else
                {
                    manufacturer = new Manufacturer 
                    { 
                        CreatedAt = DateTime.Now,
                        IsInTdc = model.IsInTdc // Lokal üretici girişi (false)
                    };
                    _context.Manufacturers.Add(manufacturer);
                }

                manufacturer.CompanyName = model.CompanyName;
                manufacturer.ShortName = model.ShortName;
                manufacturer.TaxNumber = model.TaxNumber;
                manufacturer.TaxOffice = model.TaxOffice;
                manufacturer.Website = model.Website;
                manufacturer.Email = model.Email;
                manufacturer.Telephone = model.Telephone;
                manufacturer.Fax = model.Fax;
                manufacturer.Country = model.Country;
                manufacturer.City = model.City;
                manufacturer.Address = model.Address;
                manufacturer.IsActive = model.IsActive;
                manufacturer.IsApproved = model.IsApproved;
                manufacturer.UpdatedAt = DateTime.Now;

                if (model.IsApproved && manufacturer.ApprovalDate == null)
                {
                    manufacturer.ApprovalDate = DateTime.Now;
                }

                // 1. Manage Contacts
                _context.ManufacturerContacts.RemoveRange(manufacturer.ManufacturerContacts);
                if (model.Contacts != null)
                {
                    foreach (var c in model.Contacts.Where(x => !x.IsDeleted && !string.IsNullOrEmpty(x.FullName)))
                    {
                        _context.ManufacturerContacts.Add(new ManufacturerContact
                        {
                            ManufacturerId = manufacturer.ManufacturerId,
                            FullName = c.FullName,
                            Position = c.Position,
                            Email = c.Email,
                            Phone = c.Phone,
                            IsPrimary = c.IsPrimary
                        });
                    }
                }

                // 2. Manage Specialized Categories
                _context.ManufacturerCategories.RemoveRange(manufacturer.ManufacturerCategories);
                if (model.SpecializedCategories != null)
                {
                    foreach (var cat in model.SpecializedCategories.Where(x => !x.IsDeleted))
                    {
                        _context.ManufacturerCategories.Add(new ManufacturerCategory
                        {
                            ManufacturerId = manufacturer.ManufacturerId,
                            CategoryId = cat.CategoryId,
                            IsSpecialized = cat.IsSpecialized
                        });
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Üretici bilgileri başarıyla kaydedildi.";
                return RedirectToAction("Manufacturers");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Kayıt hatası: " + ex.Message);
            }
        }

        model.AllCategories = await _context.Categories.OrderBy(c => c.CategoryNameTr).ToListAsync();
        return View("ManufacturerForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("UreticiSil/{id}")]
    public async Task<IActionResult> DeleteManufacturer(int id)
    {
        var manufacturer = await _context.Manufacturers.FirstOrDefaultAsync(m => m.ManufacturerId == id);
        if (manufacturer == null) return NotFound();

        // GÜVENLİK ENGELİ: Global üreticileri kesinlikle silinemez!
        if (manufacturer.IsInTdc)
        {
            TempData["Error"] = "Güvenlik Engeli: Global sistemine kayıtlı üreticiler kesinlikle silinemez!";
            return RedirectToAction("Manufacturers");
        }

        // Lokal üreticiye bağlı aktif ürün kontrolü
        var hasProducts = await _context.Products.AnyAsync(p => p.ManufacturerId == id && !p.IsDeleted);
        if (hasProducts)
        {
            TempData["Error"] = $"'{manufacturer.CompanyName}' adlı lokal üreticiye bağlı aktif ürünler bulunmaktadır. Üreticiyi silmeden önce ürünlerini silmeli veya başka bir üreticiye aktarmalısınız.";
            return RedirectToAction("Manufacturers");
        }

        // İlgili kontakt ve kategori bağlantılarını temizle
        var contacts = await _context.ManufacturerContacts.Where(c => c.ManufacturerId == id).ToListAsync();
        if (contacts.Any()) _context.ManufacturerContacts.RemoveRange(contacts);

        var categories = await _context.ManufacturerCategories.Where(c => c.ManufacturerId == id).ToListAsync();
        if (categories.Any()) _context.ManufacturerCategories.RemoveRange(categories);

        _context.Manufacturers.Remove(manufacturer);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{manufacturer.CompanyName}' adlı lokal üretici başarıyla silindi.";
        return RedirectToAction("Manufacturers");
    }

    // --- Manufacturer Documents ---

    [Route("UreticiDokumanlar/{manufacturerId}")]
    public async Task<IActionResult> ManufacturerDocuments(int manufacturerId)
    {
        var manufacturer = await _context.Manufacturers
            .Include(m => m.ManufacturerDocuments)
            .FirstOrDefaultAsync(m => m.ManufacturerId == manufacturerId);
        
        if (manufacturer == null) return NotFound();
        
        ViewBag.ManufacturerName = manufacturer.CompanyName;
        ViewBag.ManufacturerId = manufacturerId;
        return View(manufacturer.ManufacturerDocuments.ToList());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("UreticiDokumanEkle")]
    public async Task<IActionResult> AddManufacturerDocument(int manufacturerId, string docName, string docType, IFormFile file)
    {
        if (file != null && file.Length > 0)
        {
            var fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads/docs", fileName);

            Directory.CreateDirectory(Path.GetDirectoryName(filePath));

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var doc = new ManufacturerDocument
            {
                ManufacturerId = manufacturerId,
                DocumentName = docName,
                DocumentType = docType,
                DocumentPath = "/uploads/docs/" + fileName,
                UploadDate = DateTime.Now,
                IsApproved = true
            };

            _context.ManufacturerDocuments.Add(doc);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction("ManufacturerDocuments", new { manufacturerId = manufacturerId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("UreticiDokumanSil/{id}")]
    public async Task<IActionResult> DeleteManufacturerDocument(int id)
    {
        var doc = await _context.ManufacturerDocuments.FindAsync(id);
        if (doc != null)
        {
            var manufacturerId = doc.ManufacturerId;
            // Physical delete file if you want
            _context.ManufacturerDocuments.Remove(doc);
            await _context.SaveChangesAsync();
            return RedirectToAction("ManufacturerDocuments", new { manufacturerId = manufacturerId });
        }
        return RedirectToAction("Manufacturers");
    }

    // --- Manufacturer Stats & Ratings ---

    [Route("UreticiAnaliz/{id}")]
    public async Task<IActionResult> ManufacturerStats(int id)
    {
        var manufacturer = await _context.Manufacturers
            .Include(m => m.ManufacturerStats)
            .Include(m => m.ManufacturerRatings)
                .ThenInclude(r => r.User)
            .FirstOrDefaultAsync(m => m.ManufacturerId == id);

        if (manufacturer == null) return NotFound();

        return View(manufacturer);
    }

    // --- Product Criteria Types Management ---

    [Route("KriterTurleri")]
    public async Task<IActionResult> CriteriaTypes()
    {
        var types = await _context.ProductCriteriaTypes.OrderBy(t => t.CriteriaName).ToListAsync();
        return View(types);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("KriterTuruEkle")]
    public async Task<IActionResult> CreateCriteriaType(string name)
    {
        if (!string.IsNullOrEmpty(name))
        {
            _context.ProductCriteriaTypes.Add(new ProductCriteriaType { CriteriaName = name });
            await _context.SaveChangesAsync();
        }
        return RedirectToAction("CriteriaTypes");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("KriterTuruSil/{id}")]
    public async Task<IActionResult> DeleteCriteriaType(int id)
    {
        var type = await _context.ProductCriteriaTypes.FindAsync(id);
        if (type != null)
        {
            _context.ProductCriteriaTypes.Remove(type);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction("CriteriaTypes");
    }

    // --- Order Management (Siparişler) ---

    [Route("Siparisler")]
    public async Task<IActionResult> Orders(string? status, string? search, string? channel, string? paymentMethod, DateTime? startDate, DateTime? endDate)
    {
        var query = _context.Orders
            .Include(o => o.User).ThenInclude(u => u!.Customer)
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .Include(o => o.Payments)
            .Include(o => o.Shipments)
            .AsQueryable();

        // 1. Status Filter
        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(o => o.Status == status);
        }

        // 2. Sales Channel Filter (Web / Tezgah)
        if (!string.IsNullOrEmpty(channel))
        {
            query = query.Where(o => o.SalesChannel == channel);
        }

        // 3. Payment Method Filter (cari / kredi_karti / havale)
        if (!string.IsNullOrEmpty(paymentMethod))
        {
            query = query.Where(o => o.Payments.Any(p => p.PaymentMethod == paymentMethod));
        }

        // 4. Date Range Filter
        if (startDate.HasValue)
        {
            query = query.Where(o => o.OrderDate >= startDate.Value.Date);
        }
        if (endDate.HasValue)
        {
            var endOfDay = endDate.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(o => o.OrderDate <= endOfDay);
        }

        // 5. Search (Order #, Customer Name, Company Name, Notes)
        if (!string.IsNullOrEmpty(search))
        {
            search = search.Trim();
            if (int.TryParse(search.Replace("#", ""), out int searchOrderId))
            {
                query = query.Where(o => o.OrderId == searchOrderId);
            }
            else
            {
                query = query.Where(o => (o.User != null && (o.User.FirstName.Contains(search) || o.User.LastName.Contains(search))) ||
                                         (o.User != null && o.User.Customer != null && o.User.Customer.CompanyName.Contains(search)) ||
                                         (o.Notes != null && o.Notes.Contains(search)) ||
                                         o.OrderItems.Any(i => i.ProductKey.Contains(search) || (i.Product != null && i.Product.ProductName.Contains(search))));
            }
        }

        // KPI Metrics for Admin Dashboard
        var today = DateTime.Today;
        var allOrders = await _context.Orders.ToListAsync();
        ViewBag.TotalOrdersCount = allOrders.Count;
        ViewBag.PendingOrdersCount = allOrders.Count(o => o.Status == "Pending");
        ViewBag.ConfirmedOrdersCount = allOrders.Count(o => o.Status == "Confirmed");
        ViewBag.ShippedOrdersCount = allOrders.Count(o => o.Status == "Shipped");
        ViewBag.DeliveredOrdersCount = allOrders.Count(o => o.Status == "Delivered");
        ViewBag.CancelledOrdersCount = allOrders.Count(o => o.Status == "Cancelled");
        ViewBag.TodayOrdersCount = allOrders.Count(o => o.OrderDate >= today);
        ViewBag.TodaySalesTotal = allOrders.Where(o => o.OrderDate >= today && o.Status != "Cancelled").Sum(o => o.TotalAmount);
        ViewBag.TotalRevenue = allOrders.Where(o => o.Status != "Cancelled").Sum(o => o.TotalAmount);

        // Pass filter values to view
        ViewBag.CurrentStatus = status ?? "";
        ViewBag.CurrentSearch = search ?? "";
        ViewBag.CurrentChannel = channel ?? "";
        ViewBag.CurrentPaymentMethod = paymentMethod ?? "";
        ViewBag.CurrentStartDate = startDate?.ToString("yyyy-MM-dd") ?? "";
        ViewBag.CurrentEndDate = endDate?.ToString("yyyy-MM-dd") ?? "";

        var orders = await query.OrderByDescending(o => o.OrderDate).ToListAsync();
        return View(orders);
    }

    [HttpGet]
    [Route("SiparisDetay/{id}")]
    public async Task<IActionResult> OrderDetail(int id)
    {
        var order = await _context.Orders
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .Include(o => o.User).ThenInclude(u => u!.Customer)
            .Include(o => o.BillingAddress)
            .Include(o => o.ShippingAddress)
            .Include(o => o.Payments)
            .Include(o => o.Shipments)
            .FirstOrDefaultAsync(o => o.OrderId == id);

        if (order == null) return NotFound();

        // Customer Account info (if B2B)
        if (order.User?.CustomerId.HasValue == true)
        {
            ViewBag.CustomerAccount = await _context.CustomerAccounts
                .FirstOrDefaultAsync(a => a.CustomerId == order.User.CustomerId.Value);
        }

        return View(order);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("SiparisDurumGuncelle")]
    public async Task<IActionResult> UpdateOrderStatus(int orderId, string status, string? trackingNumber, string? shippingCompany, string? adminNotes, string? paymentStatus)
    {
        var order = await _context.Orders
            .Include(o => o.OrderItems)
            .Include(o => o.Payments)
            .Include(o => o.Shipments)
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.OrderId == orderId);

        if (order == null) return NotFound();

        string oldStatus = order.Status ?? "";

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // A) TRANSITION TO 'Cancelled': RESTORE STOCK & REFUND B2B CARI BALANCE
            if (status == "Cancelled" && oldStatus != "Cancelled")
            {
                foreach (var item in order.OrderItems)
                {
                    if (!string.IsNullOrEmpty(item.ProductKey))
                    {
                        var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == item.ProductKey);
                        if (product != null)
                        {
                            int prevStock = product.QuantityInStock ?? 0;
                            int returnQty = item.Quantity ?? 0;
                            product.QuantityInStock = prevStock + returnQty;

                            _context.StockMovements.Add(new StockMovement
                            {
                                ProductKey = product.ProductKey,
                                MovementType = "giriş",
                                Quantity = returnQty,
                                UnitCost = item.UnitPrice,
                                PreviousStock = prevStock,
                                NewStock = product.QuantityInStock,
                                MovementDate = DateTime.Now,
                                RelatedOrderId = order.OrderId,
                                CustomerId = order.User?.CustomerId,
                                Notes = $"Yönetici Sipariş İptali İadesi #{order.OrderId}"
                            });
                        }
                    }
                }

                // Reverse Cari debt if applicable
                var cariPayment = order.Payments.FirstOrDefault(p => p.PaymentMethod == "cari");
                if (cariPayment != null && order.User?.CustomerId.HasValue == true)
                {
                    var account = await _context.CustomerAccounts.FirstOrDefaultAsync(a => a.CustomerId == order.User.CustomerId.Value);
                    if (account != null)
                    {
                        account.CurrentBalance += order.TotalAmount; // Credit refund
                        _context.AccountTransactions.Add(new AccountTransaction
                        {
                            AccountId = account.AccountId,
                            TransactionType = "alacak",
                            Amount = order.TotalAmount,
                            Description = $"Yönetici Sipariş İptali İadesi - Sipariş #{order.OrderId}",
                            TransactionDate = DateTime.Now,
                            PaymentId = cariPayment.PaymentId
                        });
                    }
                }

                // Mark payment as cancelled
                foreach (var p in order.Payments)
                {
                    p.Status = "iptal";
                }
            }
            // B) TRANSITION FROM 'Cancelled' BACK TO ACTIVE: RE-DEDUCT STOCK
            else if (oldStatus == "Cancelled" && status != "Cancelled")
            {
                foreach (var item in order.OrderItems)
                {
                    if (!string.IsNullOrEmpty(item.ProductKey))
                    {
                        var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == item.ProductKey);
                        if (product != null)
                        {
                            int prevStock = product.QuantityInStock ?? 0;
                            int deductQty = item.Quantity ?? 0;
                            product.QuantityInStock = Math.Max(0, prevStock - deductQty);

                            _context.StockMovements.Add(new StockMovement
                            {
                                ProductKey = product.ProductKey,
                                MovementType = "çıkış",
                                Quantity = deductQty,
                                UnitCost = item.UnitPrice,
                                PreviousStock = prevStock,
                                NewStock = product.QuantityInStock,
                                MovementDate = DateTime.Now,
                                RelatedOrderId = order.OrderId,
                                CustomerId = order.User?.CustomerId,
                                Notes = $"Sipariş Yeniden Aktifleştirme #{order.OrderId}"
                            });
                        }
                    }
                }
            }

            // Update Status
            order.Status = status;

            // Handle Shipment record on 'Shipped'
            if (status == "Shipped")
            {
                var existingShipment = order.Shipments.FirstOrDefault();
                if (existingShipment != null)
                {
                    existingShipment.ShippingCompany = !string.IsNullOrEmpty(shippingCompany) ? shippingCompany : existingShipment.ShippingCompany;
                    existingShipment.TrackingNumber = !string.IsNullOrEmpty(trackingNumber) ? trackingNumber : existingShipment.TrackingNumber;
                    existingShipment.ShippingDate = DateTime.Now;
                    existingShipment.Status = "yolda";
                }
                else if (!string.IsNullOrEmpty(trackingNumber))
                {
                    var shipment = new Shipment
                    {
                        OrderId = orderId,
                        TrackingNumber = trackingNumber.Trim(),
                        ShippingCompany = shippingCompany ?? "Anlaşmalı Kargo",
                        ShippingDate = DateTime.Now,
                        Status = "yolda"
                    };
                    _context.Shipments.Add(shipment);
                }
            }

            // Handle Payment Status Update (e.g. confirming Havale / EFT)
            if (!string.IsNullOrEmpty(paymentStatus))
            {
                var payment = order.Payments.FirstOrDefault();
                if (payment != null)
                {
                    payment.Status = paymentStatus;
                    if (paymentStatus == "tamamlandı" && payment.PaymentDate == null)
                    {
                        payment.PaymentDate = DateTime.Now;
                    }
                }
            }

            // Update Admin / Internal Notes
            if (!string.IsNullOrWhiteSpace(adminNotes))
            {
                order.Notes = (order.Notes != null ? order.Notes + " | " : "") + $"Yönetici Notu: {adminNotes.Trim()} ({DateTime.Now:dd.MM.yyyy HH:mm})";
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Success"] = $"#{orderId} numaralı sipariş başarıyla '{status}' durumuna güncellendi.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Sipariş güncellenirken bir hata oluştu: " + ex.Message;
        }

        return RedirectToAction("OrderDetail", new { id = orderId });
    }

    [HttpGet]
    [Route("SiparisSevkFisi/{id}")]
    public async Task<IActionResult> PrintPackingSlip(int id)
    {
        var order = await _context.Orders
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .Include(o => o.User).ThenInclude(u => u!.Customer)
            .Include(o => o.BillingAddress)
            .Include(o => o.ShippingAddress)
            .Include(o => o.Payments)
            .Include(o => o.Shipments)
            .FirstOrDefaultAsync(o => o.OrderId == id);

        if (order == null) return NotFound();

        return View("PackingSlip", order);
    }

    // --- Fast Sales (Tezgah Satış / POS) ---

    [Route("HizliSatis")]
    public async Task<IActionResult> FastSales()
    {
        var model = new FastSalesViewModel
        {
            Customers = await _context.Customers.ToListAsync(),
            CashDesks = await _context.CashDesks.Where(d => d.IsActive).ToListAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("HizliSatisTamamla")]
    public async Task<IActionResult> CompleteFastSale(FastSalesViewModel model)
    {
        if (model.Items == null || !model.Items.Any())
        {
            ModelState.AddModelError("", "Satış yapabilmek için en az bir ürün eklemelisiniz.");
        }

        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Sipariş Oluştur (Status: Delivered, Channel: Tezgah)
                decimal subtotal = model.Items.Sum(i => i.UnitPrice * i.Quantity);
                decimal tax = model.Items.Sum(i => (i.UnitPrice * i.Quantity) * (i.TaxRate / 100));

                var order = new Order
                {
                    OrderDate = DateTime.Now,
                    SubtotalAmount = subtotal,
                    TaxAmount = tax,
                    TotalAmount = subtotal + tax,
                    Status = "Delivered", // Anında teslim
                    SalesChannel = "Tezgah",
                    Notes = model.Notes,
                    Currency = "TRY",
                    ExchangeRate = 1
                };
                
                // Müşteri User profilini bul
                if (model.CustomerId.HasValue)
                {
                    var user = await _context.Users.FirstOrDefaultAsync(u => u.CustomerId == model.CustomerId);
                    order.UserId = user?.UserId;
                }

                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // 2. Sipariş Kalemleri, Stok Düşüşü ve Finans
                foreach (var item in model.Items)
                {
                    // Kalem Ekle
                    _context.OrderItems.Add(new OrderItem
                    {
                        OrderId = order.OrderId,
                        ProductKey = item.ProductKey,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        TaxRate = item.TaxRate,
                        TaxAmount = (item.UnitPrice * item.Quantity) * (item.TaxRate / 100),
                        TotalPrice = (item.UnitPrice * item.Quantity) * (1 + item.TaxRate / 100)
                    });

                    // Stok Düş (StockMovement)
                    var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == item.ProductKey);
                    if (product == null)
                    {
                        var masterProduct = await _context.Products
                            .FromSqlRaw("SELECT * FROM dbo.\"Products\"")
                            .FirstOrDefaultAsync(p => p.ProductKey == item.ProductKey);
                        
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

                    if (product != null)
                    {
                        int prevStock = product.QuantityInStock ?? 0;
                        product.QuantityInStock -= item.Quantity;

                        _context.StockMovements.Add(new StockMovement
                        {
                            ProductKey = item.ProductKey,
                            MovementType = "Çıkış",
                            Quantity = item.Quantity,
                            UnitCost = item.UnitPrice,
                            PreviousStock = prevStock,
                            NewStock = product.QuantityInStock,
                            MovementDate = DateTime.Now,
                            RelatedOrderId = order.OrderId,
                            PaymentMethod = model.PaymentMethod,
                            CustomerId = model.CustomerId,
                            Notes = "Tezgah Satışı"
                        });
                    }
                }

                // 3. Cari ve Kasa Kaydı
                if (model.PaymentMethod == "Nakit" && model.CashDeskId.HasValue)
                {
                    // Kasaya Giriş
                    var desk = await _context.CashDesks.FindAsync(model.CashDeskId);
                    if (desk != null)
                    {
                        desk.CurrentBalance += order.TotalAmount;
                        _context.CashTransactions.Add(new CashTransaction
                        {
                            CashDeskId = desk.CashDeskId,
                            OrderId = order.OrderId,
                            TransactionType = "In",
                            Amount = order.TotalAmount,
                            Description = $"Satış Tahsilatı (Tezgah) - Sipariş #{order.OrderId}",
                            TransactionDate = DateTime.Now,
                            ReferenceType = "Sale"
                        });
                    }
                }
                else if (model.PaymentMethod == "Cari" && model.CustomerId.HasValue)
                {
                    // Cari Hesaba Borç İşle
                    var account = await _context.CustomerAccounts.FirstOrDefaultAsync(a => a.CustomerId == model.CustomerId);
                    if (account != null)
                    {
                        account.CurrentBalance -= order.TotalAmount; // Borçlandırma
                        _context.AccountTransactions.Add(new AccountTransaction
                        {
                            AccountId = account.AccountId,
                            TransactionType = "borc",
                            Amount = order.TotalAmount,
                            Description = $"Tezgah Satışı - Sipariş #{order.OrderId}",
                            TransactionDate = DateTime.Now
                        });
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Tezgah satışı başarıyla tamamlandı. Stoklar ve finans güncellendi.";
                return RedirectToAction("FastSales");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Satış sırasında hata oluştu: " + ex.Message);
            }
        }

        model.Customers = await _context.Customers.ToListAsync();
        model.CashDesks = await _context.CashDesks.Where(d => d.IsActive).ToListAsync();
        return View("FastSales", model);
    }

    // --- Advanced TecDoc-Style Product Management ---

    [Route("Urunler")]
    public async Task<IActionResult> Products(AdminProductSearchViewModel model)
    {
        var query = _context.Products
            .Include(p => p.Manufacturer)
            .Include(p => p.TaxRate)
            .Include(p => p.Inventories)
                .ThenInclude(i => i.Warehouse)
            .Include(p => p.Inventories)
                .ThenInclude(i => i.Shelf)
            .AsQueryable();

        // Kaynak Filtresi (Tümü / Global / Lokal)
        if (!string.IsNullOrWhiteSpace(model.Source))
        {
            var src = model.Source.Trim().ToLower();
            if (src == "global" || src == "tecdoc")
            {
                query = query.Where(p => p.IsInTdc);
            }
            else if (src == "local")
            {
                query = query.Where(p => !p.IsInTdc);
            }
        }

        // Aktiflik Durumu Filtresi (Tümü / Aktif / Pasif)
        if (!string.IsNullOrWhiteSpace(model.StatusFilter))
        {
            var st = model.StatusFilter.Trim().ToLower();
            if (st == "active")
            {
                query = query.Where(p => p.IsActive == true || p.IsActive == null);
            }
            else if (st == "passive")
            {
                query = query.Where(p => p.IsActive == false);
            }
        }

        // Filtering
        if (!string.IsNullOrWhiteSpace(model.SearchTerm))
        {
            var term = model.SearchTerm.Trim().ToLower();
            var cleanTerm = term.Replace(" ", "").Replace("-", "").Replace(".", "");

            // Arama terimi ile eşleşen ana ürün anahtarlarını bul
            var matchingMasterKeys = await _context.Products
                .Where(p => 
                    (p.ProductNumber != null && p.ProductNumber.ToLower().Contains(term)) || 
                    (p.CleanedProductNumber != null && p.CleanedProductNumber.ToLower().Contains(cleanTerm)) ||
                    (p.ProductKey != null && p.ProductKey.ToLower().Contains(term)))
                .Select(p => p.ProductKey)
                .Where(k => k != null && k != "")
                .Distinct()
                .Take(500)
                .ToListAsync();

            query = query.Where(p => 
                (p.ProductName != null && p.ProductName.ToLower().Contains(term)) || 
                (p.ProductNumber != null && p.ProductNumber.ToLower().Contains(term)) || 
                (p.CleanedProductNumber != null && p.CleanedProductNumber.ToLower().Contains(cleanTerm)) ||
                (p.ProductKey != null && p.ProductKey.ToLower().Contains(term)) ||
                (p.CloneProductKey != null && (
                    p.CloneProductKey.ToLower().Contains(term) ||
                    p.CloneProductKey.ToLower().Contains(cleanTerm) ||
                    matchingMasterKeys.Contains(p.CloneProductKey)
                )));
        }

        if (model.ManufacturerId.HasValue)
        {
            query = query.Where(p => p.ManufacturerId == model.ManufacturerId);
        }

        if (model.CategoryId.HasValue)
        {
            var categoryIdStr = model.CategoryId.Value.ToString();
            query = query.Where(p => p.CategoryIds != null && ("," + p.CategoryIds + ",").Contains("," + categoryIdStr + ","));
        }

        // Genel İstatistik Sayımları (Filtre hapları için)
        model.TotalCount = await _context.Products.CountAsync();
        model.TecDocCount = await _context.Products.CountAsync(p => p.IsInTdc);
        model.LocalCount = await _context.Products.CountAsync(p => !p.IsInTdc);

        ViewBag.TotalCount = model.TotalCount;
        ViewBag.TecDocCount = model.TecDocCount;
        ViewBag.GlobalCount = model.TecDocCount;
        ViewBag.LocalCount = model.LocalCount;
        ViewBag.CurrentSource = model.Source ?? "";

        // Count for pagination
        model.TotalItems = await query.CountAsync();

        // Sorting & Paging
        model.Results = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((model.Page - 1) * model.PageSize)
            .Take(model.PageSize)
            .ToListAsync();

        // Select lists
        model.Manufacturers = await _context.Manufacturers.OrderBy(m => m.CompanyName).ToListAsync();
        model.Categories = await _context.Categories.OrderBy(c => c.CategoryNameTr).ToListAsync();

        return View(model);
    }

    [HttpGet]
    [Route("KatalogArama")]
    public async Task<IActionResult> CatalogSearch(AdminProductSearchViewModel model)
    {
        var productsSource = _context.Products.FromSqlRaw(@"
            SELECT m.* 
            FROM dbo.""Products"" m
            LEFT JOIN ""Products"" t ON m.product_key = t.product_key
            WHERE t.product_key IS NULL
            UNION ALL
            SELECT * FROM ""Products""");

        var query = productsSource
            .Include(p => p.Manufacturer)
            .Include(p => p.TaxRate)
            .Include(p => p.Inventories)
                .ThenInclude(i => i.Warehouse)
            .Include(p => p.Inventories)
                .ThenInclude(i => i.Shelf)
            .AsQueryable();

        // Filtering
        if (!string.IsNullOrWhiteSpace(model.SearchTerm))
        {
            var term = model.SearchTerm.Trim().ToLower();
            var cleanTerm = term.Replace(" ", "").Replace("-", "").Replace(".", "");

            var matchingMasterKeys = await productsSource
                .Where(p => 
                    (p.ProductNumber != null && p.ProductNumber.ToLower().Contains(term)) || 
                    (p.CleanedProductNumber != null && p.CleanedProductNumber.ToLower().Contains(cleanTerm)) ||
                    (p.ProductKey != null && p.ProductKey.ToLower().Contains(term)))
                .Select(p => p.ProductKey)
                .Where(k => k != null && k != "")
                .Distinct()
                .Take(500)
                .ToListAsync();

            query = query.Where(p => 
                (p.ProductName != null && p.ProductName.ToLower().Contains(term)) || 
                (p.ProductNumber != null && p.ProductNumber.ToLower().Contains(term)) || 
                (p.CleanedProductNumber != null && p.CleanedProductNumber.ToLower().Contains(cleanTerm)) ||
                (p.ProductKey != null && p.ProductKey.ToLower().Contains(term)) ||
                (p.CloneProductKey != null && (
                    p.CloneProductKey.ToLower().Contains(term) ||
                    p.CloneProductKey.ToLower().Contains(cleanTerm) ||
                    matchingMasterKeys.Contains(p.CloneProductKey)
                )));
        }

        if (model.ManufacturerId.HasValue)
        {
            query = query.Where(p => p.ManufacturerId == model.ManufacturerId);
        }

        if (model.CategoryId.HasValue)
        {
            var categoryIdStr = model.CategoryId.Value.ToString();
            query = query.Where(p => p.CategoryIds != null && ("," + p.CategoryIds + ",").Contains("," + categoryIdStr + ","));
        }

        if (model.EngineId.HasValue)
        {
            var apiArticles = await _catalogService.GetArticlesForVehicleAsync(model.EngineId.Value);
            var articleNumbers = apiArticles
                .Select(a => (a.ArticleNumber ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper())
                .Where(no => !string.IsNullOrEmpty(no))
                .ToList();
            
            query = query.Where(p => p.CleanedProductNumber != null && articleNumbers.Contains(p.CleanedProductNumber));
        }

        // Count for pagination
        model.TotalItems = await query.CountAsync();

        // Sorting & Paging
        model.Results = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((model.Page - 1) * model.PageSize)
            .Take(model.PageSize)
            .ToListAsync();

        // Select lists
        model.Manufacturers = await _context.Manufacturers.OrderBy(m => m.CompanyName).ToListAsync();
        model.Categories = await _context.Categories.OrderBy(c => c.CategoryNameTr).ToListAsync();

        // Get local keys for the badge
        var resultKeys = model.Results.Select(r => r.ProductKey ?? "").ToList();
        ViewBag.LocalKeys = await _context.Products
            .Where(p => resultKeys.Contains(p.ProductKey))
            .Select(p => p.ProductKey)
            .ToListAsync();

        // Vehicle dropdown data
        ViewBag.VehicleTypes = await _context.VehicleTypes.Where(t => t.IsActive != false).ToListAsync();
        try
        {
            ViewBag.Brands = await _catalogService.GetManufacturersAsync(1); // Default to PC (Binek)
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load vehicle brands for CatalogSearch");
            ViewBag.Brands = new List<Services.External.RapidApiManufacturerDto>();
        }

        return View(model);
    }

    private static int DetectVehicleTypeId(int categoryId)
    {
        if (categoryId >= 200000 && categoryId < 300000) return 2; // Ağır / Hafif Ticari
        if (categoryId >= 300000 && categoryId < 400000) return 3; // Motosiklet
        if (categoryId >= 400000 && categoryId < 500000) return 10; // Akslar
        if (categoryId >= 700000 && categoryId < 800000) return 8; // Motorlar
        return 1; // Binek Araç (< 1000 or 100000..199999)
    }

    private async Task<int?> ResolveCategoryIdByTitleAsync(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;

        string cleanTitle = title.Trim();
        string lowerTitle = cleanTitle.ToLower();

        // 1. Categories tablosunda birebir isim eşleşmesi (ParentCategoryId > 0 olan alt kategoriler)
        var allActiveCats = await _context.Categories
            .Where(c => c.IsActive && c.ParentCategoryId.HasValue && c.ParentCategoryId.Value > 0 && !string.IsNullOrEmpty(c.CategoryNameTr))
            .Select(c => new { c.CategoryId, c.CategoryNameTr, c.ParentCategoryId })
            .ToListAsync();

        var directMatches = allActiveCats
            .Where(c => string.Equals(c.CategoryNameTr.Trim(), cleanTitle, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.CategoryId)
            .ToList();

        if (directMatches.Any())
        {
            var pcMatch = directMatches.FirstOrDefault(id => id < 1000 || (id >= 100000 && id < 200000));
            if (pcMatch > 0) return pcMatch;
            return directMatches.First();
        }

        // 2. Otomotiv Terimleri ve Eşanlamlılar Sözlüğü ile Akıllı Eşleştirme (Aşama 1 & 2 kural motoru)
        string normalized = NormalizeTurkishText(cleanTitle);
        var ruleMatch = MatchAutomotiveDomainCategory(normalized);
        if (ruleMatch.HasValue && allActiveCats.Any(c => c.CategoryId == ruleMatch.Value))
        {
            return ruleMatch.Value;
        }

        // 3. ProductTypes tablosundan ProTypeName eşleşmesi
        var pt = await _context.ProductTypes
            .Where(p => p.ProTypeName != null && p.ProTypeName.ToLower() == lowerTitle)
            .Select(p => p.CategoryIds)
            .FirstOrDefaultAsync();

        if (!string.IsNullOrEmpty(pt))
        {
            var catIdList = pt.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => int.TryParse(x.Trim(), out var parsed) ? parsed : 0)
                .Where(x => x > 0)
                .ToList();

            if (catIdList.Any())
            {
                var validCategories = allActiveCats
                    .Where(c => catIdList.Contains(c.CategoryId))
                    .Select(c => c.CategoryId)
                    .ToList();

                if (validCategories.Any())
                {
                    var pcMatch = validCategories.FirstOrDefault(id => id < 1000 || (id >= 100000 && id < 200000));
                    if (pcMatch > 0) return pcMatch;
                    return validCategories.First();
                }
            }
        }

        // 4. Kısmi eşleşme (Title kategori adını içeriyor veya kategori adı title'ı içeriyor)
        if (cleanTitle.Length >= 4)
        {
            var partialMatches = allActiveCats
                .Where(c => c.CategoryNameTr.IndexOf(cleanTitle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            cleanTitle.IndexOf(c.CategoryNameTr.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(c => c.CategoryId < 1000 ? 1 : (c.CategoryId >= 100000 && c.CategoryId < 200000 ? 2 : 3))
                .Select(c => c.CategoryId)
                .ToList();

            if (partialMatches.Any())
            {
                return partialMatches.First();
            }
        }

        return null;
    }

    private async Task<string> GetCategoryAncestorChainAsync(int leafCategoryId)
    {
        var chain = new HashSet<int> { leafCategoryId };
        int currentId = leafCategoryId;
        var visited = new HashSet<int> { leafCategoryId };

        while (currentId > 0)
        {
            var cat = await _context.Categories.FindAsync(currentId);
            if (cat?.ParentCategoryId != null && cat.ParentCategoryId.Value > 0 && !visited.Contains(cat.ParentCategoryId.Value))
            {
                chain.Add(cat.ParentCategoryId.Value);
                visited.Add(cat.ParentCategoryId.Value);
                currentId = cat.ParentCategoryId.Value;
            }
            else
            {
                break;
            }
        }
        return string.Join(",", chain.OrderBy(x => x));
    }

    private static string NormalizeTurkishText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        text = text.ToLowerInvariant()
            .Replace("i̇", "i")
            .Replace('ı', 'i')
            .Replace('ş', 's')
            .Replace('ç', 'c')
            .Replace('ğ', 'g')
            .Replace('ü', 'u')
            .Replace('ö', 'o');
        var sb = new System.Text.StringBuilder();
        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch) || char.IsWhiteSpace(ch)) sb.Append(ch);
            else sb.Append(' ');
        }
        return string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
    }

    private static int? MatchAutomotiveDomainCategory(string norm)
    {
        if (string.IsNullOrWhiteSpace(norm)) return null;

        // Rot & Direksiyon
        if (norm.Contains("aksiyel mafsal") || norm.Contains("rot mili") || norm.Contains("tekerlek sevk cubugu")) return 128;
        if (norm.Contains("uzun rot") || norm.Contains("rot basi") || norm.Contains("rot kolu")) return 131;
        if (norm.Contains("kisa rot")) return 140;
        if (norm.Contains("hidrolik pompasi") || norm.Contains("direksiyon pompasi")) return 130;
        if (norm.Contains("direksiyon kutusu") || norm.Contains("direksiyon disli")) return 472;
        if (norm.Contains("direksiyon korugu") || norm.Contains("koruk direksiyon")) return 50;

        // Radyatör & Soğutma & Klima
        if (norm.Contains("motor su radyatoru") || norm.Contains("su radyatoru") || norm.Contains("radyator")) return 105;
        if (norm.Contains("motor yag radyatoru") || norm.Contains("yag sogutucu") || norm.Contains("yag radyatoru")) return 103;
        if (norm.Contains("kondansator") || norm.Contains("klima radyatoru")) return 105;
        if (norm.Contains("sogutma maddesi flansi") || norm.Contains("su flansi")) return 106;
        if (norm.Contains("kalorifer motoru direnci") || norm.Contains("kalorifer rezistansi")) return 241;
        if (norm.Contains("kalorifer motoru") || norm.Contains("fan motoru")) return 101;
        if (norm.Contains("kalorifer petegi")) return 104;
        if (norm.Contains("fan musuru") || norm.Contains("radyator fan anahtari")) return 240;
        if (norm.Contains("termostat")) return 31;
        if (norm.Contains("klima kompresoru") || norm.Contains("kompresor klima")) return 100354;

        // Fren
        if (norm.Contains("tekerlek fren silindiri") || norm.Contains("fren silindiri") || norm.Contains("tekerlek silindiri")) return 21;
        if (norm.Contains("fren ana silindiri") || norm.Contains("fren ana merkezi")) return 74;
        if (norm.Contains("fren kaliperi")) return 20;
        if (norm.Contains("fren hortumu")) return 17;
        if (norm.Contains("fren balata") || norm.Contains("fren takimi diskli fren")) return 16;
        if (norm.Contains("fren diski")) return 15;
        if (norm.Contains("fren pabucu") || norm.Contains("fren pabuc")) return 19;
        if (norm.Contains("el fren teli") || norm.Contains("tel halat el freni")) return 73;
        if (norm.Contains("fren kampanasi")) return 18;
        if (norm.Contains("fren vakum pompasi") || norm.Contains("vakum pompasi")) return 158;
        if (norm.Contains("balata fisi") || norm.Contains("asinma sensoru")) return 227;

        // Sensörler & Elektrik
        if (norm.Contains("hava hacmi") || norm.Contains("hava akismetresi") || norm.Contains("maf")) return 188;
        if (norm.Contains("emme borusu basinci") || norm.Contains("sarj basinci") || norm.Contains("map sensoru") || norm.Contains("takviye basinc")) return 236;
        if (norm.Contains("sogutucu akiskan sicaklik") || norm.Contains("sicaklik sensoru") || norm.Contains("isi musuru") || norm.Contains("hararet musuru")) return 33;
        if (norm.Contains("eksantrik mili sensoru") || norm.Contains("eksantrik sens")) return 325;
        if (norm.Contains("krank mili sensoru") || norm.Contains("krank devir") || norm.Contains("impuls vericisi krank")) return 134;
        if (norm.Contains("egzoz gazi sicaklik") || norm.Contains("egzoz sicaklik")) return 326;
        if (norm.Contains("egzoz basinc")) return 359;
        if (norm.Contains("lastik basinc") || norm.Contains("tpms")) return 327;
        if (norm.Contains("park sensoru") || norm.Contains("park yardim")) return 431;
        if (norm.Contains("abs sensoru") || norm.Contains("tekerlek hiz sensoru")) return 70;
        if (norm.Contains("lambda sensoru") || norm.Contains("oksijen sensoru")) return 28;
        if (norm.Contains("yag basinc")) return 180;
        if (norm.Contains("geri vites lambasi") || norm.Contains("geri vites musuru")) return 286;
        if (norm.Contains("fren lambasi anahtari") || norm.Contains("fren musuru")) return 239;
        if (norm.Contains("konjektor") || norm.Contains("alternator regulatoru")) return 34;
        if (norm.Contains("atesleme bobini")) return 100150;
        if (norm.Contains("buji kablosu") || norm.Contains("atesleme kablosu")) return 100153;
        if (norm.Contains("atesleme bujisi") || norm.Contains("buji")) return 100151;
        if (norm.Contains("kizdirma bujisi")) return 100152;
        if (norm.Contains("alternator") || norm.Contains("sarj dinamosu")) return 34;
        if (norm.Contains("mars motoru") || norm.Contains("mars dislisi")) return 35;

        // Süspansiyon & Yürüyen
        if (norm.Contains("amortisor takozu") || norm.Contains("destek yatagi") || norm.Contains("destek yatak")) return 66;
        if (norm.Contains("aks burcu") || norm.Contains("aks govdesi") || norm.Contains("aks tasiyicisi")) return 223;
        if (norm.Contains("viraj demir lastigi") || norm.Contains("viraj demir burcu") || norm.Contains("yatak burcu stabilizator")) return 68;
        if (norm.Contains("z rot") || norm.Contains("viraj demiri") || norm.Contains("demir kol stabilizator") || norm.Contains("stabilizator")) return 143;
        if (norm.Contains("salincak") || norm.Contains("bugi kolu")) return 139;
        if (norm.Contains("salincak burcu") || norm.Contains("yataklama bugi")) return 221;
        if (norm.Contains("rotil") || norm.Contains("tasiyici kilavuz") || norm.Contains("suspansiyon rotili")) return 52;
        if (norm.Contains("tekerlek bilyasi") || norm.Contains("tekerlek rulmani") || norm.Contains("porya bilyasi")) return 141;
        if (norm.Contains("porya") || norm.Contains("tekerlek gobegi")) return 69;
        if (norm.Contains("amortisor")) return 74;
        if (norm.Contains("helezon yay") || norm.Contains("suspansiyon yayi") || norm.Contains("sasi yayi")) return 100122;
        if (norm.Contains("aks kafasi") || norm.Contains("aks basi")) return 160;
        if (norm.Contains("aks korugu") || norm.Contains("koruk tahrik mili")) return 100586;
        if (norm.Contains("aks mili") || norm.Contains("tahrik mili")) return 100013;

        // Debriyaj
        if (norm.Contains("debriyaj seti") || norm.Contains("baski balata")) return 58;
        if (norm.Contains("debriyaj merkezi") || norm.Contains("merkez silindir debriyaj")) return 152;
        if (norm.Contains("volan")) return 100057;
        if (norm.Contains("otomatik sanziman filtresi")) return 99;

        // Motor & Egzoz
        if (norm.Contains("turbosarj") || norm.Contains("turbo")) return 64;
        if (norm.Contains("egzoz susturucu") || norm.Contains("susturucu")) return 26;
        if (norm.Contains("partikul filtresi") || norm.Contains("dpf")) return 4;
        if (norm.Contains("egr valfi") || norm.Contains("agr valfi")) return 100551;
        if (norm.Contains("krank kasnagi") || norm.Contains("kayis kasnagi")) return 210;
        if (norm.Contains("krank kecesi") || norm.Contains("yag kecesi krank")) return 224;
        if (norm.Contains("kulbutor kapagi contasi") || norm.Contains("conta kulbutor")) return 208;
        if (norm.Contains("silindir kapak contasi") || norm.Contains("conta silindir")) return 128;
        if (norm.Contains("triger kayisi") || norm.Contains("triger seti")) return 100453;
        if (norm.Contains("kanalli v kayisi") || norm.Contains("v kayisi")) return 100450;
        if (norm.Contains("gergi makarasi") || norm.Contains("avare kasnak")) return 100451;
        if (norm.Contains("motor takozu") || norm.Contains("yataklama motor")) return 13;

        // Filtre
        if (norm.Contains("hava filtresi")) return 43;
        if (norm.Contains("yag filtresi")) return 46;
        if (norm.Contains("yakit filtresi")) return 44;
        if (norm.Contains("polen filtresi") || norm.Contains("kabin filtresi")) return 45;

        // Kaporta & Aydınlatma
        if (norm.Contains("yan ayna") || norm.Contains("dis ayna")) return 25;
        if (norm.Contains("silecek kolu") || norm.Contains("silecek cubuklari")) return 132;
        if (norm.Contains("silecek lastigi") || norm.Contains("silecek")) return 40;
        if (norm.Contains("far")) return 23;
        if (norm.Contains("sis fari")) return 80;
        if (norm.Contains("stop lambasi") || norm.Contains("arka lambalar")) return 77;
        if (norm.Contains("tampon")) return 91;
        if (norm.Contains("camurluk")) return 24;

        // Catch-alls
        if (norm.Contains("sensor") || norm.Contains("musur")) return 403;
        if (norm.Contains("fren")) return 2;
        if (norm.Contains("filtre")) return 9;
        if (norm.Contains("debriyaj")) return 58;
        if (norm.Contains("suspansiyon")) return 10;
        if (norm.Contains("direksiyon")) return 11;
        if (norm.Contains("klima")) return 5;
        if (norm.Contains("egzoz")) return 4;
        if (norm.Contains("conta")) return 404;

        return null;
    }

    [HttpGet]
    [Route("GetParentCategories")]
    public async Task<IActionResult> GetParentCategories(int vehicleTypeId = 1)
    {
        try
        {
            var query = _context.Categories
                .Where(c => c.IsActive && (c.ParentCategoryId == null || c.ParentCategoryId == 0));

            if (vehicleTypeId == 1)
            {
                query = query.Where(c => c.CategoryId < 1000 || (c.CategoryId >= 100000 && c.CategoryId < 200000));
            }
            else if (vehicleTypeId == 2 || vehicleTypeId == 4)
            {
                query = query.Where(c => c.CategoryId >= 200000 && c.CategoryId < 300000);
            }
            else if (vehicleTypeId == 3)
            {
                query = query.Where(c => c.CategoryId >= 300000 && c.CategoryId < 400000);
            }
            else if (vehicleTypeId == 10)
            {
                query = query.Where(c => c.CategoryId >= 400000 && c.CategoryId < 500000);
            }
            else if (vehicleTypeId == 8)
            {
                query = query.Where(c => c.CategoryId >= 700000 && c.CategoryId < 800000);
            }

            var roots = await query.ToListAsync();

            var items = roots
                .GroupBy(c => (c.CategoryNameTr ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    id = string.Join(",", g.Select(x => x.CategoryId)),
                    name = g.Key
                })
                .OrderBy(x => x.name)
                .ToList();

            return Json(new { success = true, vehicleTypeId, items });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetParentCategories error");
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpGet]
    [Route("GetSubCategories")]
    public async Task<IActionResult> GetSubCategories(int? parentId, int? selectedId, string? parentIds = null)
    {
        try
        {
            var allActive = await _context.Categories
                .Where(c => c.IsActive)
                .Select(c => new { c.CategoryId, c.CategoryNameTr, c.ParentCategoryId })
                .ToListAsync();

            var parentIdSet = new HashSet<int>(allActive.Where(c => c.ParentCategoryId.HasValue).Select(c => c.ParentCategoryId!.Value));

            // Durum 1: selectedId verildiğinde (TecDoc'tan klonlama veya düzenleme):
            // Kökten yaprağa kadar tüm hiyerarşi zincirini ve her seviyedeki kardeş öğeleri döndürür.
            if (selectedId.HasValue && selectedId.Value > 0)
            {
                var target = allActive.FirstOrDefault(c => c.CategoryId == selectedId.Value);
                if (target == null)
                {
                    // Fallback: Belki bir TecDoc articleId veya eşleşmeyen ID geçildi
                    var art = await _context.Articles.FirstOrDefaultAsync(a => a.GenericArticleId == selectedId.Value);
                    string candidate = art?.ProductTitle ?? "";
                    if (string.IsNullOrEmpty(candidate))
                    {
                        var prod = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == (art != null ? art.ProductKey : null));
                        candidate = prod?.ProductName ?? "";
                    }

                    if (!string.IsNullOrEmpty(candidate))
                    {
                        var fallbackId = await ResolveCategoryIdByTitleAsync(candidate);
                        if (fallbackId.HasValue)
                        {
                            target = allActive.FirstOrDefault(c => c.CategoryId == fallbackId.Value);
                            selectedId = fallbackId.Value;
                        }
                    }
                }

                if (target != null)
                {
                    var chain = new List<dynamic>();
                    var curr = target;
                    while (curr != null)
                    {
                        bool hasChildren = parentIdSet.Contains(curr.CategoryId);
                        chain.Insert(0, new
                        {
                            id = curr.CategoryId,
                            name = curr.CategoryNameTr,
                            parentId = curr.ParentCategoryId,
                            hasChildren
                        });

                        if (!curr.ParentCategoryId.HasValue || curr.ParentCategoryId.Value == 0)
                            break;

                        curr = allActive.FirstOrDefault(c => c.CategoryId == curr.ParentCategoryId.Value);
                    }

                    int rootId = chain.First().id;
                    int vType = DetectVehicleTypeId(rootId);

                    var rootCat = allActive.FirstOrDefault(c => c.CategoryId == rootId);
                    string level1ParentValue = rootId.ToString();
                    if (rootCat != null && !string.IsNullOrWhiteSpace(rootCat.CategoryNameTr))
                    {
                        var matchingRoots = allActive
                            .Where(c => (c.ParentCategoryId == null || c.ParentCategoryId == 0)
                                     && DetectVehicleTypeId(c.CategoryId) == vType
                                     && string.Equals((c.CategoryNameTr ?? "").Trim(), rootCat.CategoryNameTr.Trim(), StringComparison.OrdinalIgnoreCase))
                            .Select(c => c.CategoryId)
                            .ToList();
                        if (matchingRoots.Count > 1)
                        {
                            level1ParentValue = string.Join(",", matchingRoots);
                        }
                    }

                    var levelsData = new List<dynamic>();
                    for (int i = 0; i < chain.Count; i++)
                    {
                        var node = chain[i];
                        if (i == 0)
                        {
                            levelsData.Add(new { level = 1, selectedValue = level1ParentValue, name = node.name });
                        }
                        else
                        {
                            int pId = chain[i - 1].id;
                            var siblings = allActive
                                .Where(c => c.ParentCategoryId == pId)
                                .GroupBy(c => (c.CategoryNameTr ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                                .Select(g => new
                                {
                                    id = g.First().CategoryId,
                                    name = g.Key,
                                    hasChildren = parentIdSet.Contains(g.First().CategoryId)
                                })
                                .OrderBy(x => x.name)
                                .ToList();

                            levelsData.Add(new
                            {
                                level = i + 1,
                                selectedValue = node.id,
                                name = node.name,
                                items = siblings,
                                hasChildren = node.hasChildren
                            });
                        }
                    }

                    return Json(new
                    {
                        success = true,
                        vehicleTypeId = vType,
                        selectedId = selectedId.Value,
                        leafName = target.CategoryNameTr,
                        chain = levelsData
                    });
                }
            }

            // Durum 2: parentIds veya parentId verildiğinde doğrudan alt öğeleri döndürür.
            var pIdList = new List<int>();
            if (!string.IsNullOrWhiteSpace(parentIds))
            {
                pIdList.AddRange(parentIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => int.TryParse(s.Trim(), out var id) ? id : 0)
                    .Where(id => id > 0));
            }
            if (parentId.HasValue && parentId.Value > 0 && !pIdList.Contains(parentId.Value))
            {
                pIdList.Add(parentId.Value);
            }

            if (pIdList.Any())
            {
                var directChildren = allActive
                    .Where(c => c.ParentCategoryId.HasValue && pIdList.Contains(c.ParentCategoryId.Value))
                    .GroupBy(c => (c.CategoryNameTr ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g => new
                    {
                        id = g.First().CategoryId,
                        name = g.Key,
                        hasChildren = parentIdSet.Contains(g.First().CategoryId)
                    })
                    .OrderBy(x => x.name)
                    .ToList();

                return Json(new
                {
                    success = true,
                    parentId = pIdList.FirstOrDefault(),
                    items = directChildren
                });
            }

            return Json(new { success = true, items = new List<object>() });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetSubCategories error");
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpGet]
    [Route("GelismişUrunEkle")]
    public async Task<IActionResult> CreateAdvancedProduct(string? cloneFrom)
    {
        ViewBag.Vendors = await _context.Customers.Where(c => c.CariType == "Vendor" || c.CariType == "Both").OrderBy(c => c.CompanyName).ToListAsync();
        ViewBag.CashDesks = await _context.CashDesks.Where(d => d.IsActive).OrderBy(d => d.CashDeskName).ToListAsync();
        ViewBag.Tenants = await _context.OurCustomers.Where(t => t.IsActive).OrderBy(t => t.Name).ToListAsync();
        
        // Default to Binek Araç (vehicleTypeId = 1)
        var defaultRoots = await _context.Categories
            .Where(c => c.IsActive && (c.ParentCategoryId == null || c.ParentCategoryId == 0) &&
                        (c.CategoryId < 1000 || (c.CategoryId >= 100000 && c.CategoryId < 200000)))
            .OrderBy(c => c.CategoryNameTr)
            .ToListAsync();

        ViewBag.ParentCategories = defaultRoots
            .GroupBy(c => (c.CategoryNameTr ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new CategorySelectDto
            {
                Id = string.Join(",", g.Select(x => x.CategoryId)),
                Name = g.Key
            })
            .OrderBy(x => x.Name)
            .ToList();
        ViewBag.SelectedVehicleTypeId = 1;

        var model = new AdvancedProductViewModel
        {
            Manufacturers = await _context.Manufacturers.ToListAsync(),
            Categories = await _context.Categories.ToListAsync(),
            TaxRates = await _context.TaxRates.ToListAsync(),
            AllSuppliers = await _context.AllSuppliers.OrderBy(s => s.SupplierName).ToListAsync(),
            GenericArticles = GetCommonGenericArticles(),
            AvailableCriteriaTypes = await _context.ProductCriteriaTypes.OrderBy(t => t.CriteriaName).ToListAsync(),
            AvailableWarehouses = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).ToListAsync(),
            AvailableShelves = await _context.SupplierWarehouseShelves.Where(s => s.IsActive).OrderBy(s => s.ShelfName).ToListAsync()
        };

        if (!string.IsNullOrEmpty(cloneFrom))
        {
            // First look in local Products
            var masterProduct = await _context.Products
                .Include(p => p.Articles)
                .Include(p => p.Oemnumbers)
                .Include(p => p.ProductCriteriaValues)
                    .ThenInclude(v => v.CriteriaType)
                .FirstOrDefaultAsync(p => p.ProductKey == cloneFrom);

            if (masterProduct == null)
            {
                // Fallback to master catalog schema (dbo)
                masterProduct = await _context.Products
                    .FromSqlRaw("SELECT * FROM dbo.\"Products\"")
                    .FirstOrDefaultAsync(p => p.ProductKey == cloneFrom);
                if (masterProduct != null)
                {
                    masterProduct.Articles = await _context.Articles.Where(a => a.ProductKey == cloneFrom).ToListAsync();
                    masterProduct.Oemnumbers = await _context.Oemnumbers.Where(o => o.ProductKey == cloneFrom).ToListAsync();
                    masterProduct.ProductCriteriaValues = await _context.ProductCriteriaValues.Include(v => v.CriteriaType).Where(v => v.ProductKey == cloneFrom).ToListAsync();
                }
            }

            if (masterProduct != null)
            {
                var article = masterProduct.Articles.FirstOrDefault();

                model.IsInTdc = false;
                model.CloneProductKey = masterProduct.ProductKey;
                if (string.IsNullOrWhiteSpace(model.ProductName))
                {
                    model.ProductName = masterProduct.ProductName;
                }
                model.BrandName = masterProduct.BrandName;
                model.AllSupplierId = masterProduct.AllSupplierId;
                model.ManufacturerId = masterProduct.ManufacturerId;
                model.BasePrice = masterProduct.BasePrice;
                model.BaseCurrency = masterProduct.BaseCurrency;
                model.TaxRateId = masterProduct.TaxRateId;

                model.ArticleId = article?.ArticleId ?? 0;
                model.ProductTitle = article?.ProductTitle ?? masterProduct.ProductName;
                model.ProductSubTitle = article?.ProductSubTitle;

                // Akıllı Kategori Çözümleme
                int? resolvedCatId = null;
                if (!string.IsNullOrEmpty(masterProduct.CategoryIds))
                {
                    var parts = masterProduct.CategoryIds.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var part in parts)
                    {
                        if (int.TryParse(part.Trim(), out var parsed) && parsed > 0 && await _context.Categories.AnyAsync(c => c.CategoryId == parsed && c.IsActive))
                        {
                            resolvedCatId = parsed;
                            break;
                        }
                    }
                }

                if (!resolvedCatId.HasValue && article?.GenericArticleId != null && article.GenericArticleId > 0)
                {
                    if (await _context.Categories.AnyAsync(c => c.CategoryId == article.GenericArticleId.Value && c.IsActive))
                    {
                        resolvedCatId = article.GenericArticleId.Value;
                    }
                }

                if (!resolvedCatId.HasValue)
                {
                    resolvedCatId = await ResolveCategoryIdByTitleAsync(model.ProductTitle);
                }

                model.GenericArticleId = resolvedCatId ?? article?.GenericArticleId;
                model.CategoryId = resolvedCatId;

                if (model.GenericArticleId.HasValue)
                {
                    var gCat = await _context.Categories.FindAsync(model.GenericArticleId.Value);
                    var pId = gCat?.ParentCategoryId;
                    int? rootParentId = null;
                    while (pId.HasValue && pId.Value > 0)
                    {
                        var pCat = await _context.Categories.FindAsync(pId.Value);
                        if (pCat == null || !pCat.ParentCategoryId.HasValue || pCat.ParentCategoryId.Value == 0)
                        {
                            rootParentId = pId.Value;
                            break;
                        }
                        pId = pCat.ParentCategoryId;
                    }

                    if (rootParentId.HasValue)
                    {
                        int detectedVType = DetectVehicleTypeId(rootParentId.Value);
                        ViewBag.SelectedVehicleTypeId = detectedVType;

                        var activeRootsQuery = _context.Categories
                            .Where(c => c.IsActive && (c.ParentCategoryId == null || c.ParentCategoryId == 0));

                        if (detectedVType == 1)
                            activeRootsQuery = activeRootsQuery.Where(c => c.CategoryId < 1000 || (c.CategoryId >= 100000 && c.CategoryId < 200000));
                        else if (detectedVType == 2 || detectedVType == 4)
                            activeRootsQuery = activeRootsQuery.Where(c => c.CategoryId >= 200000 && c.CategoryId < 300000);
                        else if (detectedVType == 3)
                            activeRootsQuery = activeRootsQuery.Where(c => c.CategoryId >= 300000 && c.CategoryId < 400000);
                        else if (detectedVType == 10)
                            activeRootsQuery = activeRootsQuery.Where(c => c.CategoryId >= 400000 && c.CategoryId < 500000);
                        else if (detectedVType == 8)
                            activeRootsQuery = activeRootsQuery.Where(c => c.CategoryId >= 700000 && c.CategoryId < 800000);

                        var rootsForType = await activeRootsQuery.ToListAsync();
                        var rootGroups = rootsForType
                            .GroupBy(c => (c.CategoryNameTr ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                            .Select(g => new CategorySelectDto
                            {
                                Id = string.Join(",", g.Select(x => x.CategoryId)),
                                Name = g.Key
                            })
                            .OrderBy(x => x.Name)
                            .ToList();

                        ViewBag.ParentCategories = rootGroups;

                        var matchedGroup = rootGroups.FirstOrDefault(g => g.Id.Split(',').Contains(rootParentId.Value.ToString()));
                        ViewBag.SelectedParentCategoryId = matchedGroup?.Id ?? rootParentId.Value.ToString();

                        var queue = new Queue<int>();
                        var rootList = (matchedGroup?.Id ?? rootParentId.Value.ToString())
                            .Split(',')
                            .Select(s => int.TryParse(s, out var v) ? v : 0)
                            .Where(v => v > 0)
                            .ToList();

                        foreach (var rId in rootList) queue.Enqueue(rId);
                        var allActiveCats = await _context.Categories.Where(c => c.IsActive).ToListAsync();
                        var descendants = new List<Category>();
                        while (queue.Count > 0)
                        {
                            var cur = queue.Dequeue();
                            var children = allActiveCats.Where(c => c.ParentCategoryId == cur).ToList();
                            foreach (var ch in children)
                            {
                                descendants.Add(ch);
                                queue.Enqueue(ch.CategoryId);
                            }
                        }

                        ViewBag.InitialSubCategories = descendants
                            .GroupBy(c => c.CategoryId)
                            .Select(g => g.First())
                            .Select(c => new
                            {
                                id = c.CategoryId,
                                name = rootList.Contains(c.ParentCategoryId ?? 0)
                                    ? c.CategoryNameTr
                                    : $"{allActiveCats.FirstOrDefault(p => p.CategoryId == c.ParentCategoryId)?.CategoryNameTr ?? ""} > {c.CategoryNameTr}"
                            })
                            .OrderBy(c => c.name)
                            .ToList();
                    }
                }

                model.OEReferences = masterProduct.Oemnumbers.Select(o => new OEReferenceItem
                {
                    ManufacturerName = o.Manufacturer ?? "",
                    OENumber = o.OemNumber ?? ""
                }).ToList();

                model.Criteria = masterProduct.ProductCriteriaValues.Select(v => new ProductCriteriaItem
                {
                    CriteriaTypeId = v.CriteriaTypeId,
                    CriteriaName = v.CriteriaType?.CriteriaName,
                    Value = v.CriteriaValue
                }).ToList();

                ViewBag.MasterProductInfo = $"{masterProduct.BrandName} - {masterProduct.ProductNumber} ({masterProduct.ProductName})";
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("GelismişUrunEkle")]
    public async Task<IActionResult> CreateAdvancedProduct(AdvancedProductViewModel model)
    {
        // 1. Şablon (Template) satırlarından gelen geçersiz ModelState anahtarlarını temizle
        var templateKeys = ModelState.Keys.Where(k => k.Contains("INDEX")).ToList();
        foreach (var k in templateKeys)
        {
            ModelState.Remove(k);
        }

        // 2. Boş/şablon satırlarını koleksiyonlardan temizle
        if (model.OEReferences != null)
        {
            model.OEReferences = model.OEReferences
                .Where(o => !o.IsDeleted && (!string.IsNullOrWhiteSpace(o.OENumber) || !string.IsNullOrWhiteSpace(o.ManufacturerName)))
                .ToList();
            if (!model.OEReferences.Any())
            {
                var oeKeys = ModelState.Keys.Where(k => k.StartsWith("OEReferences")).ToList();
                foreach (var k in oeKeys) ModelState.Remove(k);
            }
        }

        if (model.Criteria != null)
        {
            model.Criteria = model.Criteria
                .Where(c => !c.IsDeleted && !string.IsNullOrWhiteSpace(c.Value))
                .ToList();
            if (!model.Criteria.Any())
            {
                var critKeys = ModelState.Keys.Where(k => k.StartsWith("Criteria")).ToList();
                foreach (var k in critKeys) ModelState.Remove(k);
            }
        }

        if (model.StockLocations != null)
        {
            model.StockLocations = model.StockLocations
                .Where(l => !l.IsDeleted && l.WarehouseId > 0)
                .ToList();
            if (!model.StockLocations.Any())
            {
                var locKeys = ModelState.Keys.Where(k => k.StartsWith("StockLocations")).ToList();
                foreach (var k in locKeys) ModelState.Remove(k);
            }
        }

        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Ana Ürün (Product)
                var cleanNum = model.ProductNumber.Replace(" ", "").Replace("-", "").ToUpper();

                // Safely ensure BrandName from AllSupplierId if not present
                if (string.IsNullOrWhiteSpace(model.BrandName) && model.AllSupplierId.HasValue)
                {
                    var supplier = await _context.AllSuppliers.FindAsync(model.AllSupplierId.Value);
                    if (supplier != null)
                    {
                        model.BrandName = supplier.SupplierName;
                    }
                }

                var brandPrefix = !string.IsNullOrWhiteSpace(model.BrandName) 
                    ? model.BrandName.Trim().ToUpper().Replace(" ", "_") 
                    : "LOCAL";

                var targetProductKey = $"{brandPrefix}_{cleanNum}";
                if (await _context.Products.AnyAsync(p => p.ProductKey == targetProductKey))
                {
                    targetProductKey = $"{brandPrefix}_{cleanNum}_{(model.GenericArticleId ?? model.CategoryId ?? 0)}_{DateTime.Now.Ticks % 10000}";
                }

                var product = new Product
                {
                    ProductName = model.ProductName,
                    ProductNumber = !string.IsNullOrWhiteSpace(model.ProductNumber) ? model.ProductNumber.Trim() : cleanNum,
                    CleanedProductNumber = cleanNum,
                    BrandName = model.BrandName,
                    AllSupplierId = model.AllSupplierId,
                    BasePrice = model.BasePrice ?? 0m,
                    BaseCurrency = model.BaseCurrency ?? "TRY",
                    TaxRateId = model.TaxRateId,
                    CategoryIds = model.CategoryId.HasValue ? await GetCategoryAncestorChainAsync(model.CategoryId.Value) : (model.GenericArticleId?.ToString()),
                    ManufacturerId = model.ManufacturerId,
                    ProductKey = targetProductKey,
                    CreatedAt = DateTime.Now,
                    IsActive = true,
                    IsInTdc = false, // Lokal ürün ekleme formu her zaman lokal ürün (IsInTdc = false) üretir
                    CloneProductKey = model.CloneProductKey
                };
                _context.Products.Add(product);
                await _context.SaveChangesAsync();

                // 2. TecDoc Article Bağlantısı
                var article = new Article
                {
                    ProductKey = product.ProductKey,
                    ArticleNumber = model.ProductNumber,
                    GenericArticleId = model.GenericArticleId ?? model.CategoryId,
                    ProductTitle = model.ProductTitle ?? model.ProductName,
                    ProductSubTitle = model.ProductSubTitle
                };
                _context.Articles.Add(article);

                // 2.5 Create Inventory Settings (Locations)
                int totalQuantity = 0;
                if (model.StockLocations != null && model.StockLocations.Any())
                {
                    foreach (var loc in model.StockLocations.Where(l => !l.IsDeleted))
                    {
                        var inv = new Inventory
                        {
                            ProductKey = product.ProductKey,
                            WarehouseId = loc.WarehouseId,
                            ShelfId = loc.ShelfId,
                            StockQuantity = loc.StockQuantity,
                            ReorderLevel = loc.ReorderLevel
                        };
                        _context.Inventories.Add(inv);
                        totalQuantity += loc.StockQuantity;
                    }
                }
                product.QuantityInStock = totalQuantity;
                await _context.SaveChangesAsync(); // Save product to get tracking

                // Stok Giriş Hareketi ve Finansal Entegrasyon
                if (totalQuantity > 0)
                {
                    var movement = new StockMovement
                    {
                        ProductKey = product.ProductKey,
                        MovementType = "Giriş",
                        Quantity = totalQuantity,
                        PreviousStock = 0,
                        NewStock = totalQuantity,
                        MovementDate = DateTime.Now,
                        PaymentMethod = model.StockEntryType == "SatınAlma" ? model.PaymentMethod : "Cari",
                        Notes = model.StockEntryType == "SatınAlma" ? "Satın Alma Yoluyla Stok Girişi" : "Devir/Depo Mevcudu Girişi"
                    };

                    if (model.StockEntryType == "SatınAlma" && model.SelectedVendorId.HasValue)
                    {
                        var vendorId = model.SelectedVendorId.Value;
                        // Satıcı ve Tedarikçi (Supplier) eşleştirme
                        var supplierExists = await _context.Suppliers.AnyAsync(s => s.SupplierId == vendorId);
                        if (!supplierExists)
                        {
                            var vendorObj = await _context.Customers.FindAsync(vendorId);
                            if (vendorObj != null)
                            {
                                var newSup = new Supplier
                                {
                                    SupplierId = vendorObj.CustomerId,
                                    SupplierName = vendorObj.CompanyName,
                                    TaxNumber = vendorObj.TaxNumber,
                                    Phone = vendorObj.Phone,
                                    ContactEmail = vendorObj.Email
                                };
                                _context.Suppliers.Add(newSup);
                                await _context.SaveChangesAsync();
                            }
                        }

                        movement.SupplierId = vendorId;
                        movement.UnitCost = model.PurchaseUnitCost ?? 0;
                        movement.Currency = model.PurchaseCurrency;

                        // Tutar Hesaplama
                        decimal totalCost = totalQuantity * (model.PurchaseUnitCost ?? 0);

                        // A. Cari Hareket
                        var cariTx = new AccountTransaction
                        {
                            TransactionType = "Credit", // Tedarikçi alacaklı
                            Amount = totalCost,
                            Currency = model.PurchaseCurrency,
                            Description = $"Stok Alımı (Giriş): {product.ProductName} ({totalQuantity} adet)",
                            TransactionDate = DateTime.Now
                        };
                        var vendorDetails = await _context.Customers.FindAsync(vendorId);
                        if (vendorDetails != null)
                        {
                            cariTx.Description = $"[Satıcı: {vendorDetails.CompanyName}] {cariTx.Description}";
                        }
                        _context.AccountTransactions.Add(cariTx);

                        // B. Kasa Hareketi (Nakit)
                        if (model.PaymentMethod == "Nakit" && model.CashDeskId.HasValue)
                        {
                            var desk = await _context.CashDesks.FindAsync(model.CashDeskId.Value);
                            if (desk != null)
                            {
                                var cashTx = new CashTransaction
                                {
                                    CashDeskId = desk.CashDeskId,
                                    TransactionType = "Out", // Kasadan para çıkışı
                                    Amount = totalCost,
                                    Description = $"Stok Giriş Ödemesi: {product.ProductName} ({totalQuantity} adet, Satıcı: {vendorDetails?.CompanyName})",
                                    TransactionDate = DateTime.Now,
                                    ReferenceType = "StockMovement"
                                };
                                _context.CashTransactions.Add(cashTx);
                                desk.CurrentBalance -= totalCost;
                            }
                        }
                    }

                    _context.StockMovements.Add(movement);
                    await _context.SaveChangesAsync();

                    // Cari ve Kasa hareketlerine StockMovementId bağla
                    var lastCari = await _context.AccountTransactions.OrderByDescending(t => t.TransactionId).FirstOrDefaultAsync(t => t.TransactionDate >= movement.MovementDate.Value.AddSeconds(-5));
                    if (lastCari != null && lastCari.StockMovementId == null)
                    {
                        lastCari.StockMovementId = movement.MovementId;
                    }
                    var lastCash = await _context.CashTransactions.OrderByDescending(t => t.TransactionId).FirstOrDefaultAsync(t => t.TransactionDate >= movement.MovementDate.Value.AddSeconds(-5));
                    if (lastCash != null && lastCash.StockMovementId == null)
                    {
                        lastCash.StockMovementId = movement.MovementId;
                    }
                }

                // 3. OE Referansları
                if (model.OEReferences != null && model.OEReferences.Any(o => !o.IsDeleted && !string.IsNullOrEmpty(o.OENumber)))
                {
                    foreach (var oe in model.OEReferences.Where(o => !o.IsDeleted && !string.IsNullOrEmpty(o.OENumber)))
                    {
                        _context.Oemnumbers.Add(new Oemnumber
                        {
                            ProductKey = product.ProductKey,
                            OemNumber = oe.OENumber.Replace(" ", "").Replace("-", "").ToUpper(),
                            Manufacturer = oe.ManufacturerName,
                            ReferenceInfo = "Manual Entry"
                        });
                    }
                }
                else if (!string.IsNullOrEmpty(model.CloneProductKey))
                {
                    var masterOes = await _context.Oemnumbers.Where(o => o.ProductKey == model.CloneProductKey).ToListAsync();
                    foreach (var oe in masterOes)
                    {
                        _context.Oemnumbers.Add(new Oemnumber
                        {
                            ProductKey = product.ProductKey,
                            OemNumber = oe.OemNumber,
                            Manufacturer = oe.Manufacturer,
                            ReferenceInfo = $"Cloned from {model.CloneProductKey}"
                        });
                    }
                }

                // 4. Teknik Kriterler
                if (model.Criteria != null && model.Criteria.Any(c => !c.IsDeleted && !string.IsNullOrEmpty(c.Value)))
                {
                    foreach (var crit in model.Criteria.Where(c => !c.IsDeleted && !string.IsNullOrEmpty(c.Value)))
                    {
                        _context.ProductCriteriaValues.Add(new ProductCriteriaValue
                        {
                            ProductKey = product.ProductKey,
                            CriteriaTypeId = crit.CriteriaTypeId,
                            CriteriaValue = crit.Value
                        });
                    }
                }
                else if (!string.IsNullOrEmpty(model.CloneProductKey))
                {
                    var masterCrits = await _context.ProductCriteriaValues.Where(c => c.ProductKey == model.CloneProductKey).ToListAsync();
                    foreach (var crit in masterCrits)
                    {
                        _context.ProductCriteriaValues.Add(new ProductCriteriaValue
                        {
                            ProductKey = product.ProductKey,
                            CriteriaTypeId = crit.CriteriaTypeId,
                            CriteriaValue = crit.CriteriaValue
                        });
                    }
                }

                await _context.SaveChangesAsync();

                // Sync Global Clone Mappings
                if (!product.IsInTdc && !string.IsNullOrEmpty(product.CloneProductKey) && !string.IsNullOrEmpty(product.BrandName))
                {
                    cleanNum = product.ProductNumber.Replace(" ", "").Replace("-", "").ToUpper();
                    var existingMapping = await _context.GlobalCloneMappings.AnyAsync(m => 
                        m.LocalBrand.ToUpper() == product.BrandName.ToUpper() && 
                        m.LocalPartNumber.Replace(" ", "").Replace("-", "").ToUpper() == cleanNum);
                        
                    if (!existingMapping)
                    {
                        var mapping = new GlobalCloneMapping
                        {
                            LocalBrand = product.BrandName,
                            LocalPartNumber = product.ProductNumber,
                            MasterProductKey = product.CloneProductKey,
                            MappedAt = DateTime.UtcNow
                        };
                        _context.GlobalCloneMappings.Add(mapping);
                        await _context.SaveChangesAsync();
                    }
                }

                await transaction.CommitAsync();
                TempData["Success"] = $"'{product.ProductName}' ({product.ProductNumber}) adlı lokal ürün başarıyla kaydedildi.";
                return RedirectToAction("Products");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Lokal ürün kaydedilirken hata oluştu: {Message}", ex.Message);
                TempData["Error"] = "Kayıt sırasında veritabanı hatası oluştu: " + ex.Message;
                ModelState.AddModelError("", "Kayıt sırasında hata oluştu: " + ex.Message);
            }
        }
        else
        {
            var errList = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Where(m => !string.IsNullOrEmpty(m)).ToList();
            TempData["Error"] = "Formda eksik veya hatalı alanlar var: " + string.Join("; ", errList);
        }

        ViewBag.Vendors = await _context.Customers.Where(c => c.CariType == "Vendor" || c.CariType == "Both").OrderBy(c => c.CompanyName).ToListAsync();
        ViewBag.CashDesks = await _context.CashDesks.Where(d => d.IsActive).OrderBy(d => d.CashDeskName).ToListAsync();
        ViewBag.Tenants = await _context.OurCustomers.Where(t => t.IsActive).OrderBy(t => t.Name).ToListAsync();
        var defaultRoots = await _context.Categories
            .Where(c => c.IsActive && (c.ParentCategoryId == null || c.ParentCategoryId == 0) &&
                        (c.CategoryId < 1000 || (c.CategoryId >= 100000 && c.CategoryId < 200000)))
            .OrderBy(c => c.CategoryNameTr)
            .ToListAsync();

        ViewBag.ParentCategories = defaultRoots
            .GroupBy(c => (c.CategoryNameTr ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new CategorySelectDto
            {
                Id = string.Join(",", g.Select(x => x.CategoryId)),
                Name = g.Key
            })
            .OrderBy(x => x.Name)
            .ToList();
        ViewBag.SelectedVehicleTypeId = 1;

        model.Manufacturers = await _context.Manufacturers.ToListAsync();
        model.Categories = await _context.Categories.ToListAsync();
        model.TaxRates = await _context.TaxRates.ToListAsync();
        model.AllSuppliers = await _context.AllSuppliers.OrderBy(s => s.SupplierName).ToListAsync();
        model.GenericArticles = GetCommonGenericArticles();
        model.AvailableCriteriaTypes = await _context.ProductCriteriaTypes.OrderBy(t => t.CriteriaName).ToListAsync();
        model.AvailableWarehouses = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).ToListAsync();
        model.AvailableShelves = await _context.SupplierWarehouseShelves.Where(s => s.IsActive).OrderBy(s => s.ShelfName).ToListAsync();
        return View(model);
    }

    [HttpPost]
    [Route("UrunleriIceriAktar")]
    public async Task<IActionResult> ImportLocalProducts([FromBody] ImportLocalProductsRequest request)
    {
        if (request == null || request.Products == null || !request.Products.Any())
        {
            return Json(new { success = false, message = "Aktarılacak ürün verisi bulunamadı." });
        }

        // Dinamik olarak kiracı şemasını değiştir (SuperAdmin farklı firmaya yüklemek istemişse)
        if (!string.IsNullOrEmpty(request.TargetTenantId))
        {
            var tenantService = HttpContext.RequestServices.GetRequiredService<ITenantService>();
            var targetTenant = tenantService.GetTenantById(request.TargetTenantId);
            if (targetTenant != null && !string.IsNullOrEmpty(targetTenant.SchemaName))
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(targetTenant.SchemaName, "^[a-zA-Z_][a-zA-Z0-9_]*$"))
                {
                    var safeSearchPath = $"{targetTenant.SchemaName}, dbo, public";
                    await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('search_path', {safeSearchPath}, false);");
                }
            }
        }

        var validItems = request.Products
            .Where(p => !string.IsNullOrWhiteSpace(p.ProductNumber))
            .Select(p =>
            {
                var num = p.ProductNumber!.Trim();
                var cleanNum = num.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").ToUpper();
                var name = !string.IsNullOrWhiteSpace(p.ProductName) ? p.ProductName.Trim() : num;
                var brand = !string.IsNullOrWhiteSpace(p.BrandName)
                    ? p.BrandName.Trim().ToUpper()
                    : (!string.IsNullOrWhiteSpace(request.DefaultBrandName) ? request.DefaultBrandName.Trim().ToUpper() : "LOKAL");
                return new
                {
                    Original = p,
                    ProductNumber = num,
                    CleanedNum = cleanNum,
                    ProductName = name,
                    BrandName = brand
                };
            })
            .Where(p => !string.IsNullOrWhiteSpace(p.CleanedNum))
            .GroupBy(p => $"{p.BrandName}_{p.CleanedNum}")
            .Select(g => g.Last())
            .ToList();

        if (!validItems.Any())
        {
            return Json(new { success = false, message = "Aktarılacak geçerli ürün satırı bulunamadı. Lütfen Parça No alanının dolu olduğundan emin olun." });
        }

        var taxRates = await _context.TaxRates.ToListAsync();
        var defaultTax = taxRates.FirstOrDefault(t => t.TaxRate1 == 20) ?? taxRates.FirstOrDefault();

        var warehouses = await _context.SupplierWarehouses
            .Where(w => w.IsActive)
            .Include(w => w.Shelves)
            .ToListAsync();

        SupplierWarehouse? defaultWarehouse = null;
        if (request.DefaultWarehouseId.HasValue)
        {
            defaultWarehouse = warehouses.FirstOrDefault(w => w.WarehouseId == request.DefaultWarehouseId.Value);
        }
        defaultWarehouse ??= warehouses.FirstOrDefault();

        var allSuppliers = await _context.AllSuppliers.ToListAsync();
        var allCategories = await _context.Categories.Where(c => c.IsActive).ToListAsync();

        var cleanNums = validItems.Select(v => v.CleanedNum).Distinct().ToList();
        var existingProducts = await _context.Products
            .Include(p => p.Articles)
            .Include(p => p.Inventories)
            .Include(p => p.Oemnumbers)
            .Where(p => p.CleanedProductNumber != null && cleanNums.Contains(p.CleanedProductNumber))
            .ToListAsync();

        var existingDict = existingProducts
            .Where(p => !string.IsNullOrEmpty(p.CleanedProductNumber))
            .GroupBy(p => $"{p.BrandName?.ToUpper() ?? "LOKAL"}_{p.CleanedProductNumber}")
            .ToDictionary(g => g.Key, g => g.First());

        var existingByCleanNum = existingProducts
            .Where(p => !string.IsNullOrEmpty(p.CleanedProductNumber))
            .GroupBy(p => p.CleanedProductNumber!)
            .ToDictionary(g => g.Key, g => g.First());

        var usedProductKeys = new HashSet<string>(
            await _context.Products.Where(p => p.ProductKey != null).Select(p => p.ProductKey!).ToListAsync(),
            StringComparer.OrdinalIgnoreCase
        );

        int addedCount = 0;
        int updatedCount = 0;
        int skippedCount = 0;

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            foreach (var item in validItems)
            {
                var key = $"{item.BrandName}_{item.CleanedNum}";
                existingDict.TryGetValue(key, out var existing);
                if (existing == null && existingByCleanNum.TryGetValue(item.CleanedNum, out var matchedByNum))
                {
                    if (string.Equals(matchedByNum.BrandName, item.BrandName, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(item.Original.BrandName))
                    {
                        existing = matchedByNum;
                    }
                }

                // KDV Oranı Çözümleme
                TaxRate? matchedTax = null;
                if (item.Original.TaxRatePercent.HasValue)
                {
                    matchedTax = taxRates.FirstOrDefault(t => Math.Abs(t.TaxRate1 - item.Original.TaxRatePercent.Value) < 0.1m);
                }
                matchedTax ??= defaultTax;

                // Depo ve Raf Çözümleme
                SupplierWarehouse? targetWh = null;
                if (!string.IsNullOrWhiteSpace(item.Original.WarehouseName))
                {
                    targetWh = warehouses.FirstOrDefault(w => string.Equals(w.WarehouseName, item.Original.WarehouseName.Trim(), StringComparison.OrdinalIgnoreCase));
                }
                targetWh ??= defaultWarehouse;

                SupplierWarehouseShelf? targetShelf = null;
                if (targetWh != null && !string.IsNullOrWhiteSpace(item.Original.ShelfName))
                {
                    var shelfName = item.Original.ShelfName.Trim();
                    targetShelf = targetWh.Shelves.FirstOrDefault(s => string.Equals(s.ShelfName, shelfName, StringComparison.OrdinalIgnoreCase));
                    if (targetShelf == null)
                    {
                        targetShelf = new SupplierWarehouseShelf
                        {
                            ShelfName = shelfName,
                            WarehouseId = targetWh.WarehouseId,
                            IsActive = true,
                            CreatedAt = DateTime.Now
                        };
                        _context.SupplierWarehouseShelves.Add(targetShelf);
                        targetWh.Shelves.Add(targetShelf);
                    }
                }

                // Kategori Çözümleme
                Category? matchedCat = null;
                if (!string.IsNullOrWhiteSpace(item.Original.CategoryName))
                {
                    var catName = item.Original.CategoryName.Trim();
                    matchedCat = allCategories.FirstOrDefault(c =>
                        string.Equals(c.CategoryNameTr, catName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(c.CategoryNameEng, catName, StringComparison.OrdinalIgnoreCase));
                }

                int qty = item.Original.QuantityInStock ?? 0;
                decimal price = item.Original.BasePrice ?? 0m;
                string currency = !string.IsNullOrWhiteSpace(item.Original.BaseCurrency) ? item.Original.BaseCurrency.Trim().ToUpper() : "TRY";

                if (existing != null)
                {
                    if (!request.UpdateIfExists)
                    {
                        skippedCount++;
                        continue;
                    }

                    existing.ProductName = item.ProductName;
                    if (item.Original.BasePrice.HasValue)
                    {
                        existing.BasePrice = price;
                    }
                    if (!string.IsNullOrWhiteSpace(item.Original.BaseCurrency))
                    {
                        existing.BaseCurrency = currency;
                    }
                    if (matchedTax != null)
                    {
                        existing.TaxRateId = matchedTax.TaxRateId;
                    }
                    if (!string.IsNullOrWhiteSpace(item.Original.EanNumber))
                    {
                        existing.EanNumber = item.Original.EanNumber.Trim();
                    }
                    if (!string.IsNullOrWhiteSpace(item.Original.Description))
                    {
                        existing.ProDescription = item.Original.Description.Trim();
                    }
                    if (!string.IsNullOrWhiteSpace(item.Original.CloneProductKey))
                    {
                        existing.CloneProductKey = item.Original.CloneProductKey.Trim();
                    }

                    if (qty > 0 && targetWh != null)
                    {
                        var inv = existing.Inventories.FirstOrDefault(i => i.WarehouseId == targetWh.WarehouseId && (targetShelf == null || i.ShelfId == targetShelf.ShelfId));
                        if (inv != null)
                        {
                            inv.StockQuantity = (inv.StockQuantity ?? 0) + qty;
                        }
                        else
                        {
                            inv = new Inventory
                            {
                                ProductKey = existing.ProductKey,
                                WarehouseId = targetWh.WarehouseId,
                                ShelfId = targetShelf?.ShelfId,
                                StockQuantity = qty,
                                ReorderLevel = 5
                            };
                            _context.Inventories.Add(inv);
                            existing.Inventories.Add(inv);
                        }

                        int prevStock = existing.QuantityInStock ?? 0;
                        existing.QuantityInStock = prevStock + qty;

                        _context.StockMovements.Add(new StockMovement
                        {
                            ProductKey = existing.ProductKey,
                            MovementType = "Giriş",
                            Quantity = qty,
                            PreviousStock = prevStock,
                            NewStock = existing.QuantityInStock.Value,
                            MovementDate = DateTime.Now,
                            PaymentMethod = "Cari",
                            Notes = "Excel Toplu Lokal Ürün Güncelleme (Stok Devri)"
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(item.Original.OenNumber))
                    {
                        var cleanOe = item.Original.OenNumber.Replace(" ", "").Replace("-", "").ToUpper().Trim();
                        if (!existing.Oemnumbers.Any(o => o.OemNumber == cleanOe))
                        {
                            var newOe = new Oemnumber
                            {
                                ProductKey = existing.ProductKey,
                                OemNumber = cleanOe,
                                Manufacturer = item.BrandName,
                                ReferenceInfo = "Excel Import"
                            };
                            _context.Oemnumbers.Add(newOe);
                            existing.Oemnumbers.Add(newOe);
                        }
                    }

                    updatedCount++;
                }
                else
                {
                    // Marka ve Tedarikçi Çözümleme
                    var brandClean = item.BrandName;
                    var matchedSup = allSuppliers.FirstOrDefault(s => string.Equals(s.SupplierName, brandClean, StringComparison.OrdinalIgnoreCase));
                    if (matchedSup == null)
                    {
                        int maxSupId = allSuppliers.Any() ? allSuppliers.Max(s => s.SupplierId) : 0;
                        matchedSup = new AllSupplier
                        {
                            SupplierId = maxSupId + 1,
                            SupplierName = brandClean,
                            IsInTdc = false,
                            IsActive = true,
                            CreatedAt = DateTime.Now
                        };
                        _context.AllSuppliers.Add(matchedSup);
                        allSuppliers.Add(matchedSup);
                    }

                    // Benzersiz ProductKey oluşturma
                    var brandPrefix = brandClean.Replace(" ", "_");
                    var targetProductKey = $"{brandPrefix}_{item.CleanedNum}";
                    int suffix = 1;
                    while (usedProductKeys.Contains(targetProductKey))
                    {
                        targetProductKey = $"{brandPrefix}_{item.CleanedNum}_{suffix++}";
                    }
                    usedProductKeys.Add(targetProductKey);

                    var newProduct = new Product
                    {
                        ProductKey = targetProductKey,
                        ProductNumber = item.ProductNumber,
                        CleanedProductNumber = item.CleanedNum,
                        ProductName = item.ProductName,
                        BrandName = brandClean,
                        AllSupplierId = matchedSup?.SupplierId,
                        BasePrice = price,
                        BaseCurrency = currency,
                        TaxRateId = matchedTax?.TaxRateId,
                        CategoryIds = matchedCat?.CategoryId.ToString(),
                        QuantityInStock = qty,
                        IsActive = true,
                        IsInTdc = false, // Lokal ürün!
                        CreatedAt = DateTime.Now,
                        EanNumber = item.Original.EanNumber?.Trim(),
                        ProDescription = item.Original.Description?.Trim(),
                        CloneProductKey = item.Original.CloneProductKey?.Trim()
                    };
                    _context.Products.Add(newProduct);

                    var article = new Article
                    {
                        ProductKey = newProduct.ProductKey,
                        ArticleNumber = newProduct.ProductNumber,
                        ProductTitle = newProduct.ProductName,
                        ProductSubTitle = item.Original.Description,
                        GenericArticleId = matchedCat?.CategoryId,
                        SupplierId = matchedSup?.SupplierId
                    };
                    _context.Articles.Add(article);

                    if (qty > 0 && targetWh != null)
                    {
                        _context.Inventories.Add(new Inventory
                        {
                            ProductKey = newProduct.ProductKey,
                            WarehouseId = targetWh.WarehouseId,
                            ShelfId = targetShelf?.ShelfId,
                            StockQuantity = qty,
                            ReorderLevel = 5
                        });

                        _context.StockMovements.Add(new StockMovement
                        {
                            ProductKey = newProduct.ProductKey,
                            MovementType = "Giriş",
                            Quantity = qty,
                            PreviousStock = 0,
                            NewStock = qty,
                            MovementDate = DateTime.Now,
                            PaymentMethod = "Cari",
                            Notes = "Excel Toplu Lokal Ürün Girişi (Yeni Ürün Devri)"
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(item.Original.OenNumber))
                    {
                        var cleanOe = item.Original.OenNumber.Replace(" ", "").Replace("-", "").ToUpper().Trim();
                        _context.Oemnumbers.Add(new Oemnumber
                        {
                            ProductKey = newProduct.ProductKey,
                            OemNumber = cleanOe,
                            Manufacturer = brandClean,
                            ReferenceInfo = "Excel Import"
                        });
                    }

                    existingDict[key] = newProduct;
                    existingByCleanNum[item.CleanedNum] = newProduct;
                    addedCount++;
                }
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return Json(new
            {
                success = true,
                message = $"Excel aktarımı başarıyla tamamlandı. Toplam {validItems.Count} üründen {addedCount} yeni lokal ürün eklendi, {updatedCount} mevcut ürün güncellendi.",
                totalCount = validItems.Count,
                addedCount = addedCount,
                updatedCount = updatedCount,
                skippedCount = skippedCount
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Excel toplu ürün aktarımında hata oluştu: {Message}", ex.Message);
            return Json(new { success = false, message = "Ürünler aktarılırken hata oluştu: " + ex.Message });
        }
    }

    [HttpGet]
    [Route("StokDetay/{id}")]
    public async Task<IActionResult> StockDetails(string id)
    {
        ViewBag.Vendors = await _context.Customers.Where(c => c.CariType == "Vendor" || c.CariType == "Both").OrderBy(c => c.CompanyName).ToListAsync();
        ViewBag.CashDesks = await _context.CashDesks.Where(d => d.IsActive).OrderBy(d => d.CashDeskName).ToListAsync();

        var product = await _context.Products
            .Include(p => p.AllImages)
            .Include(p => p.Articles)
            .Include(p => p.Oemnumbers)
            .Include(p => p.Inventories)
                .ThenInclude(i => i.Warehouse)
            .Include(p => p.Inventories)
                .ThenInclude(i => i.Shelf)
            .Include(p => p.ProductCriteriaValues)
                .ThenInclude(v => v.CriteriaType)
            .Include(p => p.Manufacturer)
            .Include(p => p.TaxRate)
            .FirstOrDefaultAsync(p => p.ProductKey == id);

        if (product == null)
        {
            var masterProduct = await _context.Products
                .FromSqlRaw("SELECT * FROM dbo.\"Products\"")
                .FirstOrDefaultAsync(p => p.ProductKey == id);

            if (masterProduct != null)
            {
                product = new Product
                {
                    ProductName = masterProduct.ProductName,
                    BrandName = masterProduct.BrandName,
                    ProductNumber = masterProduct.ProductNumber,
                    CleanedProductNumber = masterProduct.CleanedProductNumber ?? (masterProduct.ProductNumber != null ? masterProduct.ProductNumber.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").ToUpper() : null),
                    ProductKey = masterProduct.ProductKey,
                    IsInTdc = masterProduct.IsInTdc,
                    BasePrice = masterProduct.BasePrice,
                    BaseCurrency = masterProduct.BaseCurrency,
                    TaxRateId = masterProduct.TaxRateId,
                    ManufacturerId = masterProduct.ManufacturerId,
                    AllSupplierId = masterProduct.AllSupplierId,
                    QuantityInStock = 0
                };
                _context.Products.Add(product);
                await _context.SaveChangesAsync();

                // Re-fetch with all includes
                product = await _context.Products
                    .Include(p => p.AllImages)
                    .Include(p => p.Articles)
                    .Include(p => p.Oemnumbers)
                    .Include(p => p.Inventories)
                        .ThenInclude(i => i.Warehouse)
                    .Include(p => p.Inventories)
                        .ThenInclude(i => i.Shelf)
                    .Include(p => p.ProductCriteriaValues)
                        .ThenInclude(v => v.CriteriaType)
                    .Include(p => p.Manufacturer)
                    .Include(p => p.TaxRate)
                    .FirstOrDefaultAsync(p => p.ProductKey == id);
            }
        }

        if (product == null) return NotFound();

        // If product has stock but no warehouse inventory records exist, auto-create default warehouse inventory
        if (!product.Inventories.Any() && (product.QuantityInStock ?? 0) > 0)
        {
            var defaultWarehouse = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).FirstOrDefaultAsync();
            var defaultShelf = defaultWarehouse != null 
                ? await _context.SupplierWarehouseShelves.Where(s => s.WarehouseId == defaultWarehouse.WarehouseId && s.IsActive).OrderBy(s => s.Priority1).FirstOrDefaultAsync()
                : null;

            var initialInv = new Inventory
            {
                ProductKey = product.ProductKey,
                WarehouseId = defaultWarehouse?.WarehouseId ?? 1,
                ShelfId = defaultShelf?.ShelfId,
                StockQuantity = product.QuantityInStock.Value,
                ReorderLevel = 5
            };
            _context.Inventories.Add(initialInv);
            await _context.SaveChangesAsync();

            initialInv.Warehouse = defaultWarehouse;
            initialInv.Shelf = defaultShelf;
            product.Inventories.Add(initialInv);
        }

        var article = product.Articles.FirstOrDefault();

        // 1. Resolve & Auto-Heal GenericArticleId
        int? resolvedGenericArticleId = article?.GenericArticleId;
        if (resolvedGenericArticleId == null || resolvedGenericArticleId <= 0 || resolvedGenericArticleId > 100000)
        {
            string titleCandidate = (article?.ProductTitle ?? product.ProductName ?? "").Trim().ToLowerInvariant();
            if (titleCandidate.Contains("yağ filtre") || titleCandidate.Contains("yag filtre")) resolvedGenericArticleId = 7;
            else if (titleCandidate.Contains("hava filtre")) resolvedGenericArticleId = 8;
            else if (titleCandidate.Contains("yakıt filtre") || titleCandidate.Contains("yakit filtre")) resolvedGenericArticleId = 9;
            else if (titleCandidate.Contains("polen") || titleCandidate.Contains("kabin filtre")) resolvedGenericArticleId = 424;
            else if (titleCandidate.Contains("disk")) resolvedGenericArticleId = 101;
            else if (titleCandidate.Contains("balata")) resolvedGenericArticleId = 82;
            else if (titleCandidate.Contains("kampana") || titleCandidate.Contains("pabuç")) resolvedGenericArticleId = 70;
            else if (titleCandidate.Contains("kaliper")) resolvedGenericArticleId = 78;
            else if (titleCandidate.Contains("amortis")) resolvedGenericArticleId = 433;
            else if (titleCandidate.Contains("debriyaj")) resolvedGenericArticleId = 579;
            else if (titleCandidate.Contains("salıncak") || titleCandidate.Contains("salincak")) resolvedGenericArticleId = 273;
            else if (titleCandidate.Contains("rot baş") || titleCandidate.Contains("rot bas")) resolvedGenericArticleId = 914;
            else if (titleCandidate.Contains("rot kol")) resolvedGenericArticleId = 284;
            else if (titleCandidate.Contains("rotil")) resolvedGenericArticleId = 2462;
            else if (titleCandidate.Contains("z-rot") || titleCandidate.Contains("askı rot") || titleCandidate.Contains("aski rot")) resolvedGenericArticleId = 3229;
            else if (titleCandidate.Contains("rulman")) resolvedGenericArticleId = 654;
            else if (titleCandidate.Contains("aks")) resolvedGenericArticleId = 13;
            else if (titleCandidate.Contains("su pompa") || titleCandidate.Contains("devirdaim")) resolvedGenericArticleId = 1260;
            else if (titleCandidate.Contains("termostat")) resolvedGenericArticleId = 316;
            else if (titleCandidate.Contains("buji")) resolvedGenericArticleId = 686;
            else if (titleCandidate.Contains("bobin")) resolvedGenericArticleId = 689;
            else if (!string.IsNullOrEmpty(product.CategoryIds))
            {
                var parts = product.CategoryIds.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0 && int.TryParse(parts[0], out var cId) && cId > 0)
                {
                    resolvedGenericArticleId = cId;
                }
            }

            if (resolvedGenericArticleId.HasValue && article != null)
            {
                article.GenericArticleId = resolvedGenericArticleId.Value;
                try { await _context.SaveChangesAsync(); } catch { }
            }
        }

        // GenericArticles dropdown options (Ensure resolved G-ID is in the list)
        var genericArticlesList = GetCommonGenericArticles();
        if (resolvedGenericArticleId.HasValue && !genericArticlesList.Any(g => g.Id == resolvedGenericArticleId.Value))
        {
            var cat = await _context.Categories.FirstOrDefaultAsync(c => c.CategoryId == resolvedGenericArticleId.Value);
            string gName = cat?.CategoryNameTr ?? article?.ProductTitle ?? product.ProductName ?? $"G-ID {resolvedGenericArticleId.Value}";
            genericArticlesList.Insert(0, new GenericArticleLookup { Id = resolvedGenericArticleId.Value, Name = $"{gName} ({resolvedGenericArticleId.Value})" });
        }

        // 2. Criteria Auto-Healing
        if (!product.ProductCriteriaValues.Any())
        {
            // A. Check clone relations (either master product or clone children)
            List<ProductCriteriaValue>? relatedCrits = null;
            if (!string.IsNullOrEmpty(product.CloneProductKey))
            {
                relatedCrits = await _context.ProductCriteriaValues
                    .Include(v => v.CriteriaType)
                    .Where(v => v.ProductKey == product.CloneProductKey)
                    .ToListAsync();
            }
            if (relatedCrits == null || !relatedCrits.Any())
            {
                var cloneKeys = await _context.Products
                    .Where(p => p.CloneProductKey == product.ProductKey)
                    .Select(p => p.ProductKey)
                    .ToListAsync();
                if (cloneKeys.Any())
                {
                    relatedCrits = await _context.ProductCriteriaValues
                        .Include(v => v.CriteriaType)
                        .Where(v => cloneKeys.Contains(v.ProductKey))
                        .ToListAsync();
                }
            }

            if (relatedCrits != null && relatedCrits.Any())
            {
                foreach (var rc in relatedCrits)
                {
                    var newCrit = new ProductCriteriaValue
                    {
                        ProductKey = product.ProductKey,
                        CriteriaTypeId = rc.CriteriaTypeId,
                        CriteriaValue = rc.CriteriaValue,
                        CriteriaType = rc.CriteriaType
                    };
                    _context.ProductCriteriaValues.Add(newCrit);
                    product.ProductCriteriaValues.Add(newCrit);
                }
                try { await _context.SaveChangesAsync(); } catch { }
            }
            else
            {
                // B. JIT On-Demand RapidAPI Fetch
                try
                {
                    int apiArtId = 0;
                    if (article != null && article.GenericArticleId.HasValue && article.GenericArticleId.Value > 10000)
                    {
                        apiArtId = article.GenericArticleId.Value;
                    }
                    if (apiArtId == 0 && !string.IsNullOrWhiteSpace(product.ProductNumber))
                    {
                        var apiArticles = await _catalogService.SearchArticlesByNumberAsync(product.ProductNumber.Trim());
                        var match = apiArticles?.FirstOrDefault();
                        if (match != null && match.ArticleId > 0)
                        {
                            apiArtId = match.ArticleId;
                        }
                    }

                    if (apiArtId > 0)
                    {
                        var specs = await _catalogService.GetArticleSpecificationsAsync(apiArtId);
                        if (specs != null && specs.Any())
                        {
                            var allTypes = await _context.ProductCriteriaTypes.ToListAsync();
                            foreach (var s in specs.Where(sp => !string.IsNullOrWhiteSpace(sp.CriteriaName) && !string.IsNullOrWhiteSpace(sp.CriteriaValue)))
                            {
                                var type = allTypes.FirstOrDefault(t => string.Equals(t.CriteriaName, s.CriteriaName.Trim(), StringComparison.OrdinalIgnoreCase));
                                if (type == null)
                                {
                                    type = new ProductCriteriaType { CriteriaName = s.CriteriaName.Trim() };
                                    _context.ProductCriteriaTypes.Add(type);
                                    await _context.SaveChangesAsync();
                                    allTypes.Add(type);
                                }

                                if (!product.ProductCriteriaValues.Any(v => v.CriteriaTypeId == type.CriteriaTypeId))
                                {
                                    var newCrit = new ProductCriteriaValue
                                    {
                                        ProductKey = product.ProductKey,
                                        CriteriaTypeId = type.CriteriaTypeId,
                                        CriteriaValue = s.CriteriaValue.Trim(),
                                        CriteriaType = type
                                    };
                                    _context.ProductCriteriaValues.Add(newCrit);
                                    product.ProductCriteriaValues.Add(newCrit);
                                }
                            }
                            await _context.SaveChangesAsync();
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to auto-fetch criteria from RapidAPI for {ProductKey}", product.ProductKey);
                }
            }
        }

        var model = new AdvancedProductViewModel
        {
            ProductKey = product.ProductKey,
            ProductName = product.ProductName,
            ProductNumber = product.ProductNumber ?? "",
            BrandName = product.BrandName,
            BasePrice = product.BasePrice,
            BaseCurrency = product.BaseCurrency,
            TaxRateId = product.TaxRateId,
            CategoryId = string.IsNullOrEmpty(product.CategoryIds) ? null : int.TryParse(product.CategoryIds.Split(',')[0], out var cid) ? cid : (int?)null,
            ManufacturerId = product.ManufacturerId,
            AllSupplierId = product.AllSupplierId,
            QuantityInStock = product.QuantityInStock ?? 0,
            IsInTdc = product.IsInTdc,
            CloneProductKey = product.CloneProductKey,
            
            ArticleId = article?.ArticleId ?? 0,
            GenericArticleId = resolvedGenericArticleId,
            ProductTitle = article?.ProductTitle ?? product.ProductName,
            ProductSubTitle = article?.ProductSubTitle,

            OEReferences = product.Oemnumbers.Select(o => new OEReferenceItem 
            { 
                ManufacturerName = o.Manufacturer ?? "", 
                OENumber = o.OemNumber ?? "" 
            }).ToList(),

            Criteria = product.ProductCriteriaValues.Select(v => new ProductCriteriaItem
            {
                CriteriaTypeId = v.CriteriaTypeId,
                CriteriaName = v.CriteriaType != null ? v.CriteriaType.CriteriaName : "",
                Value = v.CriteriaValue
            }).ToList(),

            StockLocations = product.Inventories.Select(i => new ProductInventoryLocationItem
            {
                InventoryId = i.InventoryId,
                WarehouseId = i.WarehouseId ?? 0,
                WarehouseName = i.Warehouse?.WarehouseName,
                ShelfId = i.ShelfId ?? 0,
                ShelfName = i.Shelf?.ShelfName,
                StockQuantity = i.StockQuantity ?? 0,
                ReorderLevel = i.ReorderLevel ?? 0
            }).ToList(),

            Manufacturers = await _context.Manufacturers.ToListAsync(),
            Categories = await _context.Categories.ToListAsync(),
            TaxRates = await _context.TaxRates.ToListAsync(),
            AllSuppliers = await _context.AllSuppliers.OrderBy(s => s.SupplierName).ToListAsync(),
            GenericArticles = genericArticlesList,
            AvailableCriteriaTypes = await _context.ProductCriteriaTypes.OrderBy(t => t.CriteriaName).ToListAsync(),
            AvailableWarehouses = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).ToListAsync(),
            AvailableShelves = await _context.SupplierWarehouseShelves.Where(s => s.IsActive).OrderBy(s => s.ShelfName).ToListAsync(),
            ImageUrl = (product.AllImages?.OrderBy(i => i.DisplayOrder).Select(i => i.ImageUrl).FirstOrDefault(u => !string.IsNullOrEmpty(u)))
                       ?? (!string.IsNullOrEmpty(product.CloneProductKey) 
                           ? await _context.AllImages.Where(img => img.ProductKey == product.CloneProductKey).OrderBy(img => img.DisplayOrder).Select(img => img.ImageUrl).FirstOrDefaultAsync() 
                           : null) 
                       ?? "/images/no-image.png",
            Images = (product.AllImages?.OrderBy(i => i.DisplayOrder).Select(i => i.ImageUrl).Where(u => !string.IsNullOrEmpty(u)).ToList() ?? new List<string>())
        };

        // 2. Tab 2: Stock Movements
        var stockMovements = await _context.StockMovements
            .Include(m => m.Supplier)
            .Where(m => m.ProductKey == id)
            .OrderByDescending(m => m.MovementDate)
            .ToListAsync();
        ViewBag.StockMovements = stockMovements;

        // Exchange rates for conversion
        var exchangeRates = await _context.ExchangeRates.ToDictionaryAsync(r => r.CurrencyCode.ToUpper(), r => r.RateValue);
        decimal ConvertToTRY(decimal amount, string? currency, decimal? customRate)
        {
            if (string.IsNullOrEmpty(currency) || currency.ToUpper() == "TRY" || currency.ToUpper() == "TL") return amount;
            if (customRate.HasValue && customRate.Value > 0) return amount * customRate.Value;
            if (exchangeRates.TryGetValue(currency.ToUpper(), out var rate) && rate > 0) return amount * rate;
            if (currency.ToUpper() == "EUR") return amount * 37.0m;
            if (currency.ToUpper() == "USD") return amount * 34.0m;
            return amount;
        }

        var incomingList = stockMovements
            .Where(m => (m.MovementType == "Giriş" || m.MovementType == "SatınAlma" || m.MovementType == "Devir") && (m.UnitCost ?? 0) > 0 && (m.Quantity ?? 0) > 0)
            .ToList();

        var costAnalysis = new ProductCostAnalysis
        {
            BaseCurrency = string.IsNullOrEmpty(product.BaseCurrency) ? "TRY" : product.BaseCurrency.ToUpper(),
            TotalStockQuantity = model.StockLocations.Any() ? model.StockLocations.Sum(l => l.StockQuantity) : (product.QuantityInStock ?? 0),
            TotalPurchaseCount = incomingList.Count,
            TotalPurchasedQuantity = incomingList.Sum(m => m.Quantity ?? 0)
        };

        if (incomingList.Any())
        {
            decimal totalCostTRY = incomingList.Sum(m => (m.Quantity ?? 0) * ConvertToTRY(m.UnitCost ?? 0, m.Currency, m.ExchangeRate));
            int totalQty = incomingList.Sum(m => m.Quantity ?? 0);
            costAnalysis.AverageCostTRY = totalQty > 0 ? (totalCostTRY / totalQty) : 0;

            if (costAnalysis.BaseCurrency == "TRY" || costAnalysis.BaseCurrency == "TL")
            {
                costAnalysis.AverageCostCurrency = costAnalysis.AverageCostTRY;
            }
            else if (exchangeRates.TryGetValue(costAnalysis.BaseCurrency, out var baseRate) && baseRate > 0)
            {
                costAnalysis.AverageCostCurrency = costAnalysis.AverageCostTRY / baseRate;
            }
            else
            {
                costAnalysis.AverageCostCurrency = costAnalysis.AverageCostTRY;
            }

            var lastPurchase = incomingList.OrderByDescending(m => m.MovementDate).FirstOrDefault();
            if (lastPurchase != null)
            {
                costAnalysis.LastPurchaseCost = lastPurchase.UnitCost;
                costAnalysis.LastPurchaseCurrency = lastPurchase.Currency ?? "TRY";
                costAnalysis.LastPurchaseCostTRY = ConvertToTRY(lastPurchase.UnitCost ?? 0, lastPurchase.Currency, lastPurchase.ExchangeRate);
                costAnalysis.LastPurchaseDate = lastPurchase.MovementDate;
                costAnalysis.LastSupplierName = lastPurchase.Supplier?.SupplierName ?? "Tedarikçi";
            }

            costAnalysis.MinCostTRY = incomingList.Min(m => ConvertToTRY(m.UnitCost ?? 0, m.Currency, m.ExchangeRate));
            costAnalysis.MaxCostTRY = incomingList.Max(m => ConvertToTRY(m.UnitCost ?? 0, m.Currency, m.ExchangeRate));
            costAnalysis.TotalInventoryValueTRY = costAnalysis.TotalStockQuantity * costAnalysis.AverageCostTRY;

            costAnalysis.BasePriceTRY = ConvertToTRY(product.BasePrice ?? 0, product.BaseCurrency, null);
            if (costAnalysis.BasePriceTRY > 0 && costAnalysis.AverageCostTRY > 0)
            {
                costAnalysis.ProfitAmountTRY = costAnalysis.BasePriceTRY - costAnalysis.AverageCostTRY;
                costAnalysis.ProfitMarginPercent = (costAnalysis.ProfitAmountTRY / costAnalysis.BasePriceTRY) * 100m;
            }
        }

        model.CostAnalysis = costAnalysis;

        // 4. Tab 4: Group Pricings
        ViewBag.GroupPricings = await _context.CustomerGroupPricings
            .Include(gp => gp.Group)
            .Where(gp => gp.ProductKey == id)
            .ToListAsync();
        ViewBag.CustomerGroups = await _context.CustomerGroups.ToListAsync();

        // 5. Tab 5: Customer Orders
        ViewBag.CustomerOrders = await _context.OrderItems
            .Include(oi => oi.Order)
                .ThenInclude(o => o.User)
                    .ThenInclude(u => u.Customer)
            .Where(oi => oi.ProductKey == id)
            .OrderByDescending(oi => oi.Order.OrderDate)
            .ToListAsync();

        // 6. Tab 6: Purchase Orders
        ViewBag.PurchaseOrders = await _context.PurchaseOrderItems
            .Include(pi => pi.PurchaseOrder)
                .ThenInclude(po => po.Supplier)
            .Where(pi => pi.ProductKey == id)
            .OrderByDescending(pi => pi.PurchaseOrder.OrderDate)
            .ToListAsync();

        return View(model);
    }

    [HttpGet]
    [Route("GelismişUrunDuzenle/{id}")]
    public IActionResult EditAdvancedProduct(string id)
    {
        return RedirectToAction("StockDetails", new { id = id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("GelismişUrunDuzenle/{id}")]
    public async Task<IActionResult> EditAdvancedProduct(AdvancedProductViewModel model)
    {
        var templateKeys = ModelState.Keys.Where(k => k.Contains("INDEX")).ToList();
        foreach (var k in templateKeys)
        {
            ModelState.Remove(k);
        }

        if (model.OEReferences != null)
        {
            model.OEReferences = model.OEReferences
                .Where(o => !o.IsDeleted && (!string.IsNullOrWhiteSpace(o.OENumber) || !string.IsNullOrWhiteSpace(o.ManufacturerName)))
                .ToList();
        }

        if (model.Criteria != null)
        {
            model.Criteria = model.Criteria
                .Where(c => !c.IsDeleted && !string.IsNullOrWhiteSpace(c.Value))
                .ToList();
        }

        if (model.StockLocations != null)
        {
            model.StockLocations = model.StockLocations
                .Where(l => !l.IsDeleted && l.WarehouseId > 0)
                .ToList();
        }

        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var product = await _context.Products
                    .Include(p => p.Articles)
                    .Include(p => p.Oemnumbers)
                    .Include(p => p.Inventories)
                    .Include(p => p.ProductCriteriaValues)
                    .FirstOrDefaultAsync(p => p.ProductKey == model.ProductKey);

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
                            CleanedProductNumber = masterProduct.CleanedProductNumber ?? (masterProduct.ProductNumber != null ? masterProduct.ProductNumber.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").ToUpper() : null),
                            QuantityInStock = 0
                        };
                        _context.Products.Add(product);
                        await _context.SaveChangesAsync();

                        // Re-fetch with includes
                        product = await _context.Products
                            .Include(p => p.Articles)
                            .Include(p => p.Oemnumbers)
                            .Include(p => p.Inventories)
                            .Include(p => p.ProductCriteriaValues)
                            .FirstOrDefaultAsync(p => p.ProductKey == model.ProductKey);
                    }
                }

                if (product == null) return NotFound();

                // 1. Update Product
                product.ProductName = model.ProductName;
                product.BasePrice = model.BasePrice;
                product.BaseCurrency = model.BaseCurrency;
                product.TaxRateId = model.TaxRateId;
                product.CategoryIds = model.CategoryId.HasValue ? await GetCategoryAncestorChainAsync(model.CategoryId.Value) : null;

                // TecDoc ürünlerinde katalog kimliği (parça no, marka, üretici) kilitlidir; sadece lokal ürünlerde değiştirilebilir
                if (!product.IsInTdc || !model.IsInTdc || !string.IsNullOrEmpty(model.CloneProductKey))
                {
                    var cleanNum = model.ProductNumber.Replace(" ", "").Replace("-", "").ToUpper();
                    product.ProductNumber = cleanNum;
                    product.CleanedProductNumber = cleanNum;
                    product.BrandName = model.BrandName;
                    product.AllSupplierId = model.AllSupplierId;
                    product.ManufacturerId = model.ManufacturerId;
                    if (string.IsNullOrEmpty(product.ProductKey))
                    {
                        product.ProductKey = !string.IsNullOrEmpty(model.ProductKey) ? model.ProductKey : $"{model.ManufacturerId}-{cleanNum}-{model.GenericArticleId}";
                    }
                    product.CloneProductKey = model.CloneProductKey;
                    product.IsInTdc = false; // Lokal ürün olarak işaretle
                }
                else
                {
                    // TecDoc ürünü koruması
                    product.IsInTdc = true;
                }

                // 2. Update Article
                var article = product.Articles.FirstOrDefault();
                if (article != null)
                {
                    if (!product.IsInTdc)
                    {
                        article.ArticleNumber = model.ProductNumber;
                    }
                    if (model.GenericArticleId.HasValue && model.GenericArticleId.Value > 0)
                    {
                        article.GenericArticleId = model.GenericArticleId;
                    }
                    article.ProductTitle = model.ProductTitle;
                    article.ProductSubTitle = model.ProductSubTitle;
                }

                // 2.5 Update Inventory Locations
                var existingInventories = await _context.Inventories
                    .Where(i => i.ProductKey == product.ProductKey)
                    .ToListAsync();

                int totalQuantity = 0;
                if (model.StockLocations != null)
                {
                    foreach (var loc in model.StockLocations)
                    {
                        if (loc.IsDeleted)
                        {
                            if (loc.InventoryId > 0)
                            {
                                var toRemove = existingInventories.FirstOrDefault(i => i.InventoryId == loc.InventoryId);
                                if (toRemove != null)
                                {
                                    _context.Inventories.Remove(toRemove);
                                }
                            }
                        }
                        else
                        {
                            if (loc.InventoryId > 0)
                            {
                                var existing = existingInventories.FirstOrDefault(i => i.InventoryId == loc.InventoryId);
                                if (existing != null)
                                {
                                    existing.WarehouseId = loc.WarehouseId;
                                    existing.ShelfId = loc.ShelfId;
                                    existing.StockQuantity = loc.StockQuantity;
                                    existing.ReorderLevel = loc.ReorderLevel;
                                    _context.Entry(existing).State = EntityState.Modified;
                                    totalQuantity += loc.StockQuantity;
                                }
                            }
                            else
                            {
                                var newInv = new Inventory
                                {
                                    ProductKey = product.ProductKey,
                                    WarehouseId = loc.WarehouseId,
                                    ShelfId = loc.ShelfId,
                                    StockQuantity = loc.StockQuantity,
                                    ReorderLevel = loc.ReorderLevel
                                };
                                _context.Inventories.Add(newInv);
                                totalQuantity += loc.StockQuantity;
                            }
                        }
                    }
                }
                int previousStock = product.QuantityInStock ?? 0;
                product.QuantityInStock = totalQuantity;
                await _context.SaveChangesAsync(); // Save to get database tracking updated

                // Stok Giriş Hareketi ve Finansal Entegrasyon
                int stockDifference = totalQuantity - previousStock;
                if (stockDifference > 0)
                {
                    var movement = new StockMovement
                    {
                        ProductKey = product.ProductKey,
                        MovementType = "Giriş",
                        Quantity = stockDifference,
                        PreviousStock = previousStock,
                        NewStock = totalQuantity,
                        MovementDate = DateTime.Now,
                        PaymentMethod = model.StockEntryType == "SatınAlma" ? model.PaymentMethod : "Cari",
                        Notes = model.StockEntryType == "SatınAlma" ? "Satın Alma Yoluyla Stok Artışı (Düzenle)" : "Devir/Depo Mevcudu Artışı (Düzenle)"
                    };

                    if (model.StockEntryType == "SatınAlma" && model.SelectedVendorId.HasValue)
                    {
                        var vendorId = model.SelectedVendorId.Value;
                        // Satıcı ve Tedarikçi (Supplier) eşleştirme
                        var supplierExists = await _context.Suppliers.AnyAsync(s => s.SupplierId == vendorId);
                        if (!supplierExists)
                        {
                            var vendorObj = await _context.Customers.FindAsync(vendorId);
                            if (vendorObj != null)
                            {
                                var newSup = new Supplier
                                {
                                    SupplierId = vendorObj.CustomerId,
                                    SupplierName = vendorObj.CompanyName,
                                    TaxNumber = vendorObj.TaxNumber,
                                    Phone = vendorObj.Phone,
                                    ContactEmail = vendorObj.Email
                                };
                                _context.Suppliers.Add(newSup);
                                await _context.SaveChangesAsync();
                            }
                        }

                        movement.SupplierId = vendorId;
                        movement.UnitCost = model.PurchaseUnitCost ?? 0;
                        movement.Currency = model.PurchaseCurrency;

                        // Tutar Hesaplama
                        decimal totalCost = stockDifference * (model.PurchaseUnitCost ?? 0);

                        // A. Cari Hareket
                        var cariTx = new AccountTransaction
                        {
                            TransactionType = "Credit", // Tedarikçi alacaklı
                            Amount = totalCost,
                            Currency = model.PurchaseCurrency,
                            Description = $"Stok Alımı (Düzenle): {product.ProductName} ({stockDifference} adet)",
                            TransactionDate = DateTime.Now
                        };
                        var vendorDetails = await _context.Customers.FindAsync(vendorId);
                        if (vendorDetails != null)
                        {
                            cariTx.Description = $"[Satıcı: {vendorDetails.CompanyName}] {cariTx.Description}";
                        }
                        _context.AccountTransactions.Add(cariTx);

                        // B. Kasa Hareketi (Nakit)
                        if (model.PaymentMethod == "Nakit" && model.CashDeskId.HasValue)
                        {
                            var desk = await _context.CashDesks.FindAsync(model.CashDeskId.Value);
                            if (desk != null)
                            {
                                var cashTx = new CashTransaction
                                {
                                    CashDeskId = desk.CashDeskId,
                                    TransactionType = "Out", // Kasadan para çıkışı
                                    Amount = totalCost,
                                    Description = $"Stok Giriş Ödemesi: {product.ProductName} ({stockDifference} adet, Satıcı: {vendorDetails?.CompanyName})",
                                    TransactionDate = DateTime.Now,
                                    ReferenceType = "StockMovement"
                                };
                                _context.CashTransactions.Add(cashTx);
                                desk.CurrentBalance -= totalCost;
                            }
                        }
                    }

                    _context.StockMovements.Add(movement);
                    await _context.SaveChangesAsync();

                    // Cari ve Kasa hareketlerine StockMovementId bağla
                    var lastCari = await _context.AccountTransactions.OrderByDescending(t => t.TransactionId).FirstOrDefaultAsync(t => t.TransactionDate >= movement.MovementDate.Value.AddSeconds(-5));
                    if (lastCari != null && lastCari.StockMovementId == null)
                    {
                        lastCari.StockMovementId = movement.MovementId;
                    }
                    var lastCash = await _context.CashTransactions.OrderByDescending(t => t.TransactionId).FirstOrDefaultAsync(t => t.TransactionDate >= movement.MovementDate.Value.AddSeconds(-5));
                    if (lastCash != null && lastCash.StockMovementId == null)
                    {
                        lastCash.StockMovementId = movement.MovementId;
                    }
                }

                // 3. Update OE Numbers
                _context.Oemnumbers.RemoveRange(product.Oemnumbers);
                if (model.OEReferences != null)
                {
                    foreach (var oe in model.OEReferences.Where(o => !o.IsDeleted && !string.IsNullOrEmpty(o.OENumber)))
                    {
                        _context.Oemnumbers.Add(new Oemnumber
                        {
                            ProductKey = product.ProductKey,
                            OemNumber = oe.OENumber.Replace(" ", "").Replace("-", "").ToUpper(),
                            Manufacturer = oe.ManufacturerName,
                            ReferenceInfo = "Manual Update"
                        });
                    }
                }

                // 4. Update Technical Criteria
                _context.ProductCriteriaValues.RemoveRange(product.ProductCriteriaValues);
                if (model.Criteria != null)
                {
                    foreach (var crit in model.Criteria.Where(c => !c.IsDeleted && !string.IsNullOrEmpty(c.Value)))
                    {
                        _context.ProductCriteriaValues.Add(new ProductCriteriaValue
                        {
                            ProductKey = product.ProductKey,
                            CriteriaTypeId = crit.CriteriaTypeId,
                            CriteriaValue = crit.Value
                        });
                    }
                }

                // 5. Save Uploaded Product Image if provided
                if (model.UploadedImage != null && model.UploadedImage.Length > 0)
                {
                    var webRoot = _webHostEnvironment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                    var uploadsFolder = Path.Combine(webRoot, "uploads", "products");
                    if (!Directory.Exists(uploadsFolder))
                    {
                        Directory.CreateDirectory(uploadsFolder);
                    }

                    var ext = Path.GetExtension(model.UploadedImage.FileName).ToLowerInvariant();
                    var allowedExts = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                    if (allowedExts.Contains(ext))
                    {
                        var safeKey = (product.ProductKey ?? "prod").Replace(" ", "_").Replace("/", "_").Replace("\\", "_");
                        var fileName = $"{safeKey}_{DateTime.Now.Ticks}{ext}";
                        var filePath = Path.Combine(uploadsFolder, fileName);
                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await model.UploadedImage.CopyToAsync(stream);
                        }

                        // Demote older images
                        var existingImgs = await _context.AllImages.Where(i => i.ProductKey == product.ProductKey).ToListAsync();
                        foreach (var img in existingImgs)
                        {
                            img.IsPrimary = false;
                        }

                        var newImg = new AllImage
                        {
                            ProductKey = product.ProductKey,
                            ImageUrl = $"/uploads/products/{fileName}",
                            IsPrimary = true,
                            DisplayOrder = 1,
                            MediaType = ext.TrimStart('.').ToUpper()
                        };
                        _context.AllImages.Add(newImg);
                    }
                }

                await _context.SaveChangesAsync();

                // Sync Global Clone Mappings
                if (!product.IsInTdc && !string.IsNullOrEmpty(product.CloneProductKey) && !string.IsNullOrEmpty(product.BrandName))
                {
                    var cleanNum = product.ProductNumber.Replace(" ", "").Replace("-", "").ToUpper();
                    var existingMapping = await _context.GlobalCloneMappings.AnyAsync(m => 
                        m.LocalBrand.ToUpper() == product.BrandName.ToUpper() && 
                        m.LocalPartNumber.Replace(" ", "").Replace("-", "").ToUpper() == cleanNum);
                        
                    if (!existingMapping)
                    {
                        var mapping = new GlobalCloneMapping
                        {
                            LocalBrand = product.BrandName,
                            LocalPartNumber = product.ProductNumber,
                            MasterProductKey = product.CloneProductKey,
                            MappedAt = DateTime.UtcNow
                        };
                        _context.GlobalCloneMappings.Add(mapping);
                        await _context.SaveChangesAsync();
                    }
                }

                await transaction.CommitAsync();
                return RedirectToAction("StockDetails", new { id = product.ProductKey });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Güncelleme sırasında hata oluştu: " + ex.Message);
            }
        }

        ViewBag.Vendors = await _context.Customers.Where(c => c.CariType == "Vendor" || c.CariType == "Both").OrderBy(c => c.CompanyName).ToListAsync();
        ViewBag.CashDesks = await _context.CashDesks.Where(d => d.IsActive).OrderBy(d => d.CashDeskName).ToListAsync();

        model.Manufacturers = await _context.Manufacturers.ToListAsync();
        model.Categories = await _context.Categories.ToListAsync();
        model.TaxRates = await _context.TaxRates.ToListAsync();
        model.AllSuppliers = await _context.AllSuppliers.OrderBy(s => s.SupplierName).ToListAsync();
        model.GenericArticles = GetCommonGenericArticles();
        model.AvailableCriteriaTypes = await _context.ProductCriteriaTypes.OrderBy(t => t.CriteriaName).ToListAsync();
        model.AvailableWarehouses = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).ToListAsync();
        model.AvailableShelves = await _context.SupplierWarehouseShelves.Where(s => s.IsActive).OrderBy(s => s.ShelfName).ToListAsync();

        // Unification for multi-tab views on error
        ViewBag.StockMovements = await _context.StockMovements
            .Include(m => m.Supplier)
            .Where(m => m.ProductKey == model.ProductKey)
            .OrderByDescending(m => m.MovementDate)
            .ToListAsync();

        ViewBag.GroupPricings = await _context.CustomerGroupPricings
            .Include(gp => gp.Group)
            .Where(gp => gp.ProductKey == model.ProductKey)
            .ToListAsync();
        ViewBag.CustomerGroups = await _context.CustomerGroups.ToListAsync();

        ViewBag.CustomerOrders = await _context.OrderItems
            .Include(oi => oi.Order)
                .ThenInclude(o => o.User)
                    .ThenInclude(u => u.Customer)
            .Where(oi => oi.ProductKey == model.ProductKey)
            .OrderByDescending(oi => oi.Order.OrderDate)
            .ToListAsync();

        ViewBag.PurchaseOrders = await _context.PurchaseOrderItems
            .Include(pi => pi.PurchaseOrder)
                .ThenInclude(po => po.Supplier)
            .Where(pi => pi.ProductKey == model.ProductKey)
            .OrderByDescending(pi => pi.PurchaseOrder.OrderDate)
            .ToListAsync();

        return View("StockDetails", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("UrunSil/{id}")]
    public async Task<IActionResult> DeleteProduct(string id, [FromQuery] bool? hardDelete = false)
    {
        bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                     Request.Headers["Accept"].ToString().Contains("application/json");

        var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == id);

        if (product == null)
        {
            if (isAjax) return Json(new { success = false, message = "Ürün bulunamadı veya daha önce silinmiş." });
            TempData["Error"] = "Ürün bulunamadı.";
            return RedirectToAction("Products");
        }

        // GÜVENLİK ENGELİ: Global sistem kataloğuna ait ürünler silinemez / pasifleştirilemez!
        if (product.IsInTdc)
        {
            var msg = "Güvenlik Engeli: Global sistem kataloğuna ait ürünler üzerinde bu işlem yapılamaz! Yalnızca lokal eklenmiş ürünler yönetilebilir.";
            if (isAjax) return Json(new { success = false, message = msg });
            TempData["Error"] = msg;
            return RedirectToAction("Products");
        }

        // 1. İLERİKİ KONTROL MEKANİZMASI: Eğer açıkça kalıcı silme (hard delete) talep edilmişse:
        if (hardDelete == true)
        {
            var hasOrders = await _context.OrderItems.AnyAsync(oi => oi.ProductKey == id);
            if (hasOrders)
            {
                var msg = $"'{product.ProductName}' adlı lokal ürüne ait müşteri sipariş kayıtları bulunmaktadır. Sipariş görmüş ürünler kalıcı silinemez; lütfen pasif durumda bırakınız.";
                if (isAjax) return Json(new { success = false, message = msg });
                TempData["Error"] = msg;
                return RedirectToAction("Products");
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM dbo.""Inventory"" WHERE product_key = {0};
                    DELETE FROM dbo.""StockMovements"" WHERE product_key = {0} OR productkey = {0};
                    DELETE FROM dbo.""ProductCriteriaValues"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""AllImages"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""Articles"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""OEMNumbers"" WHERE product_key = {0};
                    DELETE FROM dbo.""ProductVehicleCompat"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""CartItems"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""PriceHistory"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""ProductReviews"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""CustomerGroupPricing"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""PurchaseOrderItems"" WHERE ""ProductKey"" = {0} OR product_key = {0};
                    DELETE FROM dbo.""ProductAnalogues"" WHERE ""SourceProductKey"" = {0} OR ""TargetProductKey"" = {0};
                    DELETE FROM dbo.""GlobalCloneMappings"" WHERE ""MasterProductKey"" = {0};
                    DELETE FROM dbo.""Products"" WHERE product_key = {0};
                ", id);

                await transaction.CommitAsync();

                var hMsg = $"'{product.ProductName}' adlı lokal ürün kalıcı olarak sistemden temizlendi.";
                if (isAjax) return Json(new { success = true, isHardDeleted = true, message = hMsg });
                TempData["Success"] = hMsg;
                return RedirectToAction("Products");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                var errMsg = "Kalıcı silme işlemi başarısız: " + ex.Message;
                if (isAjax) return Json(new { success = false, message = errMsg });
                TempData["Error"] = errMsg;
                return RedirectToAction("Products");
            }
        }

        // 2. STANDART İŞ MANTIĞI: Lokal katalog havuzunu ve diğer kiracıların erişimini korumak için PASİFLEŞTİRME / AKTİFLEŞTİRME (Soft-Delete Toggle)
        try
        {
            bool currentActive = product.IsActive ?? true;
            bool newActiveState = !currentActive;

            product.IsActive = newActiveState;
            product.Status = newActiveState ? "Active" : "Passive";
            product.IsDeleted = !newActiveState;

            await _context.SaveChangesAsync();

            var stateText = newActiveState ? "aktif duruma getirildi" : "pasife alındı";
            var successMsg = $"'{product.ProductName}' adlı lokal ürün başarıyla {stateText}.";

            if (isAjax)
            {
                return Json(new { 
                    success = true, 
                    isActive = newActiveState, 
                    statusText = newActiveState ? "Aktif" : "Pasif",
                    message = successMsg 
                });
            }

            TempData["Success"] = successMsg;
            return RedirectToAction("Products");
        }
        catch (Exception ex)
        {
            var errMsg = "Durum güncelleme işlemi başarısız: " + ex.Message;
            if (isAjax) return Json(new { success = false, message = errMsg });
            TempData["Error"] = errMsg;
            return RedirectToAction("Products");
        }
    }

    private List<GenericArticleLookup> GetCommonGenericArticles()
    {
        // Standart TecDoc G-ID'leri ve yaygın parça grupları
        return new List<GenericArticleLookup>
        {
            new() { Id = 7, Name = "Yağ Filtresi (Oil Filter)" },
            new() { Id = 8, Name = "Hava Filtresi (Air Filter)" },
            new() { Id = 9, Name = "Yakıt Filtresi (Fuel Filter)" },
            new() { Id = 424, Name = "Polen / Kabin Filtresi (Cabin Filter)" },
            new() { Id = 101, Name = "Fren Diski (Brake Disc)" },
            new() { Id = 82, Name = "Fren Balatası (Brake Pad Set)" },
            new() { Id = 70, Name = "Fren Pabucu / Kampana Balatası (Brake Shoe)" },
            new() { Id = 78, Name = "Fren Kaliperi (Brake Caliper)" },
            new() { Id = 433, Name = "Amortisör (Shock Absorber)" },
            new() { Id = 188, Name = "Helezon Yay (Suspension Spring)" },
            new() { Id = 273, Name = "Salıncak / Süspansiyon Kolu (Control Arm)" },
            new() { Id = 914, Name = "Rot Başı (Tie Rod End)" },
            new() { Id = 284, Name = "Rot Kolu (Tie Rod)" },
            new() { Id = 2462, Name = "Rotil (Ball Joint)" },
            new() { Id = 3229, Name = "Z-Rot / Askı Rotu (Anti-roll Bar Link)" },
            new() { Id = 654, Name = "Tekerlek Rulmanı (Wheel Bearing)" },
            new() { Id = 13, Name = "Aks / Tahrik Mili (Drive Shaft)" },
            new() { Id = 579, Name = "Debriyaj Seti (Clutch Kit)" },
            new() { Id = 577, Name = "Volan (Flywheel)" },
            new() { Id = 306, Name = "Triger Kayışı (Timing Belt)" },
            new() { Id = 307, Name = "Triger Seti (Timing Belt Kit)" },
            new() { Id = 305, Name = "V-Kayışı / Kanallı Kayış (V-Ribbed Belt)" },
            new() { Id = 310, Name = "Gergi Rulmanı (Belt Tensioner)" },
            new() { Id = 1260, Name = "Su Pompası / Devirdaim (Water Pump)" },
            new() { Id = 316, Name = "Termostat (Thermostat)" },
            new() { Id = 470, Name = "Radyatör (Radiator)" },
            new() { Id = 686, Name = "Buji (Spark Plug)" },
            new() { Id = 243, Name = "Kızdırma Bujisi (Glow Plug)" },
            new() { Id = 689, Name = "Ateşleme Bobini (Ignition Coil)" },
            new() { Id = 4, Name = "Alternatör / Şarj Dinamosu (Alternator)" },
            new() { Id = 2, Name = "Marş Motoru (Starter)" }
        };
    }

    // --- Vehicle Compatibility (Araç Uyumluluğu / Linkage) ---

    [HttpGet]
    [Route("AracUyumluluk/{productKey}")]
    public async Task<IActionResult> VehicleCompatibility(string productKey)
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
                    CleanedProductNumber = masterProduct.CleanedProductNumber ?? (masterProduct.ProductNumber != null ? masterProduct.ProductNumber.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").ToUpper() : null),
                    QuantityInStock = 0
                };
                _context.Products.Add(product);
                await _context.SaveChangesAsync();
            }
        }

        if (product == null) return NotFound();

        var targetProductKeys = new List<string> { productKey };
        if (!string.IsNullOrEmpty(product.CloneProductKey) && !targetProductKeys.Contains(product.CloneProductKey))
        {
            targetProductKeys.Add(product.CloneProductKey);
        }

        var compats = await _context.ProductVehicleCompats
            .Include(c => c.Manufacturer)
            .Include(c => c.Model)
            .Include(c => c.Vehicle)
            .Where(c => targetProductKeys.Contains(c.ProductKey))
            .Select(c => new CompatibilityItemDTO
            {
                CompatId = c.CompatId,
                BrandName = c.Manufacturer.CompanyName ?? "",
                ModelName = c.Model.ModelName ?? "",
                EngineName = c.Vehicle.EShortName ?? ""
            })
            .ToListAsync();

        var model = new VehicleCompatibilityViewModel
        {
            ProductKey = productKey,
            ProductName = product.ProductName,
            ProductNumber = product.ProductNumber,
            CurrentCompatibilities = compats,
            Manufacturers = await _context.Manufacturers.OrderBy(b => b.CompanyName).ToListAsync()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("AracUyumlulukEkle")]
    public async Task<IActionResult> AddCompatibility(VehicleCompatibilityViewModel model)
    {
        // 1. Markanın tüm modellerini/motorlarını mı ekleyecek?
        // 2. Modellerin tüm motorlarını mı ekleyecek?
        // 3. Sadece seçili motorları mı ekleyecek?

        var vehiclesToAdd = new List<Vehicle>();

        if (model.SelectedEngineIds != null && model.SelectedEngineIds.Any())
        {
            // Spesifik araçlar seçilmiş
            vehiclesToAdd = await _context.Vehicles.Where(v => model.SelectedEngineIds.Contains(v.VehicleId)).ToListAsync();
        }
        else if (model.SelectedModelIds != null && model.SelectedModelIds.Any())
        {
            // Seçili modellerin TÜM araçları
            vehiclesToAdd = await _context.Vehicles
                .Where(v => v.ModelId.HasValue && model.SelectedModelIds.Contains(v.ModelId.Value))
                .ToListAsync();
        }
        else if (model.SelectedManufacturerId > 0)
        {
            // Seçili üreticinin TÜM model ve araçları
            vehiclesToAdd = await _context.Vehicles
                .Where(v => v.ManufacturerId == model.SelectedManufacturerId)
                .ToListAsync();
        }

        if (vehiclesToAdd.Any())
        {
            foreach (var vehicle in vehiclesToAdd)
            {
                // Mükerrer kayıt kontrolü
                bool exists = await _context.ProductVehicleCompats.AnyAsync(c => 
                    c.ProductKey == model.ProductKey && c.VehicleId == vehicle.VehicleId);

                if (!exists)
                {
                    _context.ProductVehicleCompats.Add(new ProductVehicleCompat
                    {
                        ProductKey = model.ProductKey,
                        ManufacturerId = vehicle.ManufacturerId,
                        ModelId = vehicle.ModelId,
                        VehicleId = vehicle.VehicleId
                    });
                }
            }
            await _context.SaveChangesAsync();
            TempData["Success"] = $"{vehiclesToAdd.Count} adet araç uyumluluğu başarıyla eklendi.";
        }

        return RedirectToAction("VehicleCompatibility", new { productKey = model.ProductKey });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("AracUyumlulukSil/{id}")]
    public async Task<IActionResult> DeleteCompatibility(int id)
    {
        var compat = await _context.ProductVehicleCompats.FindAsync(id);
        if (compat != null)
        {
            string productKey = compat.ProductKey ?? "";
            _context.ProductVehicleCompats.Remove(compat);
            await _context.SaveChangesAsync();
            return RedirectToAction("VehicleCompatibility", new { productKey = productKey });
        }
        return RedirectToAction("Products");
    }

    [HttpGet]
    [Route("ModelleriGetir/{brandId}")]
    public async Task<IActionResult> GetModelsByBrand(int brandId)
    {
        var models = await _context.VehicleModels
            .Where(m => m.ManufacturerId == brandId && m.IsActive)
            .OrderBy(m => m.ModelName)
            .Select(m => new { id = m.ModelId, name = m.ModelName })
            .ToListAsync();
        return Json(models);
    }

    [HttpGet]
    [Route("MotorlariGetir")]
    public async Task<IActionResult> GetEnginesByModels(string modelIds)
    {
        if (string.IsNullOrEmpty(modelIds)) return Json(new List<object>());
        
        var ids = modelIds.Split(',').Select(int.Parse).ToList();
        var vehicles = await _context.Vehicles
            .Where(v => v.ModelId.HasValue && ids.Contains(v.ModelId.Value) && v.IsActive)
            .OrderBy(v => v.EShortName)
            .Select(v => new { id = v.VehicleId, name = v.EShortName })
            .ToListAsync();
        return Json(vehicles);
    }

    [HttpGet]
    [Route("GetProductCompatibilityData/{productKey}")]
    public async Task<IActionResult> GetProductCompatibilityData(string productKey)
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
                    if (searchRes?.Articles != null && searchRes.Articles.Any())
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
                    if (searchRes?.Articles != null && searchRes.Articles.Any())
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
                            constructionIntervalEnd = c.ConstructionIntervalEnd,
                            source = "Global"
                        });
                    }
                }
            }

            // 2. Local Database ProductVehicleCompats lookup (both for current product and master clone)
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
                        powerKw = lc.Vehicle?.KWPower ?? lc.Vehicle?.PowerKw,
                        powerHp = lc.Vehicle?.Hpower ?? lc.Vehicle?.PowerPs,
                        engineCode = lc.Vehicle?.EngineType,
                        fuelType = lc.Vehicle?.FuelType,
                        bodyType = lc.Vehicle?.BodyType,
                        source = "Lokal"
                    });
                }
            }

            return Json(new { success = true, totalCount = resultList.Count, data = resultList });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching compatibility data for {ProductKey}", productKey);
            return Json(new { success = false, message = ex.Message, data = new List<object>() });
        }
    }

    [Route("Adresler")]
    public async Task<IActionResult> Addresses(int? customerId)
    {
        var query = _context.Addresses.Include(a => a.Customer).AsQueryable();
        
        if (customerId.HasValue)
        {
            query = query.Where(a => a.CustomerId == customerId);
        }

        var addresses = await query.OrderByDescending(a => a.AddressId).ToListAsync();
        return View(addresses);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("AdresSil")]
    public async Task<IActionResult> DeleteAddress(int id)
    {
        var address = await _context.Addresses.FindAsync(id);
        if (address != null)
        {
            _context.Addresses.Remove(address); // Global query filter will handle soft delete
            await _context.SaveChangesAsync();
            TempData["Success"] = "Adres başarıyla silindi.";
        }
        return RedirectToAction(nameof(Addresses));
    }

    // --- Identity Management (Users) ---

    [HttpGet]
    [Route("UrunAra")]
    public async Task<IActionResult> SearchProducts(string term)
    {
        if (string.IsNullOrEmpty(term)) return Json(new List<object>());

        var productsSource = _context.Products.FromSqlRaw(@"
            SELECT m.* 
            FROM dbo.""Products"" m
            LEFT JOIN ""Products"" t ON m.product_key = t.product_key
            WHERE t.product_key IS NULL
            UNION ALL
            SELECT * FROM ""Products""");

        var cleanTerm = term.Trim().ToLower();
        var cleanTermNoSpaces = cleanTerm.Replace(" ", "").Replace("-", "");

        var products = await productsSource
            .Include(p => p.TaxRate)
            .Where(p => 
                (p.ProductName != null && p.ProductName.ToLower().Contains(cleanTerm)) || 
                (p.ProductNumber != null && p.ProductNumber.ToLower().Contains(cleanTerm)) ||
                (p.CleanedProductNumber != null && p.CleanedProductNumber.ToLower().Contains(cleanTermNoSpaces)) ||
                (p.ProductKey != null && p.ProductKey.ToLower().Contains(cleanTerm)))
            .Take(20)
            .Select(p => new { 
                id = p.ProductKey, 
                text = $"{p.ProductNumber} - {p.ProductName}",
                price = p.BasePrice ?? 0,
                taxRate = p.TaxRate != null ? p.TaxRate.TaxRate1 : 20
            })
            .ToListAsync();

        return Json(products);
    }

    [Route("Kullanicilar")]
    public async Task<IActionResult> Users()
    {
        var users = await _context.AuthUsers
            .Include(u => u.Users) // Profil verisi
            .Include(u => u.Roles) // Roller
            .OrderBy(u => u.Email)
            .ToListAsync();
        return View(users);
    }

    [HttpGet]
    [Route("CreateUser")]
    public async Task<IActionResult> CreateUser()
    {
        var model = new AdminUserViewModel
        {
            AvailableRoles = await _context.AuthRoles.ToListAsync(),
            AvailableTenants = await _context.OurCustomers.ToListAsync(),
            AvailableCustomers = await GetCustomerLookupItemsAsync()
        };
        return View("UserForm", model);
    }

    [HttpPost]
    [Route("CreateUser")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(AdminUserViewModel model)
    {
        if (ModelState.IsValid)
        {
            if (await _context.AuthUsers.AnyAsync(u => u.Email == model.Email))
            {
                ModelState.AddModelError("Email", "Bu e-posta adresi zaten kullanımda.");
                model.AvailableRoles = await _context.AuthRoles.ToListAsync();
                model.AvailableTenants = await _context.OurCustomers.ToListAsync();
                model.AvailableCustomers = await GetCustomerLookupItemsAsync();
                return View("UserForm", model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var authUser = new AuthUser
                {
                    UserName = model.Email,
                    NormalizedUserName = model.Email.ToUpper(),
                    Email = model.Email,
                    NormalizedEmail = model.Email.ToUpper(),
                    EmailConfirmed = true,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password ?? "123456"),
                    SecurityStamp = Guid.NewGuid().ToString(),
                    LockoutEnabled = true,
                    PhoneNumber = model.PhoneNumber
                };

                if (model.SelectedRoleIds != null)
                {
                    var roles = await _context.AuthRoles.Where(r => model.SelectedRoleIds.Contains(r.Id)).ToListAsync();
                    foreach (var role in roles) authUser.Roles.Add(role);
                }

                // Add User Claims
                if (model.UserClaims != null)
                {
                    foreach (var c in model.UserClaims.Where(ci => !ci.IsDeleted && !string.IsNullOrEmpty(ci.Type) && ci.Type != "TenantId"))
                    {
                        authUser.AuthUserClaims.Add(new AuthUserClaim { ClaimType = c.Type, ClaimValue = c.Value });
                    }
                }

                if (!string.IsNullOrEmpty(model.TenantId))
                {
                    authUser.AuthUserClaims.Add(new AuthUserClaim { ClaimType = "TenantId", ClaimValue = model.TenantId });
                }

                _context.AuthUsers.Add(authUser);
                await _context.SaveChangesAsync();

                var profile = new User
                {
                    FirstName = model.FirstName,
                    LastName = model.LastName,
                    Email = model.Email,
                    IdentityUserId = authUser.Id,
                    CustomerId = model.CustomerId,
                    Role = model.Role,
                    CreatedAt = DateTime.Now
                };

                _context.Users.Add(profile);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
                return RedirectToAction("Users");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Hata: " + ex.Message);
            }
        }

        model.AvailableRoles = await _context.AuthRoles.ToListAsync();
        model.AvailableTenants = await _context.OurCustomers.ToListAsync();
        model.AvailableCustomers = await GetCustomerLookupItemsAsync();
        return View("UserForm", model);
    }

    [HttpGet]
    [Route("KullaniciDuzenle/{id}")]
    public async Task<IActionResult> EditUser(int id)
    {
        var authUser = await _context.AuthUsers
            .Include(u => u.Users)
            .Include(u => u.Roles)
            .Include(u => u.AuthUserClaims)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (authUser == null) return NotFound();

        var profile = authUser.Users.FirstOrDefault();
        var tenantClaim = authUser.AuthUserClaims.FirstOrDefault(c => c.ClaimType == "TenantId");
        var model = new AdminUserViewModel
        {
            AuthUserId = authUser.Id,
            UserId = profile?.UserId ?? 0,
            Email = authUser.Email ?? "",
            FirstName = profile?.FirstName ?? "",
            LastName = profile?.LastName ?? "",
            PhoneNumber = authUser.PhoneNumber,
            CustomerId = profile?.CustomerId,
            TenantId = tenantClaim?.ClaimValue,
            Role = profile?.Role,
            IsActive = true,
            IsLocked = authUser.LockoutEnd > DateTimeOffset.Now,
            SelectedRoleIds = authUser.Roles.Select(r => r.Id).ToList(),
            UserClaims = authUser.AuthUserClaims.Where(c => c.ClaimType != "TenantId").Select(c => new ClaimItem { Type = c.ClaimType ?? "", Value = c.ClaimValue ?? "" }).ToList(),
            AvailableRoles = await _context.AuthRoles.ToListAsync(),
            AvailableTenants = await _context.OurCustomers.ToListAsync(),
            AvailableCustomers = await GetCustomerLookupItemsAsync()
        };

        return View("UserForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("KullaniciDuzenle/{id}")]
    public async Task<IActionResult> EditUser(AdminUserViewModel model)
    {
        if (ModelState.IsValid)
        {
            var authUser = await _context.AuthUsers
                .Include(u => u.Users)
                .Include(u => u.Roles)
                .Include(u => u.AuthUserClaims)
                .FirstOrDefaultAsync(u => u.Id == model.AuthUserId);

            if (authUser == null) return NotFound();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                authUser.Email = model.Email;
                authUser.UserName = model.Email;
                authUser.NormalizedEmail = model.Email.ToUpper();
                authUser.NormalizedUserName = model.Email.ToUpper();
                authUser.PhoneNumber = model.PhoneNumber;

                if (!string.IsNullOrEmpty(model.Password))
                {
                    authUser.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password);
                }

                if (model.IsLocked) authUser.LockoutEnd = DateTimeOffset.MaxValue;
                else authUser.LockoutEnd = null;

                // Check if we are trying to remove SuperAdmin role from the last SuperAdmin
                var wasSuperAdmin = authUser.Roles.Any(r => r.RoleName == "SuperAdmin");
                var willBeSuperAdmin = false;
                
                if (model.SelectedRoleIds != null)
                {
                    var selectedRoles = await _context.AuthRoles.Where(r => model.SelectedRoleIds.Contains(r.Id)).ToListAsync();
                    willBeSuperAdmin = selectedRoles.Any(r => r.RoleName == "SuperAdmin");
                    
                    if (wasSuperAdmin && !willBeSuperAdmin)
                    {
                        var otherSuperAdmins = await _context.AuthUsers
                            .Where(u => u.Id != authUser.Id && u.Roles.Any(r => r.RoleName == "SuperAdmin"))
                            .CountAsync();
                        
                        if (otherSuperAdmins == 0)
                        {
                            ModelState.AddModelError("", "Sistemde en az bir SuperAdmin kalmalıdır. Bu kullanıcının SuperAdmin yetkisini kaldıramazsınız.");
                            model.AvailableRoles = await _context.AuthRoles.ToListAsync();
                            model.AvailableTenants = await _context.OurCustomers.ToListAsync();
                            model.AvailableCustomers = await GetCustomerLookupItemsAsync();
                            return View("UserForm", model);
                        }
                    }

                    authUser.Roles.Clear();
                    foreach (var role in selectedRoles) authUser.Roles.Add(role);
                }
                else if (wasSuperAdmin)
                {
                    // Case where SelectedRoleIds is null but user was SuperAdmin
                     var otherSuperAdmins = await _context.AuthUsers
                            .Where(u => u.Id != authUser.Id && u.Roles.Any(r => r.RoleName == "SuperAdmin"))
                            .CountAsync();
                        
                    if (otherSuperAdmins == 0)
                    {
                         ModelState.AddModelError("", "Sistemde en az bir SuperAdmin kalmalıdır.");
                         model.AvailableRoles = await _context.AuthRoles.ToListAsync();
                         model.AvailableTenants = await _context.OurCustomers.ToListAsync();
                         model.AvailableCustomers = await GetCustomerLookupItemsAsync();
                         return View("UserForm", model);
                    }
                    authUser.Roles.Clear();
                }
                else
                {
                    authUser.Roles.Clear();
                }

                // Update User Claims
                _context.AuthUserClaims.RemoveRange(authUser.AuthUserClaims);
                if (model.UserClaims != null)
                {
                    foreach (var c in model.UserClaims.Where(ci => !ci.IsDeleted && !string.IsNullOrEmpty(ci.Type) && ci.Type != "TenantId"))
                    {
                        authUser.AuthUserClaims.Add(new AuthUserClaim { ClaimType = c.Type, ClaimValue = c.Value });
                    }
                }

                if (!string.IsNullOrEmpty(model.TenantId))
                {
                    authUser.AuthUserClaims.Add(new AuthUserClaim { ClaimType = "TenantId", ClaimValue = model.TenantId });
                }

                var profile = authUser.Users.FirstOrDefault();
                if (profile != null)
                {
                    profile.FirstName = model.FirstName;
                    profile.LastName = model.LastName;
                    profile.Email = model.Email;
                    profile.CustomerId = model.CustomerId;
                    profile.Role = model.Role;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return RedirectToAction("Users");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Hata: " + ex.Message);
            }
        }

        model.AvailableRoles = await _context.AuthRoles.ToListAsync();
        model.AvailableTenants = await _context.OurCustomers.ToListAsync();
        model.AvailableCustomers = await GetCustomerLookupItemsAsync();
        return View("UserForm", model);
    }

    [HttpGet]
    [Route("GirisGecmisi/{id}")]
    public async Task<IActionResult> LoginHistory(int id)
    {
        var user = await _context.AuthUsers.FindAsync(id);
        if (user == null) return NotFound();

        var history = await _context.AuthUserLogins
            .Where(l => l.UserId == id)
            .OrderByDescending(l => l.LoginProvider) // Since there's no date, we just list
            .ToListAsync();

        ViewBag.UserEmail = user.Email;
        return View(history);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("KullaniciSil/{id}")]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var authUser = await _context.AuthUsers
            .Include(u => u.Users)
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (authUser == null) return NotFound();

        // 1. Kendi hesabını silemesin
        if (authUser.Email == User.Identity?.Name)
        {
            TempData["Error"] = "Kendi hesabınızı silemezsiniz!";
            return RedirectToAction("Users");
        }

        // 2. Son SuperAdmin koruması
        if (authUser.Roles.Any(r => r.RoleName == "SuperAdmin"))
        {
            var superAdminCount = await _context.AuthUsers
                .Where(u => u.Roles.Any(r => r.RoleName == "SuperAdmin"))
                .CountAsync();

            if (superAdminCount <= 1)
            {
                TempData["Error"] = "Sistemdeki son SuperAdmin hesabını silemezsiniz!";
                return RedirectToAction("Users");
            }
        }

        try
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            
            // Önce profil (User tablosu) silinir
            _context.Users.RemoveRange(authUser.Users);
            // Sonra kimlik hesabı
            _context.AuthUsers.Remove(authUser);
            
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Success"] = $"{authUser.Email} başarıyla silindi.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = "Silme işlemi başarısız: " + ex.Message;
        }

        return RedirectToAction("Users");
    }

    // --- Login History ---

    [Route("Roller")]
    public async Task<IActionResult> Roles()
    {
        var roles = await _context.AuthRoles.Include(r => r.Users).ToListAsync();
        return View(roles);
    }

    [HttpGet]
    [Route("RolEkle")]
    public IActionResult CreateRole() => View("RoleForm", new AdminRoleViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("RolEkle")]
    public async Task<IActionResult> CreateRole(AdminRoleViewModel model)
    {
        if (ModelState.IsValid)
        {
            var role = new AuthRole
            {
                RoleName = model.RoleName,
                NormalizedRoleName = model.RoleName.ToUpper(),
                ConcurrencyStamp = Guid.NewGuid().ToString()
            };

            if (model.RoleClaims != null)
            {
                foreach (var c in model.RoleClaims.Where(ci => !ci.IsDeleted && !string.IsNullOrEmpty(ci.Type)))
                {
                    role.AuthRoleClaims.Add(new AuthRoleClaim { ClaimType = c.Type, ClaimValue = c.Value });
                }
            }

            _context.AuthRoles.Add(role);
            await _context.SaveChangesAsync();
            return RedirectToAction("Roles");
        }
        return View("RoleForm", model);
    }

    [HttpGet]
    [Route("RolDuzenle/{id}")]
    public async Task<IActionResult> EditRole(int id)
    {
        var role = await _context.AuthRoles.Include(r => r.AuthRoleClaims).FirstOrDefaultAsync(r => r.Id == id);
        if (role == null) return NotFound();

        var model = new AdminRoleViewModel
        {
            RoleId = role.Id,
            RoleName = role.RoleName ?? "",
            ConcurrencyStamp = role.ConcurrencyStamp,
            RoleClaims = role.AuthRoleClaims.Select(c => new ClaimItem { Type = c.ClaimType ?? "", Value = c.ClaimValue ?? "" }).ToList()
        };
        return View("RoleForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("RolDuzenle/{id}")]
    public async Task<IActionResult> EditRole(AdminRoleViewModel model)
    {
        if (ModelState.IsValid)
        {
            var role = await _context.AuthRoles.Include(r => r.AuthRoleClaims).FirstOrDefaultAsync(r => r.Id == model.RoleId);
            if (role == null) return NotFound();

            role.RoleName = model.RoleName;
            role.NormalizedRoleName = model.RoleName.ToUpper();
            
            _context.AuthRoleClaims.RemoveRange(role.AuthRoleClaims);
            if (model.RoleClaims != null)
            {
                foreach (var c in model.RoleClaims.Where(ci => !ci.IsDeleted && !string.IsNullOrEmpty(ci.Type)))
                {
                    role.AuthRoleClaims.Add(new AuthRoleClaim { ClaimType = c.Type, ClaimValue = c.Value });
                }
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("Roles");
        }
        return View("RoleForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("RolSil/{id}")]
    public async Task<IActionResult> DeleteRole(int id)
    {
        var role = await _context.AuthRoles.Include(r => r.Users).FirstOrDefaultAsync(r => r.Id == id);
        if (role != null)
        {
            if (role.Users.Any())
            {
                TempData["Error"] = "Bu role sahip kullanıcılar olduğu için silemezsiniz.";
                return RedirectToAction("Roles");
            }
            _context.AuthRoles.Remove(role);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction("Roles");
    }

    // ==========================================
    // DEPO YÖNETİMİ (WAREHOUSE MANAGEMENT)
    // ==========================================

    [HttpGet]
    [Route("Depolar")]
    public async Task<IActionResult> Warehouses()
    {
        var warehouses = await _context.SupplierWarehouses
            .OrderBy(w => w.Priority)
            .ToListAsync();
        return View(warehouses);
    }

    [HttpGet]
    [Route("DepoEkle")]
    public IActionResult CreateWarehouse()
    {
        return View("WarehouseForm", new SupplierWarehouse { Priority = 1, IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("DepoEkle")]
    public async Task<IActionResult> CreateWarehouse(SupplierWarehouse model)
    {
        var trimmedName = model.WarehouseName?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            ModelState.AddModelError("WarehouseName", "Depo adı boş bırakılamaz.");
        }
        else
        {
            bool exists = await _context.SupplierWarehouses
                .AnyAsync(w => w.WarehouseName.ToLower() == trimmedName.ToLower());
            if (exists)
            {
                ModelState.AddModelError("WarehouseName", $"'{trimmedName}' adında bir depo zaten mevcuttur.");
            }
        }

        if (ModelState.IsValid)
        {
            model.WarehouseName = trimmedName!;
            model.CreatedAt = DateTime.Now;
            _context.SupplierWarehouses.Add(model);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Depo başarıyla eklendi.";
            return RedirectToAction(nameof(Warehouses));
        }
        return View("WarehouseForm", model);
    }

    [HttpGet]
    [Route("DepoDuzenle/{id}")]
    public async Task<IActionResult> EditWarehouse(int id)
    {
        var wh = await _context.SupplierWarehouses.FindAsync(id);
        if (wh == null) return NotFound();
        return View("WarehouseForm", wh);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("DepoDuzenle/{id}")]
    public async Task<IActionResult> EditWarehouse(int id, SupplierWarehouse model)
    {
        if (id != model.WarehouseId) return NotFound();

        var trimmedName = model.WarehouseName?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            ModelState.AddModelError("WarehouseName", "Depo adı boş bırakılamaz.");
        }
        else
        {
            bool exists = await _context.SupplierWarehouses
                .AnyAsync(w => w.WarehouseId != id && w.WarehouseName.ToLower() == trimmedName.ToLower());
            if (exists)
            {
                ModelState.AddModelError("WarehouseName", $"'{trimmedName}' adında bir depo zaten mevcuttur.");
            }
        }

        if (ModelState.IsValid)
        {
            model.WarehouseName = trimmedName!;
            _context.Entry(model).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Depo bilgileri güncellendi.";
            return RedirectToAction(nameof(Warehouses));
        }
        return View("WarehouseForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("DepoSil/{id}")]
    public async Task<IActionResult> DeleteWarehouse(int id)
    {
        var wh = await _context.SupplierWarehouses
            .Include(w => w.Shelves)
            .FirstOrDefaultAsync(w => w.WarehouseId == id);
        if (wh != null)
        {
            if (wh.Shelves.Any())
            {
                wh.IsActive = false;
                _context.Entry(wh).State = EntityState.Modified;
                TempData["Success"] = "Depo bağlı raflar barındırdığı için pasif duruma getirildi.";
            }
            else
            {
                _context.SupplierWarehouses.Remove(wh);
                TempData["Success"] = "Depo başarıyla silindi.";
            }
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Warehouses));
    }

    // ==========================================
    // RAF YÖNETİMİ (SHELF MANAGEMENT)
    // ==========================================

    [HttpGet]
    [Route("Raflar")]
    public async Task<IActionResult> Shelves()
    {
        var shelves = await _context.SupplierWarehouseShelves
            .Include(s => s.Warehouse)
            .OrderBy(s => s.WarehouseId)
            .ThenBy(s => s.ShelfName)
            .ToListAsync();
        return View(shelves);
    }

    [HttpGet]
    [Route("RafEkle")]
    public async Task<IActionResult> CreateShelf()
    {
        ViewBag.Warehouses = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).ToListAsync();
        return View("ShelfForm", new SupplierWarehouseShelf { Priority1 = 1, Priority2 = 1, IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("RafEkle")]
    public async Task<IActionResult> CreateShelf(SupplierWarehouseShelf model)
    {
        var trimmedName = model.ShelfName?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            ModelState.AddModelError("ShelfName", "Raf adı boş bırakılamaz.");
        }
        else
        {
            bool exists = await _context.SupplierWarehouseShelves
                .AnyAsync(s => s.WarehouseId == model.WarehouseId && s.ShelfName.ToLower() == trimmedName.ToLower());
            if (exists)
            {
                ModelState.AddModelError("ShelfName", $"Seçilen depoda '{trimmedName}' adında bir raf zaten mevcuttur.");
            }
        }

        if (ModelState.IsValid)
        {
            model.ShelfName = trimmedName!;
            model.CreatedAt = DateTime.Now;
            _context.SupplierWarehouseShelves.Add(model);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Raf başarıyla eklendi.";
            return RedirectToAction(nameof(Shelves));
        }
        ViewBag.Warehouses = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).ToListAsync();
        return View("ShelfForm", model);
    }

    [HttpGet]
    [Route("RafDuzenle/{id}")]
    public async Task<IActionResult> EditShelf(int id)
    {
        var shelf = await _context.SupplierWarehouseShelves.FindAsync(id);
        if (shelf == null) return NotFound();
        ViewBag.Warehouses = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).ToListAsync();
        return View("ShelfForm", shelf);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("RafDuzenle/{id}")]
    public async Task<IActionResult> EditShelf(int id, SupplierWarehouseShelf model)
    {
        if (id != model.ShelfId) return NotFound();

        var trimmedName = model.ShelfName?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            ModelState.AddModelError("ShelfName", "Raf adı boş bırakılamaz.");
        }
        else
        {
            bool exists = await _context.SupplierWarehouseShelves
                .AnyAsync(s => s.ShelfId != id && s.WarehouseId == model.WarehouseId && s.ShelfName.ToLower() == trimmedName.ToLower());
            if (exists)
            {
                ModelState.AddModelError("ShelfName", $"Seçilen depoda '{trimmedName}' adında bir raf zaten mevcuttur.");
            }
        }

        if (ModelState.IsValid)
        {
            model.ShelfName = trimmedName!;
            _context.Entry(model).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Raf bilgileri güncellendi.";
            return RedirectToAction(nameof(Shelves));
        }
        ViewBag.Warehouses = await _context.SupplierWarehouses.Where(w => w.IsActive).OrderBy(w => w.Priority).ToListAsync();
        return View("ShelfForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("RafSil/{id}")]
    public async Task<IActionResult> DeleteShelf(int id)
    {
        var shelf = await _context.SupplierWarehouseShelves.FindAsync(id);
        if (shelf != null)
        {
            _context.SupplierWarehouseShelves.Remove(shelf);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Raf başarıyla silindi.";
        }
        return RedirectToAction(nameof(Shelves));
    }

    // --- Exchange Rate Management ---
    [Route("KurAyarlari")]
    public async Task<IActionResult> ExchangeRates()
    {
        var rates = await _context.ExchangeRates.OrderBy(r => r.CurrencyCode).ToListAsync();
        return View(rates);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("SaveExchangeRate")]
    public async Task<IActionResult> SaveExchangeRate(ExchangeRate model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Geçersiz veri girdiniz.";
            return RedirectToAction(nameof(ExchangeRates));
        }

        if (string.IsNullOrWhiteSpace(model.CurrencyCode) || model.CurrencyCode.Trim().Length != 3)
        {
            TempData["Error"] = "Döviz kodu tam olarak 3 karakterden oluşmalıdır (Örn: USD, EUR, GBP, CAD).";
            return RedirectToAction(nameof(ExchangeRates));
        }

        var cleanCode = model.CurrencyCode.Trim().ToUpper();

        if (model.RateId == 0)
        {
            model.CurrencyCode = cleanCode;
            model.RateDate = DateTime.Now;
            _context.ExchangeRates.Add(model);
            TempData["Success"] = $"{model.CurrencyCode} kuru başarıyla eklendi.";
        }
        else
        {
            var existing = await _context.ExchangeRates.FindAsync(model.RateId);
            if (existing == null) return NotFound();
            existing.CurrencyCode = cleanCode;
            existing.RateValue = model.RateValue;
            existing.RateDate = DateTime.Now;
            existing.IsActive = model.IsActive;
            TempData["Success"] = $"{existing.CurrencyCode} kuru başarıyla güncellendi.";
        }
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(ExchangeRates));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("DeleteExchangeRate/{id}")]
    public async Task<IActionResult> DeleteExchangeRate(int id)
    {
        var rate = await _context.ExchangeRates.FindAsync(id);
        if (rate != null)
        {
            _context.ExchangeRates.Remove(rate);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Döviz kuru silindi.";
        }
        return RedirectToAction(nameof(ExchangeRates));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("UpdateRatesFromTCMB")]
    public async Task<IActionResult> UpdateRatesFromTCMB()
    {
        try
        {
            using var client = new System.Net.Http.HttpClient();
            var xmlStr = await client.GetStringAsync("https://www.tcmb.gov.tr/kurlar/today.xml");
            var xmlDoc = new System.Xml.XmlDocument();
            xmlDoc.LoadXml(xmlStr);

            var rates = await _context.ExchangeRates.ToListAsync();
            int updatedCount = 0;

            foreach (var rate in rates)
            {
                if (rate.CurrencyCode.ToUpper() == "TRY") continue;

                var node = xmlDoc.SelectSingleNode($"//Currency[@CurrencyCode='{rate.CurrencyCode.ToUpper()}']");
                if (node != null)
                {
                    var rateStr = node.SelectSingleNode("ForexSelling")?.InnerText;
                    if (decimal.TryParse(rateStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal val))
                    {
                        rate.RateValue = val;
                        rate.RateDate = DateTime.Now;
                        updatedCount++;
                    }
                }
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Döviz kurları ({updatedCount} adet) TCMB üzerinden başarıyla güncellendi.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Kurlar güncellenirken hata oluştu: {ex.Message}";
        }
        return RedirectToAction(nameof(ExchangeRates));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("UpdateRatesFromDoviz")]
    public async Task<IActionResult> UpdateRatesFromDoviz()
    {
        try
        {
            using var client = new System.Net.Http.HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/115.0.0.0 Safari/537.36");
            var html = await client.GetStringAsync("https://www.doviz.com/");

            var rates = await _context.ExchangeRates.ToListAsync();
            int updatedCount = 0;

            foreach (var rate in rates)
            {
                if (rate.CurrencyCode.ToUpper() == "TRY") continue;

                var match = System.Text.RegularExpressions.Regex.Match(html, $@"data-socket-key=""{rate.CurrencyCode.ToUpper()}""[^>]*>([^<]+)");
                if (match.Success)
                {
                    var val = match.Groups[1].Value.Trim().Replace(".", "").Replace(",", ".");
                    if (decimal.TryParse(val, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal value))
                    {
                        rate.RateValue = value;
                        rate.RateDate = DateTime.Now;
                        updatedCount++;
                    }
                }
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Döviz kurları ({updatedCount} adet) Doviz.com üzerinden başarıyla güncellendi.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Kurlar güncellenirken hata oluştu: {ex.Message}";
        }
        return RedirectToAction(nameof(ExchangeRates));
    }

    // --- Category Management ---
    [Route("KategoriAyarlari")]
    public async Task<IActionResult> Categories()
    {
        var categories = await _context.Categories
            .OrderBy(c => c.CategoryNameTr)
            .ToListAsync();
        return View(categories);
    }

    [HttpGet]
    [Route("KategoriEkle")]
    public async Task<IActionResult> CreateCategory()
    {
        ViewBag.ParentCategories = await _context.Categories.Where(c => c.IsActive).OrderBy(c => c.CategoryNameTr).ToListAsync();
        ViewBag.TaxRates = await _context.TaxRates.ToListAsync();
        return View("CategoryForm", new Category { IsActive = true, Level = 1 });
    }

    [HttpGet]
    [Route("KategoriDuzenle/{id}")]
    public async Task<IActionResult> EditCategory(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();
        ViewBag.ParentCategories = await _context.Categories.Where(c => c.IsActive && c.CategoryId != id).OrderBy(c => c.CategoryNameTr).ToListAsync();
        ViewBag.TaxRates = await _context.TaxRates.ToListAsync();
        return View("CategoryForm", category);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("KategoriKaydet")]
    public async Task<IActionResult> SaveCategory(Category model, bool isEdit)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.ParentCategories = await _context.Categories.Where(c => c.IsActive && c.CategoryId != model.CategoryId).OrderBy(c => c.CategoryNameTr).ToListAsync();
            ViewBag.TaxRates = await _context.TaxRates.ToListAsync();
            return View("CategoryForm", model);
        }

        if (isEdit)
        {
            var existing = await _context.Categories.FindAsync(model.CategoryId);
            if (existing == null) return NotFound();
            existing.CategoryNameEng = model.CategoryNameEng;
            existing.CategoryNameTr = model.CategoryNameTr;
            existing.CategoryImageUrl = model.CategoryImageUrl;
            existing.ParentCategoryId = model.ParentCategoryId;
            existing.Level = model.Level;
            existing.IsActive = model.IsActive;
            existing.Slug = model.Slug;
            existing.Description = model.Description;
            existing.DefaultTaxRateId = model.DefaultTaxRateId;
            TempData["Success"] = "Kategori başarıyla güncellendi.";
        }
        else
        {
            _context.Categories.Add(model);
            TempData["Success"] = "Kategori başarıyla eklendi.";
        }
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("KategoriSil/{id}")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category != null)
        {
            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Kategori başarıyla silindi.";
        }
        return RedirectToAction(nameof(Categories));
    }

    // --- Product Group Management ---
    [Route("ParcaGrupAyarlari")]
    public async Task<IActionResult> ProductGroups()
    {
        var groups = await _context.ProductGroups
            .Include(g => g.ParentGroup)
            .OrderBy(g => g.GroupName)
            .ToListAsync();
        return View(groups);
    }

    [HttpGet]
    [Route("ParcaGrupEkle")]
    public async Task<IActionResult> CreateProductGroup()
    {
        ViewBag.ParentGroups = await _context.ProductGroups.OrderBy(g => g.GroupName).ToListAsync();
        return View("ProductGroupForm", new ProductGroup { CreatedAt = DateTime.Now });
    }

    [HttpGet]
    [Route("ParcaGrupDuzenle/{id}")]
    public async Task<IActionResult> EditProductGroup(int id)
    {
        var group = await _context.ProductGroups.FindAsync(id);
        if (group == null) return NotFound();
        ViewBag.ParentGroups = await _context.ProductGroups.Where(g => g.GroupId != id).OrderBy(g => g.GroupName).ToListAsync();
        return View("ProductGroupForm", group);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("ParcaGrupKaydet")]
    public async Task<IActionResult> SaveProductGroup(ProductGroup model, bool isEdit)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.ParentGroups = await _context.ProductGroups.Where(g => g.GroupId != model.GroupId).OrderBy(g => g.GroupName).ToListAsync();
            return View("ProductGroupForm", model);
        }

        if (isEdit)
        {
            var existing = await _context.ProductGroups.FindAsync(model.GroupId);
            if (existing == null) return NotFound();
            existing.ParentGroupId = model.ParentGroupId;
            existing.GroupName = model.GroupName;
            existing.GroupCode = model.GroupCode;
            existing.Description = model.Description;
            TempData["Success"] = "Parça grubu başarıyla güncellendi.";
        }
        else
        {
            model.CreatedAt = DateTime.Now;
            _context.ProductGroups.Add(model);
            TempData["Success"] = "Parça grubu başarıyla eklendi.";
        }
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(ProductGroups));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("ParcaGrupSil/{id}")]
    public async Task<IActionResult> DeleteProductGroup(int id)
    {
        var group = await _context.ProductGroups.FindAsync(id);
        if (group != null)
        {
            _context.ProductGroups.Remove(group);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Parça grubu başarıyla silindi.";
        }
        return RedirectToAction(nameof(ProductGroups));
    }

    [HttpGet]
    [Route("OemSearches")]
    public async Task<IActionResult> OemSearches(
        string? oemNumber = null, 
        DateTime? startDate = null, 
        DateTime? endDate = null, 
        int? userId = null,
        bool? onlyMissing = null)
    {
        var query = _context.OemSearchHistories
            .Include(h => h.User)
            .ThenInclude(u => u!.Customer)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(oemNumber))
        {
            var cleanOem = oemNumber.Trim().Replace(" ", "").Replace("-", "").ToUpper();
            query = query.Where(h => h.OemNumber.Replace(" ", "").Replace("-", "").ToUpper().Contains(cleanOem));
        }

        if (startDate.HasValue)
        {
            var startUtc = DateTime.SpecifyKind(startDate.Value.Date, DateTimeKind.Utc);
            query = query.Where(h => h.SearchDate >= startUtc);
        }

        if (endDate.HasValue)
        {
            var endUtc = DateTime.SpecifyKind(endDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            query = query.Where(h => h.SearchDate <= endUtc);
        }

        if (userId.HasValue)
        {
            query = query.Where(h => h.UserId == userId);
        }

        if (onlyMissing.HasValue && onlyMissing.Value)
        {
            query = query.Where(h => !h.IsFound);
        }

        var filteredList = await query
            .OrderByDescending(h => h.SearchDate)
            .ToListAsync();

        var totalSearches = filteredList.Count;
        var matchesFound = filteredList.Count(h => h.IsFound);
        var missingProducts = filteredList.Count(h => !h.IsFound);

        var missingOems = await _context.OemSearchHistories
            .Where(h => !h.IsFound)
            .GroupBy(h => h.OemNumber)
            .Select(g => new { Oem = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(6)
            .ToListAsync();

        ViewBag.TotalSearches = totalSearches;
        ViewBag.MatchesFound = matchesFound;
        ViewBag.MissingProducts = missingProducts;
        ViewBag.MissingOems = missingOems.Select(m => new Tuple<string, int>(m.Oem, m.Count)).ToList();

        ViewBag.UsersList = await _context.Users
            .Where(u => u.IsDeleted == false)
            .OrderBy(u => u.FirstName)
            .ThenBy(u => u.LastName)
            .ToListAsync();

        ViewBag.OemNumber = oemNumber;
        ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
        ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");
        ViewBag.SelectedUserId = userId;
        ViewBag.OnlyMissing = onlyMissing;

        return View(filteredList);
    }


    private async Task<List<CustomerLookupItem>> GetCustomerLookupItemsAsync()
    {
        var tenants = await _context.OurCustomers.Where(t => t.IsActive && t.SchemaName != null && t.SchemaName != "dbo").ToListAsync();
        var sqlBuilder = new System.Text.StringBuilder();
        for (int i = 0; i < tenants.Count; i++)
        {
            if (i > 0) sqlBuilder.AppendLine(" UNION ALL ");
            sqlBuilder.AppendLine($"SELECT '{tenants[i].TenantId}' as \"TenantId\", \"customerId\" as \"CustomerId\", \"companyName\" as \"CompanyName\" FROM \"{tenants[i].SchemaName}\".\"Customers\" WHERE \"is_deleted\" = false");
        }
        if (tenants.Count == 0)
        {
            sqlBuilder.AppendLine("SELECT 'master' as \"TenantId\", \"customerId\" as \"CustomerId\", \"companyName\" as \"CompanyName\" FROM dbo.\"Customers\" WHERE \"is_deleted\" = false");
        }

        var list = new List<CustomerLookupItem>();
        try
        {
            var config = HttpContext?.RequestServices.GetService<Microsoft.Extensions.Configuration.IConfiguration>();
            var connStr = config?.GetConnectionString("DefaultConnection") ?? _context.Database.GetDbConnection().ConnectionString;
            using var conn = new Npgsql.NpgsqlConnection(connStr);
            await conn.OpenAsync();
            using var cmd = new Npgsql.NpgsqlCommand(sqlBuilder.ToString(), conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new CustomerLookupItem
                {
                    TenantId = reader.GetString(0),
                    CustomerId = reader.GetInt32(1),
                    CompanyName = reader.GetString(2)
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching customer lookup items");
        }
        return list;
    }

    // =========================================================================
    // ERP ENTEGRASYON YÖNETİMİ (/Admin/ErpIntegration)
    // =========================================================================

    [HttpGet]
    [Route("ErpIntegration")]
    public async Task<IActionResult> ErpIntegration()
    {
        var cfg = await _context.ErpIntegrationConfigs.OrderBy(c => c.ConfigId).FirstOrDefaultAsync()
                  ?? new ErpIntegrationConfig();

        var logs = await _context.ErpSyncLogs.AsNoTracking()
            .OrderByDescending(l => l.CreatedAt)
            .Take(50)
            .ToListAsync();

        var mappingCount = await _context.ErpProductMappings.AsNoTracking().CountAsync();
        var pendingOrders = await _context.Orders.AsNoTracking()
            .CountAsync(o => !o.IsDeleted && (o.ErpSyncStatus == null || o.ErpSyncStatus == "Pending" || o.ErpSyncStatus == "Retrying"));
        var syncedOrders = await _context.Orders.AsNoTracking()
            .CountAsync(o => !o.IsDeleted && o.ErpSyncStatus == "Synced");

        var tenantService = HttpContext.RequestServices.GetService<ITenantService>();
        ViewBag.TenantCode = tenantService?.GetCurrentTenant()?.TenantId ?? "global_velo_parts";
        ViewBag.BaseUrl = $"{Request.Scheme}://{Request.Host}";
        ViewBag.SyncLogs = logs;
        ViewBag.MappingCount = mappingCount;
        ViewBag.PendingOrders = pendingOrders;
        ViewBag.SyncedOrders = syncedOrders;

        return View(cfg);
    }

    [HttpPost]
    [Route("SaveErpConfig")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveErpConfig(
        string erpType,
        string? allowedIps,
        string? webhookUrl,
        string sourceOfTruthPrice,
        string sourceOfTruthStock,
        string vatRoundingMode,
        string backorderErpStatus,
        bool isActive)
    {
        var cfg = await _context.ErpIntegrationConfigs.OrderBy(c => c.ConfigId).FirstOrDefaultAsync();
        var now = DateTime.Now;
        if (cfg == null)
        {
            cfg = new ErpIntegrationConfig { CreatedAt = now };
            _context.ErpIntegrationConfigs.Add(cfg);
        }

        cfg.ErpType = string.IsNullOrWhiteSpace(erpType) ? "Custom" : erpType.Trim();
        cfg.AllowedIps = string.IsNullOrWhiteSpace(allowedIps) ? null : allowedIps.Trim();
        cfg.WebhookUrl = string.IsNullOrWhiteSpace(webhookUrl) ? null : webhookUrl.Trim();
        cfg.SourceOfTruthPrice = string.IsNullOrWhiteSpace(sourceOfTruthPrice) ? "ERP" : sourceOfTruthPrice.Trim();
        cfg.SourceOfTruthStock = string.IsNullOrWhiteSpace(sourceOfTruthStock) ? "ERP" : sourceOfTruthStock.Trim();
        cfg.VatRoundingMode = string.IsNullOrWhiteSpace(vatRoundingMode) ? "PerLine" : vatRoundingMode.Trim();
        cfg.BackorderErpStatus = string.IsNullOrWhiteSpace(backorderErpStatus) ? "PENDING_APPROVAL" : backorderErpStatus.Trim();
        cfg.IsActive = isActive;
        cfg.UpdatedAt = now;

        await _context.SaveChangesAsync();
        TempData["Success"] = "ERP entegrasyon ayarları kaydedildi.";
        return RedirectToAction(nameof(ErpIntegration));
    }

    [HttpPost]
    [Route("GenerateErpApiKey")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateErpApiKey()
    {
        var cfg = await _context.ErpIntegrationConfigs.OrderBy(c => c.ConfigId).FirstOrDefaultAsync();
        var now = DateTime.Now;
        if (cfg == null)
        {
            cfg = new ErpIntegrationConfig { CreatedAt = now, IsActive = true };
            _context.ErpIntegrationConfigs.Add(cfg);
        }

        var rawBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
        var plainKey = "emp_erp_" + Convert.ToHexString(rawBytes).ToLowerInvariant();
        var hashBytes = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(plainKey));
        cfg.ApiKeyHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
        cfg.UpdatedAt = now;

        await _context.SaveChangesAsync();
        TempData["NewErpApiKey"] = plainKey;
        TempData["Success"] = "Yeni ERP API Anahtarı üretildi. Lütfen aşağıdan kopyalayıp güvenli yere kaydedin (yalnızca bir kez gösterilir).";
        return RedirectToAction(nameof(ErpIntegration));
    }

    [HttpPost]
    [Route("GenerateErpHmacSecret")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateErpHmacSecret(bool clear = false)
    {
        var cfg = await _context.ErpIntegrationConfigs.OrderBy(c => c.ConfigId).FirstOrDefaultAsync();
        var now = DateTime.Now;
        if (cfg == null)
        {
            cfg = new ErpIntegrationConfig { CreatedAt = now };
            _context.ErpIntegrationConfigs.Add(cfg);
        }

        if (clear)
        {
            cfg.HmacSecretEnc = null;
            cfg.UpdatedAt = now;
            await _context.SaveChangesAsync();
            TempData["Success"] = "HMAC imza doğrulaması devre dışı bırakıldı (yalnızca X-Api-Key aktif).";
        }
        else
        {
            var rawBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
            var secret = "emp_hmac_" + Convert.ToHexString(rawBytes).ToLowerInvariant();
            cfg.HmacSecretEnc = secret;
            cfg.UpdatedAt = now;
            await _context.SaveChangesAsync();
            TempData["NewErpHmacSecret"] = secret;
            TempData["Success"] = "Yeni HMAC-SHA256 gizli anahtarı üretildi.";
        }

        return RedirectToAction(nameof(ErpIntegration));
    }
}

public class ImportRequest<T>
{
    public string? TargetTenantId { get; set; }
    public List<T> Data { get; set; } = new();
}
