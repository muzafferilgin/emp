using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using EMP.Data;
using EMP.Models;
using System.IO;

namespace EMP.Services;

public class DataImportService : IDataImportService
{
    private readonly ApplicationDbContext _context;
    private readonly string _basePath;

    public DataImportService(ApplicationDbContext context)
    {
        _context = context;
        _basePath = Path.Combine(Directory.GetCurrentDirectory(), "tecdocVeriCek");
    }

    public async Task<ImportResult> ImportCategoriesAsync()
    {
        var result = new ImportResult();
        string filePath = Path.Combine(_basePath, "raw_data/categories/TumKategoriler_Gruplanmis.json");

        if (!File.Exists(filePath))
        {
            result.Message = "Kategori dosyası bulunamadı: " + filePath;
            return result;
        }

        try
        {
            var jsonString = await File.ReadAllTextAsync(filePath);
            var root = JsonDocument.Parse(jsonString).RootElement;

            foreach (var groupElement in root.EnumerateArray())
            {
                foreach (var property in groupElement.EnumerateObject())
                {
                    if (property.Name == "vehicleGroupid") continue;
                    await ProcessCategoryRecursive(property.Value, null, result);
                }
            }

            await _context.SaveChangesAsync();
            result.Success = true;
            result.Message = "Kategoriler başarıyla aktarıldı.";
        }
        catch (Exception ex)
        {
            result.Message = "Hata: " + ex.Message;
        }

        return result;
    }

    private async Task ProcessCategoryRecursive(JsonElement element, int? parentId, ImportResult result)
    {
        int catId = element.GetProperty("categoryId").GetInt32();
        string catName = element.GetProperty("categoryName").GetString() ?? "";
        
        result.ProcessedCount++;

        var existing = await _context.Categories.FindAsync(catId);
        if (existing == null)
        {
            _context.Categories.Add(new Category
            {
                CategoryId = catId,
                CategoryNameTr = catName,
                CategoryNameEng = catName,
                ParentCategoryId = parentId
            });
            result.InsertedCount++;
        }
        else
        {
            existing.CategoryNameTr = catName;
            existing.ParentCategoryId = parentId;
            result.UpdatedCount++;
        }

        if (element.TryGetProperty("children", out var children))
        {
            if (children.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in children.EnumerateArray())
                {
                    await ProcessCategoryRecursive(child, catId, result);
                }
            }
            else if (children.ValueKind == JsonValueKind.Object)
            {
                foreach (var childProp in children.EnumerateObject())
                {
                    await ProcessCategoryRecursive(childProp.Value, catId, result);
                }
            }
        }
    }

    public async Task<ImportResult> ImportBrandsAsync()
    {
        var result = new ImportResult();
        string filePath = Path.Combine(_basePath, "processed_data/tecdoc_manufacturers.json");

        if (!File.Exists(filePath))
        {
            result.Message = "Marka dosyası bulunamadı: " + filePath;
            return result;
        }

        var jsonString = await File.ReadAllTextAsync(filePath);
        var brands = JsonSerializer.Deserialize<List<TecDocBrandDTO>>(jsonString);

        if (brands != null)
        {
            foreach (var b in brands)
            {
                result.ProcessedCount++;
                var existing = await _context.Manufacturers.FirstOrDefaultAsync(x => x.ManufacturerOldId == b.manufacturerId);
                if (existing == null)
                {
                    _context.Manufacturers.Add(new Manufacturer { ManufacturerOldId = b.manufacturerId, CompanyName = b.manufacturerName, IsActive = true });
                    result.InsertedCount++;
                }
            }
            await _context.SaveChangesAsync();
            result.Success = true;
            result.Message = $"{result.InsertedCount} yeni marka eklendi.";
        }

        return result;
    }

    public async Task<ImportResult> ImportVehiclesAsync()
    {
        var result = new ImportResult();
        string filePath = Path.Combine(_basePath, "raw_data/MarkaModelMotor/birlestirilmis_veri.json");

        if (!File.Exists(filePath)) return result;

        var jsonString = await File.ReadAllTextAsync(filePath);
        var engines = JsonSerializer.Deserialize<List<TecDocEngineDTO>>(jsonString);

        if (engines != null)
        {
            foreach (var e in engines)
            {
                result.ProcessedCount++;
                if (!int.TryParse(e.engineId, out int vId)) continue;
                
                var existing = await _context.Vehicles.FindAsync(vId);
                if (existing == null)
                {
                    _context.Vehicles.Add(new Vehicle
                    {
                        VehicleId = vId,
                        EngineDesc = e.motorCode,
                        Hpower = e.powerHpFrom,
                        KWPower = e.powerKwFrom,
                        EngineType = e.cylinderCapacity
                    });
                    result.InsertedCount++;
                }
            }
            await _context.SaveChangesAsync();
            result.Success = true;
            result.Message = "Araç/Motor listesi güncellendi.";
        }

        return result;
    }


    public async Task<ImportResult> ImportProductsAsync()
    {
        var result = new ImportResult();
        string filePath = Path.Combine(_basePath, "processed_data/AllProducts.json");

        if (!File.Exists(filePath)) return result;

        var jsonString = await File.ReadAllTextAsync(filePath);
        var products = JsonSerializer.Deserialize<List<TecDocProductDTO>>(jsonString);

        if (products != null)
        {
            foreach (var p in products)
            {
                result.ProcessedCount++;
                var existing = await _context.Products.FirstOrDefaultAsync(x => x.ProductId == p.productId);
                if (existing == null)
                {
                    _context.Products.Add(new Product
                    {
                        ProductId = p.productId,
                        ProductName = p.productName,
                        IsInTdc = true,
                        CreatedAt = DateTime.Now,
                        IsActive = true
                    });
                    result.InsertedCount++;
                }
            }
            await _context.SaveChangesAsync();
            result.Success = true;
            result.Message = "Ürün kataloğu güncellendi.";
        }

        return result;
    }

    public async Task<ImportResult> ImportSuppliersAsync()
    {
        var result = new ImportResult();
        // Hem AllSuppliers hem suppliers.json kontrolü (user'ın belirttiği dosya)
        string filePath = Path.Combine(_basePath, "processed_data/suppliers.json");
        if (!File.Exists(filePath)) filePath = Path.Combine(_basePath, "processed_data/AllSuppliers.json");

        if (!File.Exists(filePath))
        {
            result.Message = "Tedarikçi dosyası bulunamadı.";
            return result;
        }

        var jsonString = await File.ReadAllTextAsync(filePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var suppliers = JsonSerializer.Deserialize<List<TecDocSupplierDTO>>(jsonString, options);

        if (suppliers != null)
        {
            foreach (var s in suppliers)
            {
                result.ProcessedCount++;
                var existing = await _context.AllSuppliers.FindAsync(s.SupplierId);
                if (existing == null)
                {
                    _context.AllSuppliers.Add(new AllSupplier
                    {
                        SupplierId = s.SupplierId,
                        SupplierName = s.SupplierName,
                        SupplierMatchCode = s.SupplierMatchCode,
                        SupplierLogoName = s.SupplierLogoName,
                        IsInTdc = true,
                        CreatedAt = DateTime.Now
                    });
                    result.InsertedCount++;
                }
                else
                {
                    existing.SupplierName = s.SupplierName;
                    existing.SupplierMatchCode = s.SupplierMatchCode;
                    existing.SupplierLogoName = s.SupplierLogoName;
                    result.UpdatedCount++;
                }
            }
            await _context.SaveChangesAsync();
            result.Success = true;
            result.Message = $"{result.InsertedCount} yeni tedarikçi eklendi, {result.UpdatedCount} güncellendi.";
        }

        return result;
    }

    public async Task<ImportResult> DownloadManufacturerLogosAsync()
    {
        var result = new ImportResult();
        // Sadece TecDoc ID'si olanları çek
        var manufacturers = await _context.Manufacturers
            .Where(m => m.ManufacturerOldId != null)
            .ToListAsync();
            
        // Logoları projenin gerçek wwwroot klasörüne indir
        string logoDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/img/brands");
        if (!Directory.Exists(logoDir)) Directory.CreateDirectory(logoDir);

        using var client = new HttpClient();
        string baseUrl = "https://fsn1.your-objectstorage.com/tecdoc2025/brands/";

        foreach (var m in manufacturers)
        {
            result.ProcessedCount++;
            string fileName = $"{m.ManufacturerOldId}.png";
            string filePath = Path.Combine(logoDir, fileName);

            if (File.Exists(filePath))
            {
                m.LogoPath = fileName;
                continue;
            }

            try
            {
                var response = await client.GetAsync($"{baseUrl}{fileName}");
                if (response.IsSuccessStatusCode)
                {
                    var bytes = await response.Content.ReadAsByteArrayAsync();
                    await File.WriteAllBytesAsync(filePath, bytes);
                    m.LogoPath = fileName; // Veritabanına kaydet
                    result.InsertedCount++;
                }
            }
            catch { }
        }

        await _context.SaveChangesAsync();
        result.Success = true;
        result.Message = $"{result.InsertedCount} araç markası logosu indirildi.";
        return result;
    }

    public async Task<ImportResult> DownloadSupplierLogosAsync(string supplierUrl)
    {
        var result = new ImportResult();
        var suppliers = await _context.AllSuppliers.ToListAsync();
        string logoDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/img/logos");
        
        if (!Directory.Exists(logoDir)) Directory.CreateDirectory(logoDir);

        using var client = new HttpClient();

        foreach (var s in suppliers)
        {
            result.ProcessedCount++;
            string fileName = $"{s.SupplierId}.png";
            string filePath = Path.Combine(logoDir, fileName);

            if (File.Exists(filePath)) continue;

            try
            {
                var response = await client.GetAsync($"{supplierUrl}{fileName}");
                if (response.IsSuccessStatusCode)
                {
                    var bytes = await response.Content.ReadAsByteArrayAsync();
                    await File.WriteAllBytesAsync(filePath, bytes);
                    result.InsertedCount++;
                }
            }
            catch { }
        }

        result.Success = true;
        result.Message = $"{result.InsertedCount} tedarikçi logosu indirildi.";
        return result;
    }

    private class TecDocBrandDTO { public int manufacturerId { get; set; } public string manufacturerName { get; set; } = ""; }
    private class TecDocProductDTO { public long productId { get; set; } public string productName { get; set; } = ""; }
    private class TecDocSupplierDTO 
    { 
        public int SupplierId { get; set; } 
        public string SupplierName { get; set; } = ""; 
        public string? SupplierMatchCode { get; set; }
        public string? SupplierLogoName { get; set; }
    }
    private class TecDocEngineDTO 
    { 
        public string engineId { get; set; } = ""; 
        public string motorCode { get; set; } = ""; 
        public string powerKwFrom { get; set; } = ""; 
        public string powerHpFrom { get; set; } = ""; 
        public string cylinderCapacity { get; set; } = "";
    }
}
