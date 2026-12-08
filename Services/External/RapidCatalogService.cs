using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.AspNetCore.Http;
using EMP.Data;
using EMP.Models;

namespace EMP.Services.External;

public class RapidCatalogService : ICatalogService
{
    private readonly HttpClient _httpClient;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<RapidCatalogService> _logger;
    private readonly IMemoryCache _cache;
    private readonly IWebHostEnvironment _env;
    private readonly string _apiKey;
    private readonly string _apiHost;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public RapidCatalogService(
        HttpClient httpClient, 
        IConfiguration configuration, 
        ApplicationDbContext context,
        ILogger<RapidCatalogService> logger,
        IMemoryCache cache,
        IWebHostEnvironment env,
        IServiceScopeFactory serviceScopeFactory,
        IHttpContextAccessor httpContextAccessor)
    {
        _httpClient = httpClient;
        _context = context;
        _logger = logger;
        _cache = cache;
        _env = env;
        _serviceScopeFactory = serviceScopeFactory;
        _httpContextAccessor = httpContextAccessor;
        
        _apiKey = configuration["RapidApi:Key"] ?? "";
        _apiHost = configuration["RapidApi:Host"] ?? "";
        
        var baseUrl = configuration["RapidApi:BaseUrl"] ?? "https://auto-parts-catalog.p.rapidapi.com/";
        if (!baseUrl.EndsWith("/")) baseUrl += "/";
        
        _httpClient.BaseAddress = new Uri(baseUrl);
        
        _httpClient.DefaultRequestHeaders.Clear();
        _httpClient.DefaultRequestHeaders.Add("x-rapidapi-key", _apiKey);
        _httpClient.DefaultRequestHeaders.Add("x-rapidapi-host", _apiHost);
        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
    }

    public async Task<List<RapidApiManufacturerDto>> GetManufacturersAsync(int typeId = 1, int langId = 23, int countryId = 255)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        bool isSuperAdmin = user != null && user.IsInRole("SuperAdmin");

        string cacheKey = $"Manufacturers_Local_{typeId}_{(isSuperAdmin ? "SA" : "Regular")}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiManufacturerDto>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        _logger.LogInformation("Fetching Manufacturers from local database (TypeId: {TypeId})", typeId);
        
        var typeIdStr = typeId.ToString();
        var searchStart = typeIdStr + ",%";
        var searchEnd = "%," + typeIdStr;
        var searchMiddle = "%," + typeIdStr + ",%";

        var query = _context.Manufacturers.AsQueryable();
        if (isSuperAdmin)
        {
            query = query.Where(m => m.IsActive == true || m.IsActive == null);
        }
        else
        {
            query = query.Where(m => m.IsActive == true);
        }

        var manufacturers = await query
            .Where(m => (m.VehicleTypeIds == null || m.VehicleTypeIds == "" || 
                    m.VehicleTypeIds == typeIdStr ||
                    EF.Functions.Like(m.VehicleTypeIds, searchStart) ||
                    EF.Functions.Like(m.VehicleTypeIds, searchEnd) ||
                    EF.Functions.Like(m.VehicleTypeIds, searchMiddle)))
            .OrderByDescending(m => m.IsPopular)
            .ThenBy(m => m.CompanyName)
            .Select(m => new RapidApiManufacturerDto { 
                Id = m.ManufacturerOldId ?? 0, 
                Name = m.CompanyName,
                LogoPath = m.LogoPath,
                IsPopular = m.IsPopular
            })
            .ToListAsync();

        _logger.LogInformation("Found {Count} manufacturers from DB for TypeId: {TypeId}", manufacturers.Count, typeId);

        if (manufacturers.Any())
        {
            _cache.Set(cacheKey, manufacturers, TimeSpan.FromHours(24));
            return manufacturers;
        }

        // Eğer veritabanı boşsa (yeni kurulum vb.), API'den çekmeyi dene
        try 
        {
            var url = $"brands/type-id/{typeId}/lang-id/{langId}/country-filter-id/{countryId}";
            _logger.LogInformation("Local database empty, calling RapidAPI: {Url}", url);
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var data = JsonSerializer.Deserialize<List<RapidApiManufacturerDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data != null && data.Any()) 
                {
                    _ = SyncManufacturersAsync(typeId, data);
                    // Filtrelenmiş veya API'den dönen verileri filtreleyerek cache'le/döndür
                    var filteredData = isSuperAdmin 
                        ? data 
                        : data.Where(d => d.IsPopular || true).ToList(); // API default is usually active, database will sync.
                    return data;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching manufacturers from API fallback");
        }

        return manufacturers;
    }

    public async Task<List<RapidApiModelDto>> GetModelsAsync(int manufacturerId, int typeId = 1, int langId = 23, int countryId = 255)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        bool isSuperAdmin = user != null && user.IsInRole("SuperAdmin");

        var manufacturer = await _context.Manufacturers.FirstOrDefaultAsync(m => m.ManufacturerOldId == manufacturerId);
        if (manufacturer != null && manufacturer.IsActive != true && !isSuperAdmin)
        {
            return new List<RapidApiModelDto>();
        }

        string cacheKey = $"Models_Local_{manufacturerId}_{typeId}_{(isSuperAdmin ? "SA" : "Regular")}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiModelDto>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        _logger.LogInformation("Fetching Models from local database (ManufacturerId: {ManufacturerId})", manufacturerId);
        
        var query = _context.VehicleModels.AsQueryable();
        if (!isSuperAdmin)
        {
            query = query.Where(m => m.IsActive == true);
        }

        var models = await query
            .Where(m => m.ManufacturerOldId == manufacturerId && m.VehicleTypeId == typeId)
            .OrderBy(m => m.ModelName)
            .ToListAsync();

        if (models.Any() || (manufacturer != null && manufacturer.ModelsSynced == true))
        {
            var result = models.Select(m => {
                string displayName = m.ModelName ?? "Bilinmeyen Model";
                if (m.ModelYearFrom.HasValue)
                {
                    string from = m.ModelYearFrom.Value.ToString("MM.yyyy");
                    string to = m.ModelYearTo.HasValue ? m.ModelYearTo.Value.ToString("MM.yyyy") : "";
                    displayName += string.IsNullOrEmpty(to) ? $" {from} -" : $" {from} - {to}";
                }
                else if (!string.IsNullOrEmpty(m.ProductionYears))
                {
                    displayName += $" {m.ProductionYears}";
                }

                return new RapidApiModelDto { 
                    Id = m.ModelOldId ?? 0, 
                    Name = displayName,
                    ModelYearFrom = m.ModelYearFrom?.ToString("MM.yyyy"),
                    ModelYearTo = m.ModelYearTo?.ToString("MM.yyyy")
                };
            }).ToList();

            _cache.Set(cacheKey, result, TimeSpan.FromHours(24));
            return result;
        }

        // Eğer veritabanı boşsa API'den çek
        try 
        {
            var url = $"models/list/type-id/{typeId}/manufacturer-id/{manufacturerId}/lang-id/{langId}/country-filter-id/{countryId}";
            _logger.LogInformation("Local database empty for models, calling RapidAPI: {Url}", url);
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var wrapper = JsonSerializer.Deserialize<RapidApiModelResponse>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                
                if (manufacturer != null)
                {
                    manufacturer.ModelsSynced = true;
                    await _context.SaveChangesAsync();
                }

                if (wrapper?.Models != null && wrapper.Models.Any()) 
                {
                    _ = SyncModelsAsync(manufacturerId, typeId, wrapper.Models);
                    return wrapper.Models;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching models from API fallback");
        }

        return new List<RapidApiModelDto>();
    }

    public async Task<List<RapidApiEngineDto>> GetEnginesAsync(int modelId, int manufacturerId, int typeId = 1, int langId = 23, int countryId = 255)
    {
        string cacheKey = $"Engines_Local_{modelId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiEngineDto>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        _logger.LogInformation("Fetching Engines from local database (ModelId: {ModelId})", modelId);
        var engines = await _context.Vehicles
            .Where(e => e.ModelOldId == modelId)
            .OrderBy(e => e.EngineDesc)
            .Select(e => new RapidApiEngineDto { 
                Id = e.VehicleOldId ?? 0, 
                Name = e.EngineDesc ?? e.EShortName ?? "Bilinmeyen Motor",
                PowerHpFrom = e.Hpower,
                PowerKwFrom = e.KWPower,
                EngCodes = e.EngineType,
                FuelType = e.FuelType,
                BodyType = e.BodyType,
                DriveType = e.DriveType,
                CapacityTech = e.CapacityTech,
                NumberOfCylinders = e.NumberOfCylinders,
                NumberOfValves = e.NumberOfValves,
                ConstructionIntervalStart = e.ConstructionIntervalStart,
                ConstructionIntervalEnd = e.ConstructionIntervalEnd
            }).ToListAsync();

        var model = await _context.VehicleModels.FirstOrDefaultAsync(m => m.ModelOldId == modelId);

        if (engines.Any() || (model != null && model.EnginesSynced == true))
        {
            _cache.Set(cacheKey, engines, TimeSpan.FromHours(24));
            return engines;
        }

        // Eğer veritabanı boşsa API'den çek
        try 
        {
            var url = $"types/type-id/{typeId}/list-vehicles-types/{modelId}/lang-id/{langId}/country-filter-id/{countryId}";
            _logger.LogInformation("Local database empty for engines, calling RapidAPI: {Url}", url);
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var wrapper = JsonSerializer.Deserialize<RapidApiEngineResponse>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                
                if (model != null)
                {
                    model.EnginesSynced = true;
                    await _context.SaveChangesAsync();
                }

                if (wrapper?.Engines != null && wrapper.Engines.Any()) 
                {
                    await SyncEnginesAsync(modelId, manufacturerId, wrapper.Engines);
                    return wrapper.Engines;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching engines from API fallback");
        }

        return engines;
    }

    public async Task<List<RapidApiArticleDto>> GetArticlesForVehicleAsync(int carId, int langId = 23, int countryId = 255)
    {
        string cacheKey = $"ArticlesForVehicle_Local_{carId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleDto>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        _logger.LogInformation("Fetching Articles for Vehicle {CarId} from local database", carId);
        var articles = await _context.ProductVehicleCompats
            .Include(c => c.Product)
            .Include(c => c.Vehicle)
            .Include(c => c.Model)
            .Where(c => ((c.Vehicle != null && c.Vehicle.VehicleOldId == carId) || (c.Model != null && c.Model.ModelOldId == carId)) && c.Product != null)
            .Select(c => new RapidApiArticleDto { 
                ArticleNumber = c.Product!.ProductNumber ?? "",
                BrandName = c.Product.BrandName ?? "",
                GenericArticleName = c.Product.ProductName
            }).ToListAsync();

        if (articles.Any())
        {
            _cache.Set(cacheKey, articles, TimeSpan.FromHours(6));
            return articles;
        }

        // Eğer yerel veri yoksa API'den çek
        try 
        {
            var url = $"articles/list/car-id/{carId}/lang-id/{langId}/country-filter-id/{countryId}";
            _logger.LogInformation("Local compatibility data empty for Vehicle {CarId}, calling RapidAPI: {Url}", carId, url);
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<RapidApiArticleLookupResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result?.Articles != null && result.Articles.Any()) 
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(2)); 
                    // Sıfırdan veri çekme talebi olduğu için gelen verileri DB'ye senkronize et
                    _ = SyncArticlesToDbAsync(carId, result.Articles);
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching articles for vehicle from API fallback");
        }

        return articles;
    }

    public async Task<List<RapidApiArticleSpecificationDto>> GetVehicleCriteriaAsync(int vehicleId, int typeId = 1, int langId = 23, int countryFilterId = 255)
    {
        string cacheKey = $"VehicleCriteria_{vehicleId}_{typeId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleSpecificationDto>? cachedData)) return cachedData!;

        try
        {
            var url = $"types/selecting-all-criteria-for-spare-parts-of-a-passenger-car-using-an-olap-query/type-id/{typeId}/lang-id/{langId}/country-filter-id/{countryFilterId}/vehicle-id/{vehicleId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);
            
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("vehicle_criteria", $"criteria_v{vehicleId}.json", jsonContent);

                var data = JsonSerializer.Deserialize<List<RapidApiArticleSpecificationDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data != null)
                {
                    _cache.Set(cacheKey, data, TimeSpan.FromHours(24));
                    return data;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetVehicleCriteriaAsync for VehicleId: {VehicleId}", vehicleId);
        }

        return new List<RapidApiArticleSpecificationDto>();
    }

    public async Task<List<RapidApiDiagramCoordinateDto>> GetDiagramCoordinatesAsync(int articleId)
    {
        string cacheKey = $"DiagramCoordinates_{articleId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiDiagramCoordinateDto>? cachedData)) return cachedData!;

        try
        {
            var url = $"articles/selecting-item-coordinators-on-the-parts-diagram-image-for-the-parts-list/article-id/{articleId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);
            
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("diagrams", $"coords_a{articleId}.json", jsonContent);

                var data = JsonSerializer.Deserialize<List<RapidApiDiagramCoordinateDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data != null)
                {
                    _cache.Set(cacheKey, data, TimeSpan.FromHours(24));
                    return data;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetDiagramCoordinatesAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiDiagramCoordinateDto>();
    }

    public async Task<List<RapidApiArticlePartDto>> GetArticlePartsAsync(int articleId, int langId = 23, int countryFilterId = 255)
    {
        string cacheKey = $"ArticleParts_{articleId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticlePartDto>? cachedData)) return cachedData!;

        try
        {
            var url = $"articles/list-of-parts-for-article/article-id/{articleId}/lang-id/{langId}/country-filter-id/{countryFilterId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);
            
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("kits", $"parts_a{articleId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiArticlePartResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(12));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticlePartsAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiArticlePartDto>();
    }

    public async Task<List<RapidApiArticleMediaDto>> GetArticleMediaAsync(int articleId, int langId = 23)
    {
        string cacheKey = $"ArticleMedia_{articleId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleMediaDto>? cachedData)) return cachedData!;

        try
        {
            var url = $"articles/article-all-media-info?articleId={articleId}&langId={langId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);
            
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("media", $"media_a{articleId}.json", jsonContent);

                var data = JsonSerializer.Deserialize<List<RapidApiArticleMediaDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data != null)
                {
                    _cache.Set(cacheKey, data, TimeSpan.FromHours(24));
                    return data;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticleMediaAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiArticleMediaDto>();
    }

    public async Task<List<RapidApiArticleMediaDto>> GetArticleMediaPostAsync(int articleId, int langId = 23)
    {
        string cacheKey = $"ArticleMediaPost_{articleId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleMediaDto>? cachedData)) return cachedData!;

        try
        {
            var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("langId", langId.ToString()),
                new KeyValuePair<string, string>("articleId", articleId.ToString())
            });

            var url = "articles/article-all-media-info";
            _logger.LogInformation("Calling RapidAPI POST: {Url} with ArticleId: {ArticleId}", url, articleId);
            
            var response = await _httpClient.PostAsync(url, content);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("media", $"media_post_a{articleId}.json", jsonContent);

                var data = JsonSerializer.Deserialize<List<RapidApiArticleMediaDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data != null)
                {
                    _cache.Set(cacheKey, data, TimeSpan.FromHours(24));
                    return data;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticleMediaPostAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiArticleMediaDto>();
    }

    public async Task<List<RapidApiArticleListItemDto>> GetCrossReferencesAsync(int articleId, int langId = 23)
    {
        string cacheKey = $"CrossReferences_{articleId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleListItemDto>? cachedData)) return cachedData!;

        try
        {
            var url = $"artlookup/select-article-cross-references/article-id/{articleId}/lang-id/{langId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);
            
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("cross_references", $"refs_a{articleId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiArticleListResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(12));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCrossReferencesAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiArticleListItemDto>();
    }

    public async Task<List<RapidApiArticleListItemDto>> GetCrossReferencesOENumberAsync(int articleId, int langId = 23)
    {
        string cacheKey = $"CrossReferencesOE_{articleId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleListItemDto>? cachedData)) return cachedData!;

        try
        {
            var url = $"artlookup/select-article-cross-references-partial-match?langId={langId}&articleId={articleId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);
            
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("cross_references", $"oe_refs_a{articleId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiArticleListResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(12));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCrossReferencesOENumberAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiArticleListItemDto>();
    }

    public async Task<List<RapidApiEquivalentOemDto>> GetEquivalentOemNumbersAsync(string articleOemNo, int langId = 23)
    {
        string cacheKey = $"EquivalentOem_{articleOemNo}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiEquivalentOemDto>? cachedData)) return cachedData!;

        try
        {
            var url = "articles-oem/all-equal-oem-no";
            _logger.LogInformation("Calling RapidAPI POST: {Url} for OemNo: {OemNo}", url, articleOemNo);

            var formData = new Dictionary<string, string>
            {
                { "langId", langId.ToString() },
                { "articleOemNo", articleOemNo }
            };

            var content = new FormUrlEncodedContent(formData);
            var response = await _httpClient.PostAsync(url, content);

            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                
                var safeOemNo = new string(articleOemNo.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
                _ = SaveJsonToFileAsync("cross_references", $"equiv_oem_{safeOemNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<List<RapidApiEquivalentOemDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetEquivalentOemNumbersAsync for OemNo: {OemNo}", articleOemNo);
        }

        return new List<RapidApiEquivalentOemDto>();
    }

    public async Task<List<RapidApiCrossReferenceOemDto>> GetCrossReferencesThroughOemNumbersAsync(int articleId, int supplierId, int langId = 23)
    {
        string cacheKey = $"CrossRefThroughOem_{articleId}_{supplierId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiCrossReferenceOemDto>? cachedData)) return cachedData!;

        try
        {
            var url = $"artlookup/search-for-cross-references-through-oem-numbers-by-article-id?articleId={articleId}&supplierId={supplierId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("cross_references", $"cross_ref_through_oem_a{articleId}_s{supplierId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCrossReferenceOemListResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(12));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCrossReferencesThroughOemNumbersAsync for ArticleId: {ArticleId}, SupplierId: {SupplierId}", articleId, supplierId);
        }

        return new List<RapidApiCrossReferenceOemDto>();
    }

    public async Task<List<RapidApiCrossReferenceOemDto>> GetCrossReferencesThroughOemNumbersPostAsync(string articleNo, int supplierId, int langId = 23)
    {
        string safeArticleNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"CrossRefThroughOemPost_{safeArticleNo}_{supplierId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiCrossReferenceOemDto>? cachedData)) return cachedData!;

        try
        {
            var url = "artlookup/search-for-cross-references-through-oem-numbers";
            _logger.LogInformation("Calling RapidAPI: {Url} with POST", url);

            var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("articleNo", articleNo),
                new KeyValuePair<string, string>("supplierId", supplierId.ToString())
            });

            var response = await _httpClient.PostAsync(url, content);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("cross_references", $"cross_ref_through_oem_post_a{safeArticleNo}_s{supplierId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCrossReferenceOemListResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(12));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCrossReferencesThroughOemNumbersPostAsync for ArticleNo: {ArticleNo}, SupplierId: {SupplierId}", articleNo, supplierId);
        }

        return new List<RapidApiCrossReferenceOemDto>();
    }

    public async Task<RapidApiVinCheckResponseDto?> CheckVinAsync(string vinNo)
    {
        string safeVinNo = vinNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"VinCheck_{safeVinNo}";
        if (_cache.TryGetValue(cacheKey, out RapidApiVinCheckResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"vin/tecdoc-vin-check/{vinNo}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("vin_checks", $"vin_check_{safeVinNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiVinCheckResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromDays(1));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in CheckVinAsync for VinNo: {VinNo}", vinNo);
        }

        return null;
    }

    public async Task<RapidApiVinDecoderV1Dto?> DecodeVinV1Async(string vinNo)
    {
        string safeVinNo = vinNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"VinDecoderV1_{safeVinNo}";
        if (_cache.TryGetValue(cacheKey, out RapidApiVinDecoderV1Dto? cachedData)) return cachedData;

        try
        {
            var url = $"vin/decoder-v1/{vinNo}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("vin_checks", $"vin_decoder_v1_{safeVinNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiVinDecoderV1Dto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromDays(1));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in DecodeVinV1Async for VinNo: {VinNo}", vinNo);
        }

        return null;
    }

    public async Task<RapidApiVinDecoderV2Dto?> DecodeVinV2Async(string vinNo)
    {
        string safeVinNo = vinNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"VinDecoderV2_{safeVinNo}";
        if (_cache.TryGetValue(cacheKey, out RapidApiVinDecoderV2Dto? cachedData)) return cachedData;

        try
        {
            var url = $"vin/decoder-v2/{vinNo}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("vin_checks", $"vin_decoder_v2_{safeVinNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiVinDecoderV2Dto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromDays(1));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in DecodeVinV2Async for VinNo: {VinNo}", vinNo);
        }

        return null;
    }

    public async Task<List<RapidApiVinDecoderV3SectionDto>> DecodeVinV3Async(string vinNo)
    {
        string safeVinNo = vinNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"VinDecoderV3_{safeVinNo}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiVinDecoderV3SectionDto>? cachedData)) return cachedData!;

        try
        {
            var url = $"vin/decoder-v3/{vinNo}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("vin_checks", $"vin_decoder_v3_{safeVinNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<List<RapidApiVinDecoderV3SectionDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromDays(1));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in DecodeVinV3Async for VinNo: {VinNo}", vinNo);
        }

        return new List<RapidApiVinDecoderV3SectionDto>();
    }

    public async Task<RapidApiVinAllInOneParsedResponseDto?> DecodeVinAllInOneAsync(string vinNo)
    {
        string safeVinNo = vinNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"VinAllInOne_{safeVinNo}";
        if (_cache.TryGetValue(cacheKey, out RapidApiVinAllInOneParsedResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"vin/decoder-v5/{vinNo}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("vin_checks", $"vin_all_in_one_{safeVinNo}.json", jsonContent);

                var wrapper = JsonSerializer.Deserialize<RapidApiVinAllInOneResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (wrapper != null)
                {
                    var parsed = new RapidApiVinAllInOneParsedResponseDto();

                    if (!string.IsNullOrEmpty(wrapper.VinData1?.Content))
                        parsed.V1 = JsonSerializer.Deserialize<RapidApiVinDecoderV1Dto>(wrapper.VinData1.Content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (!string.IsNullOrEmpty(wrapper.VinData2?.Content))
                        parsed.V2 = JsonSerializer.Deserialize<RapidApiVinDecoderV2Dto>(wrapper.VinData2.Content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (!string.IsNullOrEmpty(wrapper.VinData3?.Content))
                        parsed.V3 = JsonSerializer.Deserialize<List<RapidApiVinDecoderV3SectionDto>>(wrapper.VinData3.Content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    _cache.Set(cacheKey, parsed, TimeSpan.FromDays(1));
                    return parsed;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in DecodeVinAllInOneAsync for VinNo: {VinNo}", vinNo);
        }

        return null;
    }

    public async Task<RapidApiDeprecatedArticleListResponseDto?> SearchAnalogSparePartsByArticleNoAsync(string articleNo, int langId = 23)
    {
        string safeArticleNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"SearchAnalogSpareParts_{safeArticleNo}_{langId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiDeprecatedArticleListResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"artlookup/search-for-analog-spare-parts-by-the-articles-numbers/lang-id/{langId}/articleNo/{Uri.EscapeDataString(articleNo)}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"analog_spare_parts_a{safeArticleNo}_l{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiDeprecatedArticleListResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SearchAnalogSparePartsByArticleNoAsync for ArticleNo: {ArticleNo}, LangId: {LangId}", articleNo, langId);
        }

        return null;
    }

    public async Task<RapidApiCrossReferenceResponseDto?> GetCrossReferencesByArticleNoAsync(string articleNo, int supplierId)
    {
        string safeArticleNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"CrossReferencesByArticleNo_{safeArticleNo}_{supplierId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiCrossReferenceResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"artlookup/search-for-cross-references-through-oem-numbers/article-no/{Uri.EscapeDataString(articleNo)}/supplierId/{supplierId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"cross_references_a{safeArticleNo}_s{supplierId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCrossReferenceResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCrossReferencesByArticleNoAsync for ArticleNo: {ArticleNo}, SupplierId: {SupplierId}", articleNo, supplierId);
        }

        return null;
    }

    public async Task<RapidApiSearchByArticleNoResponseDto?> SearchArticlesByArticleNoAsync(string articleNo, int langId = 23)
    {
        string safeArticleNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"SearchArticlesByArticleNo_{safeArticleNo}_{langId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiSearchByArticleNoResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"articles/search-by-article-no?articleNo={Uri.EscapeDataString(articleNo)}&langId={langId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"search_by_article_no_a{safeArticleNo}_l{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiSearchByArticleNoResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SearchArticlesByArticleNoAsync for ArticleNo: {ArticleNo}, LangId: {LangId}", articleNo, langId);
        }

        return null;
    }

    public async Task<RapidApiSearchByArticleNoResponseDto?> SearchArticlesByArticleNoAndSupplierIdAsync(string articleNo, int supplierId, int langId = 23)
    {
        string safeArticleNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"SearchArticlesByArticleNoAndSupplier_{safeArticleNo}_{supplierId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiSearchByArticleNoResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"articles/search-by-articles-no-supplier-id?articleNo={Uri.EscapeDataString(articleNo)}&supplierId={supplierId}&langId={langId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"search_by_article_no_supplier_a{safeArticleNo}_s{supplierId}_l{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiSearchByArticleNoResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SearchArticlesByArticleNoAndSupplierIdAsync for ArticleNo: {ArticleNo}, SupplierId: {SupplierId}, LangId: {LangId}", articleNo, supplierId, langId);
        }

        return null;
    }

    public async Task<List<RapidApiOemSearchResultDto>> SearchArticlesByOemAsync(string oemNo, int langId = 23)
    {
        string safeOemNo = oemNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"SearchArticlesByOem_{safeOemNo}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiOemSearchResultDto>? cachedData)) return cachedData;

        try
        {
            var url = $"articles-oem/search-by-article-oem-no?articleOemNo={Uri.EscapeDataString(oemNo)}&langId={langId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"search_by_oem_o{safeOemNo}_l{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<List<RapidApiOemSearchResultDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SearchArticlesByOemAsync for OemNo: {OemNo}, LangId: {LangId}", oemNo, langId);
        }

        return new List<RapidApiOemSearchResultDto>();
    }

    public async Task<RapidApiSearchArticlesByArticleNoV2ResponseDto?> SearchArticlesByArticleNoV2Async(string articleNo, string articleType = "ArticleNumber", int langId = 23)
    {
        string safeArticleNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"SearchArticlesByArticleNoV2_{safeArticleNo}_{articleType}_{langId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiSearchArticlesByArticleNoV2ResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"artlookup/search-articles-by-article-no?articleNo={Uri.EscapeDataString(articleNo)}&articleType={articleType}&langId={langId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"search_articles_v2_a{safeArticleNo}_t{articleType}_l{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiSearchArticlesByArticleNoV2ResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SearchArticlesByArticleNoV2Async for ArticleNo: {ArticleNo}, Type: {Type}", articleNo, articleType);
        }

        return null;
    }

    public async Task<JsonElement?> GetOemPartsByVehicleIdAsync(int typeId, int vehicleId, string searchParam, int langId = 23)
    {
        string cacheKey = $"OemPartsByVehicle_{typeId}_{vehicleId}_{searchParam}_{langId}";
        if (_cache.TryGetValue(cacheKey, out JsonElement? cachedData)) return cachedData;

        try
        {
            var url = $"articles-oem/selecting-oem-parts-vehicle-modification-description-product-group/type-id/{typeId}/vehicle-id/{vehicleId}/lang-id/{langId}/search-param/{Uri.EscapeDataString(searchParam)}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"oem_parts_v{vehicleId}_t{typeId}_p{searchParam}.json", jsonContent);

                var result = JsonSerializer.Deserialize<JsonElement>(jsonContent);
                _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                return result;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetOemPartsByVehicleIdAsync for VehicleId: {VehicleId}, Param: {Param}", vehicleId, searchParam);
        }

        return null;
    }

    public async Task<RapidApiCompatibleCarsByArticleNoResponseDto?> GetCompatibleCarsByArticleNoAsync(string articleNo, int typeId = 1, int langId = 23, int countryFilterId = 255)
    {
        string safeArticleNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"CompatibleCarsByArticleNo_{safeArticleNo}_{typeId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiCompatibleCarsByArticleNoResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"articles/get-compatible-cars-by-article-number/type-id/{typeId}?articleNo={Uri.EscapeDataString(articleNo)}&langId={langId}&countryFilterId={countryFilterId}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"compatible_cars_a{safeArticleNo}_t{typeId}_c{countryFilterId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCompatibleCarsByArticleNoResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCompatibleCarsByArticleNoAsync for ArticleNo: {ArticleNo}, Type: {Type}", articleNo, typeId);
        }

        return null;
    }

    public async Task<RapidApiAnalogSparePartsResponseDto?> GetAnalogSparePartsByOemNoAsync(string oemNo)
    {
        string safeOemNo = oemNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"AnalogSparePartsByOem_{safeOemNo}";
        if (_cache.TryGetValue(cacheKey, out RapidApiAnalogSparePartsResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"artlookup/search-for-analogue-of-spare-parts-by-oem-number/article-oem-no/{Uri.EscapeDataString(oemNo)}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"analog_parts_o{safeOemNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiAnalogSparePartsResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetAnalogSparePartsByOemNoAsync for OemNo: {OemNo}", oemNo);
        }

        return null;
    }

    public async Task<RapidApiOemCrossReferenceResponseDto?> GetOemCrossReferencesByOemNoAsync(string oemNo)
    {
        string safeOemNo = oemNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"OemCrossReferencesByOem_{safeOemNo}";
        if (_cache.TryGetValue(cacheKey, out RapidApiOemCrossReferenceResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"artlookup/search-for-the-oem-cross-references-through-aftermarket-parts-references/article-oem-no/{Uri.EscapeDataString(oemNo)}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"oem_cross_o{safeOemNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiOemCrossReferenceResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetOemCrossReferencesByOemNoAsync for OemNo: {OemNo}", oemNo);
        }

        return null;
    }

    public async Task<List<RapidApiOemVehicleDto>> GetVehiclesByOemNoAsync(string articleOemNo, int manufacturerId, int typeId = 1, int langId = 23, int countryFilterId = 255)
    {
        string safeOemNo = articleOemNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"VehiclesByOem_{safeOemNo}_{manufacturerId}_{typeId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiOemVehicleDto>? cachedData)) return cachedData ?? new();

        try
        {
            var url = $"articles-oem/selecting-a-list-of-cars-for-oem-part-number/type-id/{typeId}/lang-id/{langId}/country-filter-id/{countryFilterId}/manufacturer-id/{manufacturerId}/article-oem-no/{Uri.EscapeDataString(articleOemNo)}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"oem_vehicles_o{safeOemNo}_m{manufacturerId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<List<RapidApiOemVehicleDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetVehiclesByOemNoAsync for OemNo: {OemNo}, Manufacturer: {Manufacturer}", articleOemNo, manufacturerId);
        }

        return new();
    }

    public async Task<RapidApiArticleDetailsByNoResponseDto?> GetArticleDetailsByNoAsync(string articleNo, int typeId = 1, int langId = 23, int countryFilterId = 255)
    {
        string safeArticleNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"ArticleDetailsByNo_{safeArticleNo}_{typeId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiArticleDetailsByNoResponseDto? cachedData)) return cachedData;

        try
        {
            var url = $"articles/article-number-details/type-id/{typeId}?langId={langId}&countryFilterId={countryFilterId}&articleNo={Uri.EscapeDataString(articleNo)}";
            _logger.LogInformation("Calling RapidAPI: {Url}", url);

            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("deprecated", $"article_details_no_{safeArticleNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiArticleDetailsByNoResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticleDetailsByNoAsync for ArticleNo: {ArticleNo}", articleNo);
        }

        return null;
    }

    public async Task<RapidApiSearchArticlesByArticleNoV2ResponseDto?> SearchCrossNumbersAsync(string articleNo, string articleType = "ArticleNumber", int langId = 23)
    {
        string safeNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"SearchCrossNumbers_{safeNo}_{articleType}_{langId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiSearchArticlesByArticleNoV2ResponseDto? cachedData)) return cachedData;

        try
        {
            var url = "articles/search-for-cross-numbers";
            _logger.LogInformation("Calling RapidAPI (POST): {Url}", url);

            var formData = new Dictionary<string, string>
            {
                { "langId", langId.ToString() },
                { "articleNo", articleNo },
                { "articleType", articleType }
            };

            var content = new FormUrlEncodedContent(formData);
            var response = await _httpClient.PostAsync(url, content);

            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("others", $"cross_numbers_{safeNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiSearchArticlesByArticleNoV2ResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SearchCrossNumbersAsync for ArticleNo: {ArticleNo}", articleNo);
        }

        return null;
    }

    public async Task<RapidApiCompatibleCarsByArticleNoResponseDto?> GetCompatibleCarsListByArticleNoPostAsync(string articleNo, int supplierId, int typeId = 1, int langId = 23, int countryFilterId = 255)
    {
        string safeNo = articleNo.Replace("/", "_").Replace(" ", "_");
        string cacheKey = $"CompatibleCarsPost_{safeNo}_{supplierId}_{typeId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiCompatibleCarsByArticleNoResponseDto? cachedData)) return cachedData;

        try
        {
            var url = "articles/get-compatible-cars-by-article-number";
            _logger.LogInformation("Calling RapidAPI (POST): {Url}", url);

            var formData = new Dictionary<string, string>
            {
                { "typeId", typeId.ToString() },
                { "langId", langId.ToString() },
                { "countryFilterId", countryFilterId.ToString() },
                { "articleNo", articleNo },
                { "supplierId", supplierId.ToString() }
            };

            var content = new FormUrlEncodedContent(formData);
            var response = await _httpClient.PostAsync(url, content);

            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("others", $"compatible_cars_post_{safeNo}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCompatibleCarsByArticleNoResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCompatibleCarsListByArticleNoPostAsync for ArticleNo: {ArticleNo}", articleNo);
        }

        return null;
    }

    public async Task<List<RapidApiArticleDto>> SearchArticlesByNumberAsync(string articleNumber, int langId = 23)
    {
        string cacheKey = $"SearchArticle_{articleNumber}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleDto>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        try 
        {
            var url = $"articles/search-by-article-no?articleNo={Uri.EscapeDataString(articleNumber)}&langId={langId}";
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("search_articles", $"number_{articleNumber}_{langId}.json", jsonContent);
                var result = JsonSerializer.Deserialize<RapidApiArticleLookupResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result?.Articles != null && result.Articles.Any()) 
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(2));
                    // Genel aramadan gelen verileri de DB'ye senkronize et
                    _ = SyncArticlesToDbAsync(0, result.Articles);
                    return result.Articles;
                }
            }
            else
            {
                _logger.LogWarning("RapidAPI SearchArticlesByNumberAsync failed with status {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception occurred while calling RapidAPI SearchArticlesByNumberAsync");
        }

        _logger.LogInformation("Falling back to local database for SearchArticlesByNumber {ArticleNumber}", articleNumber);
        string cleaned = articleNumber.Replace(" ", "").Replace("-", "").ToUpper();
        return await _context.Products
            .Where(p => p.ProductNumber != null && p.ProductNumber.Contains(cleaned))
            .Select(p => new RapidApiArticleDto { 
                ArticleNumber = p.ProductNumber ?? "",
                BrandName = p.BrandName ?? "",
                GenericArticleName = p.ProductName
            }).ToListAsync();
    }

    public async Task<List<int>> GetCompatibleVehiclesForArticleAsync(int articleId, int langId = 23, int countryId = 255)
    {
        string cacheKey = $"CompatibleVehicles_{articleId}_{langId}_{countryId}";
        if (_cache.TryGetValue(cacheKey, out List<int>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        try 
        {
            var url = $"getArticleVehicles?articleId={articleId}&langId={langId}&countryFilterId={countryId}";
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("article_vehicles", $"article_{articleId}_{langId}.json", jsonContent);
                var data = JsonSerializer.Deserialize<List<int>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data != null) 
                {
                    _cache.Set(cacheKey, data, TimeSpan.FromHours(12));
                    return data;
                }
            }
            else
            {
                _logger.LogWarning("RapidAPI GetCompatibleVehiclesForArticleAsync failed with status {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception occurred while calling RapidAPI GetCompatibleVehiclesForArticleAsync");
        }

        _logger.LogInformation("Falling back to local database for Compatible Vehicles for Article {ArticleId}", articleId);
        
        var localCompats = await _context.ProductVehicleCompats
            .Include(c => c.Vehicle)
            .Where(c => c.Product != null && c.Product.ProductId == articleId && c.Vehicle != null && c.Vehicle.VehicleOldId != null)
            .Select(c => c.Vehicle!.VehicleOldId!.Value)
            .ToListAsync();
        
        return localCompats;
    }

    public async Task<List<RapidApiCategoryDto>> GetCategoriesAsync(int? brandId, int? modelId, int? vehicleId, int typeId = 1, int langId = 23, int countryId = 255)
    {
        int targetId = vehicleId ?? modelId ?? 0;
        
        string cacheKey = $"Categories_Hierarchical_{targetId}_{typeId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiCategoryDto>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        try 
        {
            if (targetId > 0)
            {
                _logger.LogInformation("Fetching Category Tree (Variant 1) for TargetId {TargetId}", targetId);
                var variant1List = await GetCategoriesByVehicleAsync(targetId, typeId, langId);
                if (variant1List != null && variant1List.Any())
                {
                    var resultList = new List<RapidApiCategoryDto>();
                    var seenIds = new HashSet<int>();

                    foreach (var cat in variant1List)
                    {
                        // Level 1
                        if (cat.CategoryId1.HasValue && cat.CategoryId1.Value > 0 && !seenIds.Contains(cat.CategoryId1.Value))
                        {
                            resultList.Add(new RapidApiCategoryDto
                            {
                                Id = cat.CategoryId1.Value,
                                Name = cat.CategoryName1 ?? $"Kategori {cat.CategoryId1}",
                                ParentId = null,
                                HasChildren = true
                            });
                            seenIds.Add(cat.CategoryId1.Value);
                        }

                        // Level 2
                        if (cat.CategoryId2.HasValue && cat.CategoryId2.Value > 0 && cat.CategoryId1.HasValue && !seenIds.Contains(cat.CategoryId2.Value))
                        {
                            resultList.Add(new RapidApiCategoryDto
                            {
                                Id = cat.CategoryId2.Value,
                                Name = cat.CategoryName2 ?? $"Alt Kategori {cat.CategoryId2}",
                                ParentId = cat.CategoryId1.Value,
                                HasChildren = cat.CategoryId3.HasValue
                            });
                            seenIds.Add(cat.CategoryId2.Value);
                        }

                        // Level 3
                        if (cat.CategoryId3.HasValue && cat.CategoryId3.Value > 0 && cat.CategoryId2.HasValue && !seenIds.Contains(cat.CategoryId3.Value))
                        {
                            resultList.Add(new RapidApiCategoryDto
                            {
                                Id = cat.CategoryId3.Value,
                                Name = cat.CategoryName3 ?? $"Grup {cat.CategoryId3}",
                                ParentId = cat.CategoryId2.Value,
                                HasChildren = cat.CategoryId4.HasValue
                            });
                            seenIds.Add(cat.CategoryId3.Value);
                        }

                        // Level 4
                        if (cat.CategoryId4.HasValue && cat.CategoryId4.Value > 0 && cat.CategoryId3.HasValue && !seenIds.Contains(cat.CategoryId4.Value))
                        {
                            resultList.Add(new RapidApiCategoryDto
                            {
                                Id = cat.CategoryId4.Value,
                                Name = cat.CategoryName4 ?? $"Alt Grup {cat.CategoryId4}",
                                ParentId = cat.CategoryId3.Value,
                                HasChildren = false
                            });
                            seenIds.Add(cat.CategoryId4.Value);
                        }
                    }

                    if (resultList.Any())
                    {
                        _cache.Set(cacheKey, resultList, TimeSpan.FromHours(12));
                        return resultList;
                    }
                }
            }

            // Fallback to global category tree if Variant 1 returns empty
            _logger.LogInformation("Falling back to Global Category Tree for TypeId {TypeId}", typeId);
            var globalTree = await GetCategoryTreeAsync(typeId, langId);
            if (globalTree != null)
            {
                var flattenedList = new List<RapidApiCategoryDto>();
                foreach (var entry in globalTree)
                {
                    FlattenGlobalTree(entry.Value, null, flattenedList);
                }
                if (flattenedList.Any())
                {
                    _cache.Set(cacheKey, flattenedList, TimeSpan.FromHours(12));
                    return flattenedList;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting categories for hierarchical selection using Variant 1");
        }

        return new List<RapidApiCategoryDto>();
    }

    private void FlattenGlobalTree(RapidApiCategoryTreeDto node, int? parentId, List<RapidApiCategoryDto> result)
    {
        result.Add(new RapidApiCategoryDto 
        { 
            Id = node.CategoryId, 
            Name = node.CategoryName, 
            ParentId = parentId, 
            HasChildren = node.Children != null && node.Children.Any() 
        });

        if (node.Children != null)
        {
            foreach (var child in node.Children.Values)
            {
                FlattenGlobalTree(child, node.CategoryId, result);
            }
        }
    }

    private void FlattenCategoryTree(int id, RapidApiCategoryV3Dto node, int? parentId, List<RapidApiCategoryDto> result)
    {
        result.Add(new RapidApiCategoryDto 
        { 
            Id = id, 
            Name = node.Text, 
            ParentId = parentId, 
            HasChildren = node.Children != null && node.Children.Any() 
        });

        if (node.Children != null)
        {
            foreach (var child in node.Children)
            {
                int childId = int.TryParse(child.Key, out var cid) ? cid : 0;
                FlattenCategoryTree(childId, child.Value, id, result);
            }
        }
    }

    public async Task<List<RapidApiArticleDto>> GetArticlesForVehicleAndCategoryAsync(int vehicleId, int categoryId, int typeId = 1, int langId = 23, int countryId = 255)
    {
        string cacheKey = $"ArticlesV_C_{vehicleId}_{categoryId}_{langId}_{countryId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleDto>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        try 
        {
            // 1. Attempt to search by Generic Article ID (Product ID)
            var url = $"articles/list/type-id/{typeId}/car-id/{vehicleId}/product-id/{categoryId}/lang-id/{langId}/country-filter-id/{countryId}";
            _logger.LogInformation("Attempting to load articles by ProductId: {Url}", url);
            
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles_by_cat", $"v_{vehicleId}_c_{categoryId}_{langId}.json", jsonContent);
                var result = JsonSerializer.Deserialize<RapidApiArticleLookupResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                
                if (result?.Articles != null && result.Articles.Any()) 
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(2));
                    // API'den gelen verileri DB'ye senkronize et
                    _ = SyncArticlesToDbAsync(vehicleId, result.Articles);
                    return result.Articles;
                }
            }

            // 2. Fallback: If no articles found, attempt to load by Assembly Group ID (Category ID)
            _logger.LogWarning("No articles found with Product ID {CategoryId} for Vehicle {VehicleId}. Falling back to Category-based endpoint.", categoryId, vehicleId);
            var fallbackArticles = await GetArticlesByVehicleAndCategoryAsync(vehicleId, categoryId, typeId, langId);
            
            if (fallbackArticles != null && fallbackArticles.Any())
            {
                var mappedArticles = fallbackArticles.Select(a => new RapidApiArticleDto
                {
                    ArticleId = a.ArticleId,
                    ArticleNumber = a.ArticleNo,
                    ArticleNo = a.ArticleNo,
                    BrandName = a.SupplierName,
                    GenericArticleName = a.ArticleProductName,
                    ArticleProductName = a.ArticleProductName,
                    S3Image = a.S3Image,
                    SupplierId = a.SupplierId,
                    SupplierName = a.SupplierName
                }).ToList();

                _cache.Set(cacheKey, mappedArticles, TimeSpan.FromHours(2));
                // API'den gelen verileri DB'ye senkronize et
                _ = SyncArticlesToDbAsync(vehicleId, mappedArticles);
                return mappedArticles;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting articles for vehicle {VehicleId} and category {CategoryId}", vehicleId, categoryId);
        }

        return new List<RapidApiArticleDto>();
    }

    public async Task<List<RapidApiCriteriaDto>> GetArticleCriteriaAsync(int typeId, int productId, int vehicleId, int supplierId, int langId = 23, int countryId = 255)
    {
        string cacheKey = $"Criteria_{typeId}_{productId}_{vehicleId}_{supplierId}_{langId}_{countryId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiCriteriaDto>? cachedData) && cachedData != null)
        {
            return cachedData;
        }

        try 
        {
            var url = $"articles/selection-of-the-criteria-for-articles-and-vehicle/type-id/{typeId}/product-id/{productId}/car-id/{vehicleId}/supplier-id/{supplierId}/lang-id/{langId}/country-filter-id/{countryId}";
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("criteria", $"t{typeId}_p{productId}_v{vehicleId}_s{supplierId}.json", jsonContent);
                var data = JsonSerializer.Deserialize<List<RapidApiCriteriaDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data != null) 
                {
                    _cache.Set(cacheKey, data, TimeSpan.FromHours(24));
                    return data;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting criteria for productId {ProductId}", productId);
        }

        return new List<RapidApiCriteriaDto>();
    }

    public async Task<List<RapidApiArticleDto>> GetOemsByArticleIdsAsync(List<int> articleIds)
    {
        if (articleIds == null || !articleIds.Any()) return new List<RapidApiArticleDto>();

        string cacheKey = $"OEMs_{string.Join("_", articleIds)}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleDto>? cachedData)) return cachedData!;

        try
        {
            var requestBody = new { articleIds = articleIds };
            var response = await _httpClient.PostAsJsonAsync("articles/get-oems-by-list-of-articles-ids", requestBody);
            
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("oem_details", $"oem_{string.Join("_", articleIds.Take(3))}.json", jsonContent);
                
                var result = JsonSerializer.Deserialize<RapidApiOemResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result?.Articles != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(24));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetOemsByArticleIdsAsync");
        }

        return new List<RapidApiArticleDto>();
    }

    public async Task<Dictionary<string, RapidApiCategoryTreeDto>> GetCategoryTreeAsync(int typeId = 1, int langId = 23)
    {
        string cacheKey = $"CategoryTree_{typeId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out Dictionary<string, RapidApiCategoryTreeDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"category/type-id/{typeId}/list-category-tree-structure/lang-id/{langId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("categories", $"tree_type_{typeId}_lang_{langId}.json", jsonContent);
                
                var result = JsonSerializer.Deserialize<Dictionary<string, RapidApiCategoryTreeDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(24));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCategoryTreeAsync");
        }

        return new Dictionary<string, RapidApiCategoryTreeDto>();
    }

    public async Task<bool> SyncCategoryTreeToDbAsync(int typeId = 1, int langId = 23)
    {
        var tree = await GetCategoryTreeAsync(typeId, langId);
        if (tree == null || !tree.Any()) return false;

        try
        {
            foreach (var item in tree.Values)
            {
                await ProcessCategoryNodeAsync(item, null, langId);
            }

            await _context.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SyncCategoryTreeToDbAsync");
            return false;
        }
    }

    private async Task ProcessCategoryNodeAsync(RapidApiCategoryTreeDto node, int? parentId, int langId)
    {
        var existing = await _context.Categories.FindAsync(node.CategoryId);
        
        if (existing == null)
        {
            var newCat = new Category
            {
                CategoryId = node.CategoryId,
                CategoryNameTr = langId == 23 ? node.CategoryName : "---",
                CategoryNameEng = langId != 23 ? node.CategoryName : "---",
                ParentCategoryId = parentId,
                Level = node.Level,
                IsActive = true
            };
            _context.Categories.Add(newCat);
        }
        else
        {
            if (langId == 23) existing.CategoryNameTr = node.CategoryName;
            else existing.CategoryNameEng = node.CategoryName;
            
            existing.ParentCategoryId = parentId;
            existing.Level = node.Level;
        }

        // Child'ları işle
        if (node.Children != null && node.Children.Any())
        {
            foreach (var child in node.Children.Values)
            {
                await ProcessCategoryNodeAsync(child, node.CategoryId, langId);
            }
        }
    }

    public async Task<List<RapidApiCategoryForVehicleDto>> GetCategoriesByVehicleAsync(int vehicleId, int typeId = 1, int langId = 23)
    {
        string cacheKey = $"CategoriesByVehicle_{vehicleId}_{typeId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiCategoryForVehicleDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"category/type-id/{typeId}/products-groups-variant-1/{vehicleId}/lang-id/{langId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("categories", $"vehicle_{vehicleId}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCategoryForVehicleResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Categories, TimeSpan.FromHours(12));
                    return result.Categories;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCategoriesByVehicleAsync for VehicleId: {VehicleId}", vehicleId);
        }

        return new List<RapidApiCategoryForVehicleDto>();
    }

    public async Task<Dictionary<string, RapidApiCategoryTreeDto>> GetCategoriesByVehicleTreeAsync(int vehicleId, int typeId = 1, int langId = 23)
    {
        string cacheKey = $"CategoriesByVehicleTree_{vehicleId}_{typeId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out Dictionary<string, RapidApiCategoryTreeDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"category/type-id/{typeId}/products-groups-variant-2/{vehicleId}/lang-id/{langId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("categories", $"vehicle_tree_{vehicleId}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCategoryTreeResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Categories, TimeSpan.FromHours(12));
                    return result.Categories;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCategoriesByVehicleTreeAsync for VehicleId: {VehicleId}", vehicleId);
        }

        return new Dictionary<string, RapidApiCategoryTreeDto>();
    }

    public async Task<Dictionary<string, RapidApiCategoryV3Dto>> GetCategoriesByVehicleV3Async(int vehicleId, int typeId = 1, int langId = 23)
    {
        string cacheKey = $"CategoriesByVehicleV3_{vehicleId}_{typeId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out Dictionary<string, RapidApiCategoryV3Dto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"category/type-id/{typeId}/products-groups-variant-3/{vehicleId}/lang-id/{langId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("categories", $"vehicle_v3_{vehicleId}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCategoryV3ResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Categories, TimeSpan.FromHours(12));
                    return result.Categories;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCategoriesByVehicleV3Async for VehicleId: {VehicleId}", vehicleId);
        }

        return new Dictionary<string, RapidApiCategoryV3Dto>();
    }

    public async Task<List<RapidApiArticleCategoryDto>> GetArticleCategoriesAsync(int articleId, int langId = 23)
    {
        string cacheKey = $"ArticleCategories_{articleId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleCategoryDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"articles/get-article-categories/article-id/{articleId}/lang-id/{langId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles", $"article_cats_{articleId}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<List<RapidApiArticleCategoryDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(12));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticleCategoriesAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiArticleCategoryDto>();
    }

    public async Task<Dictionary<string, RapidApiCategoryTreeDto>> SearchCategoriesAsync(string searchText, int typeId = 1, int langId = 23)
    {
        string cacheKey = $"SearchCategories_{searchText}_{typeId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out Dictionary<string, RapidApiCategoryTreeDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"category/search-for-the-commodity-group-tree-by-description/type-id/{typeId}/lang-id/{langId}/search-text/{Uri.EscapeDataString(searchText)}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("categories", $"search_{searchText}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<Dictionary<string, RapidApiCategoryTreeDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromHours(1)); // Aramalar daha kısa süre cache'lenebilir
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SearchCategoriesAsync for text: {SearchText}", searchText);
        }

        return new Dictionary<string, RapidApiCategoryTreeDto>();
    }

    public async Task<List<RapidApiProductTypeDto>> GetProductTypesAsync(int langId = 23)
    {
        string cacheKey = $"ProductTypes_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiProductTypeDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"category/list-products-names/lang-id/{langId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("categories", $"product_types_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<List<RapidApiProductTypeDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromDays(7));
                    // Sync with database
                    await SyncProductTypesAsync(result);
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetProductTypesAsync for langId: {LangId}", langId);
        }

        return new List<RapidApiProductTypeDto>();
    }

    public async Task<RapidApiArticleDetailDto?> GetArticleDetailAsync(int articleId, int langId = 23)
    {
        string cacheKey = $"ArticleDetail_{articleId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiArticleDetailDto? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"articles/details/article-id/{articleId}/lang-id/{langId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles", $"detail_{articleId}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiArticleDetailDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromDays(1));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticleDetailAsync for ArticleId: {ArticleId}", articleId);
        }

        return null;
    }

    public async Task<RapidApiCompleteArticleDetailDto?> GetCompleteArticleDetailAsync(int articleId, int typeId = 1, int langId = 23, int countryFilterId = 63)
    {
        string cacheKey = $"CompleteArticleDetail_{articleId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out RapidApiCompleteArticleDetailDto? cachedData))
        {
            if (cachedData != null && cachedData.Specifications != null && cachedData.Specifications.Count > 0)
            {
                return cachedData!;
            }
        }

        // Try loading from offline JSON file cache first
        try
        {
            var folderName = "articles";
            var fileName = $"complete_detail_{articleId}_lang_{langId}.json";
            if (!string.IsNullOrWhiteSpace(_env.WebRootPath))
            {
                var filePath = Path.Combine(_env.WebRootPath, "json", folderName, fileName);
                if (File.Exists(filePath))
                {
                    var jsonContent = await File.ReadAllTextAsync(filePath);
                    var result = JsonSerializer.Deserialize<RapidApiCompleteArticleDetailResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (result?.Article != null && result.Article.Specifications != null && result.Article.Specifications.Count > 0)
                    {
                        _logger.LogInformation("Loaded complete article details from offline JSON file: {ArticleId}", articleId);
                        _cache.Set(cacheKey, result.Article, TimeSpan.FromDays(1));
                        return result.Article;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load offline JSON file cache for ArticleId: {ArticleId}", articleId);
        }

        try
        {
            var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("typeId", typeId.ToString()),
                new KeyValuePair<string, string>("langId", langId.ToString()),
                new KeyValuePair<string, string>("countryFilterId", countryFilterId.ToString()),
                new KeyValuePair<string, string>("articleId", articleId.ToString())
            });

            var response = await _httpClient.PostAsync("articles/article-id-complete-details", content);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles", $"complete_detail_{articleId}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCompleteArticleDetailResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result?.Article != null)
                {
                    _cache.Set(cacheKey, result.Article, TimeSpan.FromDays(1));
                    return result.Article;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCompleteArticleDetailAsync for ArticleId: {ArticleId}", articleId);
        }

        // Fallback to offline cache even if it has 0 specifications (as last resort)
        try
        {
            var folderName = "articles";
            var fileName = $"complete_detail_{articleId}_lang_{langId}.json";
            if (!string.IsNullOrWhiteSpace(_env.WebRootPath))
            {
                var filePath = Path.Combine(_env.WebRootPath, "json", folderName, fileName);
                if (File.Exists(filePath))
                {
                    var jsonContent = await File.ReadAllTextAsync(filePath);
                    var result = JsonSerializer.Deserialize<RapidApiCompleteArticleDetailResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (result?.Article != null)
                    {
                        _logger.LogInformation("Fallback loaded complete article details from offline JSON file: {ArticleId}", articleId);
                        _cache.Set(cacheKey, result.Article, TimeSpan.FromDays(1));
                        return result.Article;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Fallback failed to load offline JSON file cache for ArticleId: {ArticleId}", articleId);
        }

        return null;
    }

    public async Task<List<RapidApiArticleSpecificationDto>> GetArticleSpecificationsAsync(int articleId, int langId = 23, int countryFilterId = 63)
    {
        string cacheKey = $"ArticleSpecs_{articleId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleSpecificationDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"articles/selection-of-all-specifications-criterias-for-the-article/article-id/{articleId}/lang-id/{langId}/country-filter-id/{countryFilterId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles", $"specs_{articleId}_lang_{langId}.json", jsonContent);

                List<RapidApiArticleSpecificationDto>? result = null;
                var trimmed = jsonContent.TrimStart();
                if (trimmed.StartsWith("["))
                {
                    result = JsonSerializer.Deserialize<List<RapidApiArticleSpecificationDto>>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                }
                else if (trimmed.StartsWith("{"))
                {
                    using var doc = JsonDocument.Parse(jsonContent);
                    if (doc.RootElement.TryGetProperty("criteria", out var criteriaEl) && criteriaEl.ValueKind == JsonValueKind.Array)
                    {
                        result = JsonSerializer.Deserialize<List<RapidApiArticleSpecificationDto>>(criteriaEl.GetRawText(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    }
                    else if (doc.RootElement.TryGetProperty("specifications", out var specsEl) && specsEl.ValueKind == JsonValueKind.Array)
                    {
                        result = JsonSerializer.Deserialize<List<RapidApiArticleSpecificationDto>>(specsEl.GetRawText(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    }
                }

                if (result != null)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromDays(7));
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticleSpecificationsAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiArticleSpecificationDto>();
    }

    public async Task<List<RapidApiArticleWithSpecsDto>> GetBulkArticleSpecificationsAsync(List<int> articleIds, int langId = 23)
    {
        try
        {
            var requestBody = new RapidApiBulkArticleSpecsRequestDto
            {
                LangId = langId,
                ArticleIds = articleIds
            };

            var jsonBody = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(jsonBody, System.Text.Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("articles/get-article-specifications-list-of-articles-ids", content);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<RapidApiBulkArticleSpecsResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return result?.Articles ?? new List<RapidApiArticleWithSpecsDto>();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetBulkArticleSpecificationsAsync for {Count} articles", articleIds.Count);
        }

        return new List<RapidApiArticleWithSpecsDto>();
    }

    public async Task<List<RapidApiArticleListItemDto>> GetArticlesByVehicleAndCategoryAsync(int vehicleId, int categoryId, int typeId = 1, int langId = 23)
    {
        string cacheKey = $"ArticleList_{vehicleId}_{categoryId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleListItemDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"articles/list/type-id/{typeId}/vehicle-id/{vehicleId}/category-id/{categoryId}/lang-id/{langId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles", $"list_v{vehicleId}_c{categoryId}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiArticleListResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(12));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticlesByVehicleAndCategoryAsync for VehicleId: {VehicleId}, CategoryId: {CategoryId}", vehicleId, categoryId);
        }

        return new List<RapidApiArticleListItemDto>();
    }

    public async Task<List<RapidApiArticleListItemDto>> GetArticlesByVehicleAndCategoryPostAsync(int vehicleId, int categoryId, int typeId = 1, int langId = 23)
    {
        string cacheKey = $"ArticleListPost_{vehicleId}_{categoryId}_{langId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiArticleListItemDto>? cachedData)) return cachedData!;

        try
        {
            var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("typeId", typeId.ToString()),
                new KeyValuePair<string, string>("langId", langId.ToString()),
                new KeyValuePair<string, string>("vehicleId", vehicleId.ToString()),
                new KeyValuePair<string, string>("categoryId", categoryId.ToString())
            });

            var response = await _httpClient.PostAsync("articles/list-articles", content);
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles", $"list_post_v{vehicleId}_c{categoryId}_lang_{langId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiArticleListResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(12));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetArticlesByVehicleAndCategoryPostAsync for VehicleId: {VehicleId}, CategoryId: {CategoryId}", vehicleId, categoryId);
        }

        return new List<RapidApiArticleListItemDto>();
    }

    public async Task<List<RapidApiCompatibleCarDto>> GetCompatibleVehiclesByNoAsync(string articleNo, int supplierId, int typeId = 1, int langId = 23, int countryFilterId = 255)
    {
        string cacheKey = $"CompatCarsByNo_{articleNo}_{supplierId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiCompatibleCarDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"articles/get-compatible-cars-by-article-number/type-id/{typeId}?articleNo={Uri.EscapeDataString(articleNo)}&supplierId={supplierId}&langId={langId}&countryFilterId={countryFilterId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles", $"compat_no_{articleNo}_s{supplierId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiCompatibleCarsByNoResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result?.Articles?.Count > 0)
                {
                    var cars = result.Articles[0].CompatibleCars;
                    _cache.Set(cacheKey, cars, TimeSpan.FromDays(1));
                    return cars;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetCompatibleVehiclesByNoAsync for No: {No}, SupplierId: {SupplierId}", articleNo, supplierId);
        }

        return new List<RapidApiCompatibleCarDto>();
    }

    public async Task<List<RapidApiAccessoryItemDto>> GetAccessoryPartsAsync(int articleId, int langId = 23, int countryFilterId = 255)
    {
        string cacheKey = $"AccessoryParts_{articleId}_{langId}_{countryFilterId}";
        if (_cache.TryGetValue(cacheKey, out List<RapidApiAccessoryItemDto>? cachedData)) return cachedData!;

        try
        {
            var response = await _httpClient.GetAsync($"articles/selecting-list-of-accessories-list-for-the-article/article-id/{articleId}/lang-id/{langId}/country-filter-id/{countryFilterId}");
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                _ = SaveJsonToFileAsync("articles", $"accessories_a{articleId}.json", jsonContent);

                var result = JsonSerializer.Deserialize<RapidApiAccessoryResponseDto>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (result != null)
                {
                    _cache.Set(cacheKey, result.Articles, TimeSpan.FromHours(12));
                    return result.Articles;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetAccessoryPartsAsync for ArticleId: {ArticleId}", articleId);
        }

        return new List<RapidApiAccessoryItemDto>();
    }

    public async Task SyncCompleteArticleDetailToProductAsync(string productKey, RapidApiCompleteArticleDetailDto detail)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            // Safely ensure supplier exists in AllSuppliers
            if (detail.SupplierId > 0)
            {
                await EnsureSupplierExistsAsync(context, detail.SupplierId, detail.SupplierName);
            }

            // 1. Update Product Details (AllSupplierId, EanNumber, IsAccessory)
            var product = await context.Products.FirstOrDefaultAsync(p => p.ProductKey == productKey);
            if (product != null)
            {
                if (detail.SupplierId > 0)
                {
                    product.AllSupplierId = detail.SupplierId;
                }
                if (detail.EanNo != null && !string.IsNullOrWhiteSpace(detail.EanNo.EanNumbers))
                {
                    product.EanNumber = detail.EanNo.EanNumbers;
                }
                if (detail.ArticleInfo != null)
                {
                    product.IsAccessory = (detail.ArticleInfo.IsAccessory == 1);
                }
                context.Entry(product).State = EntityState.Modified;
            }

            // 2. Update/Insert Articles record (Devreye alma adımı)
            var article = await context.Articles.FirstOrDefaultAsync(a => a.ProductKey == productKey);
            if (article == null)
            {
                article = new Article
                {
                    ProductKey = productKey,
                    ArticleNumber = detail.ArticleNo,
                    GenericArticleId = detail.ArticleId,
                    ProductTitle = detail.ArticleProductName,
                    ProductSubTitle = detail.ArticleProductName,
                    SupplierId = detail.SupplierId > 0 ? detail.SupplierId : null,
                    SpecificationsCount = detail.Specifications.Count,
                    InStock = 1,
                    ImageCount = !string.IsNullOrWhiteSpace(detail.S3Image) ? 1 : 0
                };
                context.Articles.Add(article);
            }
            else
            {
                article.ArticleNumber = detail.ArticleNo;
                article.GenericArticleId = detail.ArticleId;
                article.ProductTitle = detail.ArticleProductName;
                article.ProductSubTitle = detail.ArticleProductName;
                if (detail.SupplierId > 0)
                {
                    article.SupplierId = detail.SupplierId;
                }
                article.SpecificationsCount = detail.Specifications.Count;
                if (!string.IsNullOrWhiteSpace(detail.S3Image))
                {
                    article.ImageCount = 1;
                }
                context.Entry(article).State = EntityState.Modified;
            }

            // 3. Update OEM Numbers
            var existingOems = await context.Oemnumbers.Where(o => o.ProductKey == productKey).ToListAsync();
            // Filter API OEM numbers to prevent internal duplicates
            var uniqueApiOems = detail.OemNumbers
                .Where(apiOem => !string.IsNullOrWhiteSpace(apiOem.OemDisplayNo))
                .GroupBy(apiOem => apiOem.OemDisplayNo.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            foreach (var apiOem in uniqueApiOems)
            {
                var cleanedOem = apiOem.OemDisplayNo.Trim();
                if (!existingOems.Any(o => string.Equals(o.OemNumber, cleanedOem, StringComparison.OrdinalIgnoreCase)))
                {
                    var newOem = new Oemnumber
                    {
                        ProductKey = productKey,
                        OemNumber = cleanedOem,
                        Manufacturer = apiOem.OemBrand,
                        Tecdoc = "RapidAPI"
                    };
                    context.Oemnumbers.Add(newOem);
                    existingOems.Add(newOem); // Prevent duplication in the same execution loop
                }
            }

            // 4. Update Specifications with Translation (Grouped and checked locally to prevent identity tracking conflicts)
            var existingSpecs = await context.ProductCriteriaValues.Where(s => s.ProductKey == productKey).ToListAsync();
            var criteriaTypes = await context.ProductCriteriaTypes.ToListAsync();

            var groupedSpecs = detail.Specifications
                .Where(s => !string.IsNullOrWhiteSpace(s.CriteriaName) && !string.IsNullOrWhiteSpace(s.CriteriaValue))
                .GroupBy(s => s.CriteriaName.Trim(), StringComparer.OrdinalIgnoreCase);

            foreach (var specGroup in groupedSpecs)
            {
                var criteriaName = specGroup.Key;

                var cType = criteriaTypes.FirstOrDefault(c => string.Equals(c.CriteriaName, criteriaName, StringComparison.OrdinalIgnoreCase));
                if (cType == null)
                {
                    cType = new ProductCriteriaType { CriteriaName = criteriaName };
                    context.ProductCriteriaTypes.Add(cType);
                    await context.SaveChangesAsync();
                    criteriaTypes.Add(cType);
                }

                // Translate all distinct raw values, then get distinct translated values
                var translatedValues = specGroup
                    .Select(s => TranslateCriteriaValue(criteriaName, s.CriteriaValue))
                    .Where(val => !string.IsNullOrWhiteSpace(val))
                    .Distinct()
                    .ToList();

                if (!translatedValues.Any()) continue;

                var translatedVal = string.Join(", ", translatedValues);
                if (translatedVal.Length > 255)
                {
                    translatedVal = translatedVal.Substring(0, 252) + "...";
                }

                // Check in Local Change Tracker first to prevent tracking conflicts
                var existingLocal = context.ProductCriteriaValues.Local
                    .FirstOrDefault(s => s.ProductKey == productKey && s.CriteriaTypeId == cType.CriteriaTypeId);

                if (existingLocal != null)
                {
                    if (existingLocal.CriteriaValue != translatedVal)
                    {
                        existingLocal.CriteriaValue = translatedVal;
                    }
                }
                else
                {
                    var existingVal = existingSpecs.FirstOrDefault(s => s.CriteriaTypeId == cType.CriteriaTypeId);
                    if (existingVal == null)
                    {
                        var newVal = new ProductCriteriaValue
                        {
                            ProductKey = productKey,
                            CriteriaTypeId = cType.CriteriaTypeId,
                            CriteriaValue = translatedVal
                        };
                        context.ProductCriteriaValues.Add(newVal);
                        existingSpecs.Add(newVal);
                    }
                    else if (existingVal.CriteriaValue != translatedVal)
                    {
                        existingVal.CriteriaValue = translatedVal;
                        context.Entry(existingVal).State = EntityState.Modified;
                    }
                }
            }

            // 5. Update Vehicle Compatibility (Checked locally to prevent duplicate tracking conflicts and database constraints)
            var existingCompat = await context.ProductVehicleCompats.Where(c => c.ProductKey == productKey).ToListAsync();
            // Filter API cars to prevent duplicates in the incoming payload
            var uniqueApiCars = detail.CompatibleCars
                .Where(apiCar => apiCar.VehicleId > 0)
                .GroupBy(apiCar => apiCar.VehicleId)
                .Select(g => g.First())
                .ToList();

            // Fetch lists of existing VehicleIds and ModelIds to prevent FK constraint violations
            var apiVehicleIds = uniqueApiCars.Select(c => c.VehicleId).ToList();
            var existingVehicleIds = await context.Vehicles
                .Where(v => apiVehicleIds.Contains(v.VehicleId))
                .Select(v => v.VehicleId)
                .ToListAsync();

            var apiModelIds = uniqueApiCars.Where(c => c.ModelId > 0).Select(c => c.ModelId).Distinct().ToList();
            var existingModelIds = await context.VehicleModels
                .Where(m => apiModelIds.Contains(m.ModelId))
                .Select(m => m.ModelId)
                .ToListAsync();

            foreach (var apiCar in uniqueApiCars)
            {
                // Only sync if the vehicle actually exists in our local Vehicles table
                if (!existingVehicleIds.Contains(apiCar.VehicleId))
                {
                    continue;
                }

                var isTrackedLocally = context.ProductVehicleCompats.Local.Any(c => c.ProductKey == productKey && c.VehicleId == apiCar.VehicleId);
                if (!isTrackedLocally && !existingCompat.Any(c => c.VehicleId == apiCar.VehicleId))
                {
                    var newCompat = new ProductVehicleCompat
                    {
                        ProductKey = productKey,
                        VehicleId = apiCar.VehicleId,
                        ModelId = (apiCar.ModelId > 0 && existingModelIds.Contains(apiCar.ModelId)) ? apiCar.ModelId : null,
                        Tecdoc = "RapidAPI",
                        CompatibilityNotes = apiCar.TypeEngineName
                    };
                    context.ProductVehicleCompats.Add(newCompat);
                    existingCompat.Add(newCompat); // Prevent duplication in the same execution loop
                }
            }

            // 6. Advanced Image Gallery Synchronization (AllImages & ImageCount)
            try
            {
                var mediaList = await GetArticleMediaAsync(detail.ArticleId);
                var imagesToSync = new List<(string Url, string? S3Url, string MediaType, bool IsPrimary)>();

                if (!string.IsNullOrWhiteSpace(detail.S3Image))
                {
                    imagesToSync.Add((detail.S3Image, detail.S3Image, "JPEG", true));
                }

                if (mediaList != null)
                {
                    foreach (var media in mediaList)
                    {
                        var url = media.S3Image ?? media.ArticleMediaFileName;
                        if (string.IsNullOrWhiteSpace(url)) continue;

                        if (imagesToSync.Any(x => string.Equals(x.Url, url, StringComparison.OrdinalIgnoreCase))) continue;

                        imagesToSync.Add((url, media.S3Image, media.ArticleMediaType ?? "JPEG", false));
                    }
                }

                var existingImages = await context.AllImages.Where(img => img.ProductKey == productKey).ToListAsync();
                int displayOrder = 1;
                bool hasPrimaryInExisting = existingImages.Any(x => x.IsPrimary == true);

                foreach (var imgData in imagesToSync)
                {
                    var exists = existingImages.Any(x => 
                        string.Equals(x.ImageUrl, imgData.Url, StringComparison.OrdinalIgnoreCase) || 
                        (!string.IsNullOrWhiteSpace(x.S3Url) && string.Equals(x.S3Url, imgData.S3Url, StringComparison.OrdinalIgnoreCase)));

                    if (!exists)
                    {
                        var isPrimary = imgData.IsPrimary;
                        if (isPrimary && hasPrimaryInExisting)
                        {
                            isPrimary = false;
                        }

                        var newImage = new AllImage
                        {
                            ProductKey = productKey,
                            ImageUrl = imgData.Url,
                            S3Url = imgData.S3Url,
                            MediaType = imgData.MediaType,
                            IsPrimary = isPrimary,
                            DisplayOrder = displayOrder++,
                            AllSupplierId = detail.SupplierId > 0 ? detail.SupplierId : null
                        };
                        context.AllImages.Add(newImage);
                        existingImages.Add(newImage);
                    }
                    else
                    {
                        displayOrder++;
                    }
                }

                if (article != null)
                {
                    article.ImageCount = existingImages.Count;
                    context.Entry(article).State = EntityState.Modified;
                }
            }
            catch (Exception mediaEx)
            {
                _logger.LogError(mediaEx, "Error syncing image gallery in SyncCompleteArticleDetailToProductAsync for ProductKey: {ProductKey}", productKey);
            }

            // 7. Advanced Equivalent/Analog Parts Synchronization (ProductAnalogues)
            try
            {
                var analogResponse = await SearchAnalogSparePartsByArticleNoAsync(detail.ArticleNo);
                if (analogResponse?.Articles != null && analogResponse.Articles.Any())
                {
                    var existingAnalogues = await context.ProductAnalogues
                        .Where(a => a.SourceProductKey == productKey)
                        .ToListAsync();

                    var addedTargetKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var depArt in analogResponse.Articles)
                    {
                        if (string.IsNullOrWhiteSpace(depArt.ArticleNo) || string.IsNullOrWhiteSpace(depArt.SupplierName)) continue;

                        var cleanedTargetNo = depArt.ArticleNo.Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                        var targetBrandName = depArt.SupplierName.Trim();
                        var targetProductKey = $"{targetBrandName}_{cleanedTargetNo}";

                        if (string.Equals(productKey, targetProductKey, StringComparison.OrdinalIgnoreCase)) continue;
                        if (addedTargetKeys.Contains(targetProductKey)) continue;

                        // Check database AND local tracked products (context.Products.Local) to avoid duplicate entity tracking
                        var targetProduct = await context.Products.FirstOrDefaultAsync(p => p.ProductKey == targetProductKey)
                                            ?? context.Products.Local.FirstOrDefault(p => string.Equals(p.ProductKey, targetProductKey, StringComparison.OrdinalIgnoreCase));

                        if (targetProduct == null)
                        {
                            targetProduct = new Product
                            {
                                ProductKey = targetProductKey,
                                ProductNumber = depArt.ArticleNo,
                                ProductName = depArt.ArticleProductName ?? "Bilinmeyen Muadil Ürün",
                                BrandName = targetBrandName,
                                IsInTdc = true,
                                IsActive = true,
                                CreatedAt = DateTime.Now
                            };
                            context.Products.Add(targetProduct);

                            var targetArticle = new Article
                            {
                                ProductKey = targetProductKey,
                                ArticleNumber = depArt.ArticleNo,
                                GenericArticleId = depArt.ArticleId > 0 ? depArt.ArticleId : null,
                                ProductTitle = depArt.ArticleProductName ?? "Bilinmeyen Muadil Ürün",
                                ProductSubTitle = depArt.ArticleProductName,
                                InStock = 1,
                                ImageCount = 0
                            };
                            context.Articles.Add(targetArticle);
                        }

                        var exists = existingAnalogues.Any(x => string.Equals(x.TargetProductKey, targetProductKey, StringComparison.OrdinalIgnoreCase));
                        if (!exists)
                        {
                            var newAnalogue = new ProductAnalogue
                            {
                                SourceProductKey = productKey,
                                TargetProductKey = targetProductKey,
                                MatchConfidence = 1.00m,
                                CreatedAt = DateTime.Now
                            };
                            context.ProductAnalogues.Add(newAnalogue);
                            existingAnalogues.Add(newAnalogue);
                        }

                        addedTargetKeys.Add(targetProductKey);
                    }
                }
            }
            catch (Exception analogEx)
            {
                _logger.LogError(analogEx, "Error syncing equivalents in SyncCompleteArticleDetailToProductAsync for ProductKey: {ProductKey}", productKey);
            }

            await context.SaveChangesAsync();
            _logger.LogInformation("Successfully ran SyncCompleteArticleDetailToProductAsync for ProductKey: {ProductKey}", productKey);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SyncCompleteArticleDetailToProductAsync for ProductKey: {ProductKey}", productKey);
            throw; // Rethrow to propagate to the caller (HomeController) so it can log and/or react to it
        }
    }

    #region Synchronization Methods

    private async Task SyncProductTypesAsync(List<RapidApiProductTypeDto> apiProductTypes)
    {
        using var scope = _serviceScopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var existingProductTypes = await context.ProductTypes.ToListAsync();
        var existingExternalIds = existingProductTypes.Where(p => p.ExternalTypeId.HasValue).Select(p => p.ExternalTypeId!.Value).ToHashSet();

        var newProductTypes = new List<ProductType>();

        foreach (var apiPt in apiProductTypes)
        {
            if (!existingExternalIds.Contains(apiPt.ProductId))
            {
                newProductTypes.Add(new ProductType
                {
                    ProTypeName = apiPt.ProductName,
                    ExternalTypeId = apiPt.ProductId,
                    IsActive = true
                });
            }
            else
            {
                var existing = existingProductTypes.First(p => p.ExternalTypeId == apiPt.ProductId);
                if (existing.ProTypeName != apiPt.ProductName)
                {
                    existing.ProTypeName = apiPt.ProductName;
                }
            }
        }

        if (newProductTypes.Any())
        {
            await context.ProductTypes.AddRangeAsync(newProductTypes);
        }

        await context.SaveChangesAsync();
    }

    public async Task SyncArticleDetailToProductAsync(string productKey, RapidApiArticleDetailDto detail)
    {
        using var scope = _serviceScopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // 1. Update Article Info
        var article = await context.Articles.FirstOrDefaultAsync(a => a.ProductKey == productKey);
        if (article != null)
        {
            article.ArticleNumber = detail.Article.ArticleNo;
            article.GenericArticleId = detail.Article.ArticleId; // Tecdoc ArticleId
            article.ProductTitle = detail.Article.ArticleProductName;
            article.SpecificationsCount = detail.Specifications.Count;
        }

        // 2. Update OEM Numbers
        var existingOems = await context.Oemnumbers.Where(o => o.ProductKey == productKey).ToListAsync();
        foreach (var apiOem in detail.OemNumbers)
        {
            if (!existingOems.Any(o => o.OemNumber == apiOem.OemDisplayNo))
            {
                context.Oemnumbers.Add(new Oemnumber
                {
                    ProductKey = productKey,
                    OemNumber = apiOem.OemDisplayNo,
                    Manufacturer = apiOem.OemBrand,
                    Tecdoc = "RapidAPI"
                });
            }
        }

        // 3. Update Specifications (Criteria)
        var existingSpecs = await context.ProductCriteriaValues.Where(s => s.ProductKey == productKey).ToListAsync();
        var criteriaTypes = await context.ProductCriteriaTypes.ToListAsync();

        foreach (var apiSpec in detail.Specifications)
        {
            var cType = criteriaTypes.FirstOrDefault(c => c.CriteriaName == apiSpec.CriteriaName);
            if (cType == null)
            {
                cType = new ProductCriteriaType { CriteriaName = apiSpec.CriteriaName };
                context.ProductCriteriaTypes.Add(cType);
                await context.SaveChangesAsync(); // Get ID
                criteriaTypes.Add(cType);
            }

            var existingVal = existingSpecs.FirstOrDefault(s => s.CriteriaTypeId == cType.CriteriaTypeId);
            if (existingVal == null)
            {
                context.ProductCriteriaValues.Add(new ProductCriteriaValue
                {
                    ProductKey = productKey,
                    CriteriaTypeId = cType.CriteriaTypeId,
                    CriteriaValue = apiSpec.CriteriaValue
                });
            }
            else
            {
                existingVal.CriteriaValue = apiSpec.CriteriaValue;
            }
        }

        await context.SaveChangesAsync();
    }

    private async Task SyncManufacturersAsync(int typeId, List<RapidApiManufacturerDto> apiManufacturers)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var existingManufacturers = await dbContext.Manufacturers.Where(m => m.ManufacturerOldId != null).ToListAsync();
            
            foreach (var apiM in apiManufacturers)
            {
                var existing = existingManufacturers.FirstOrDefault(m => m.ManufacturerOldId == apiM.Id);
                if (existing == null)
                {
                    dbContext.Manufacturers.Add(new Manufacturer
                    {
                        ManufacturerOldId = apiM.Id, 
                        CompanyName = apiM.Name,
                        IsInTdc = true,
                        IsActive = true,
                        VehicleTypeIds = typeId.ToString()
                    });
                }
                else
                {
                    var types = new List<string>();
                    if (!string.IsNullOrEmpty(existing.VehicleTypeIds))
                    {
                        types = existing.VehicleTypeIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();
                    }
                    if (!types.Contains(typeId.ToString()))
                    {
                        types.Add(typeId.ToString());
                        existing.VehicleTypeIds = string.Join(",", types);
                    }
                }
            }

            await dbContext.SaveChangesAsync();
            _logger.LogInformation("Synced manufacturers to database for typeId {TypeId}.", typeId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to sync manufacturers to local database.");
        }
    }

    private async Task SyncModelsAsync(int manufacturerId, int typeId, List<RapidApiModelDto> apiModels)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var existingModelIds = await dbContext.VehicleModels
                .Where(m => m.ManufacturerOldId == manufacturerId)
                .Select(m => m.ModelOldId ?? 0)
                .ToListAsync();

            var localManufacturer = await dbContext.Manufacturers
                .FirstOrDefaultAsync(m => m.ManufacturerOldId == manufacturerId);
            int? localManufacturerId = localManufacturer?.ManufacturerId;

            var newModels = new List<VehicleModel>();

            foreach (var apiModel in apiModels)
            {
                if (!existingModelIds.Contains(apiModel.Id))
                {
                    DateTime? dtFrom = null;
                    if (DateTime.TryParse(apiModel.ModelYearFrom, out var d1)) dtFrom = d1;
                    
                    DateTime? dtTo = null;
                    if (DateTime.TryParse(apiModel.ModelYearTo, out var d2)) dtTo = d2;

                    newModels.Add(new VehicleModel
                    {
                        ModelOldId = apiModel.Id,
                        ManufacturerId = localManufacturerId,
                        ManufacturerOldId = manufacturerId,
                        ModelName = apiModel.Name,
                        ModelYearFrom = dtFrom,
                        ModelYearTo = dtTo,
                        VehicleTypeId = typeId,
                        IsActive = true
                    });
                }
            }

            if (newModels.Any())
            {
                await dbContext.VehicleModels.AddRangeAsync(newModels);
                await dbContext.SaveChangesAsync();
                _logger.LogInformation("Synced {Count} new models for ManufacturerOldId {ManufacturerId} to database.", newModels.Count, manufacturerId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to sync models to local database for ManufacturerOldId {ManufacturerId}.", manufacturerId);
        }
    }

    private async Task SyncEnginesAsync(int modelId, int manufacturerId, List<RapidApiEngineDto> apiEngines)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var existingVehicles = await dbContext.Vehicles
                .Where(e => e.ModelOldId == modelId || apiEngines.Select(a => (int?)a.Id).Contains(e.VehicleOldId))
                .ToListAsync();

            var localModel = await dbContext.VehicleModels
                .FirstOrDefaultAsync(m => m.ModelOldId == modelId);
            int? localModelId = localModel?.ModelId;

            var localManufacturer = await dbContext.Manufacturers
                .FirstOrDefaultAsync(m => m.ManufacturerOldId == manufacturerId);
            int? localManufacturerId = localManufacturer?.ManufacturerId;

            var newVehicles = new List<Vehicle>();
            bool updatedExisting = false;

            static string? CleanDec(string? val)
            {
                if (string.IsNullOrWhiteSpace(val)) return null;
                if (decimal.TryParse(val.Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d))
                    return d == Math.Floor(d) ? ((int)d).ToString() : d.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                return val.Trim();
            }

            foreach (var grp in apiEngines.Where(a => a.Id > 0).GroupBy(a => a.Id))
            {
                var apiEngine = grp.First();
                var combinedCodes = string.Join(", ", grp.Select(x => x.EngCodes).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!.Trim()).Distinct());
                var hpClean = CleanDec(apiEngine.PowerHpFrom);
                var kwClean = CleanDec(apiEngine.PowerKwFrom);
                var capClean = CleanDec(apiEngine.CapacityTech ?? apiEngine.CylinderCapacity);
                if (!string.IsNullOrEmpty(capClean) && !capClean.Contains("cc", StringComparison.OrdinalIgnoreCase))
                    capClean += " ccm";

                var prodPeriod = (apiEngine.ConstructionIntervalStart != null || apiEngine.ConstructionIntervalEnd != null)
                    ? $"{apiEngine.ConstructionIntervalStart} - {apiEngine.ConstructionIntervalEnd}"
                    : null;

                var existing = existingVehicles.FirstOrDefault(v => v.VehicleOldId == apiEngine.Id);
                if (existing == null)
                {
                    newVehicles.Add(new Vehicle
                    {
                        VehicleOldId = apiEngine.Id,
                        ModelId = localModelId,
                        ModelOldId = modelId,
                        ManufacturerId = localManufacturerId,
                        ManufacturerOldId = manufacturerId,
                        EngineDesc = apiEngine.Name,
                        EShortName = apiEngine.Name,
                        Hpower = hpClean,
                        KWPower = kwClean,
                        EngineType = !string.IsNullOrEmpty(combinedCodes) ? combinedCodes : apiEngine.EngCodes,
                        FuelType = apiEngine.FuelType,
                        CapacityTech = capClean,
                        NumberOfCylinders = apiEngine.NumberOfCylinders,
                        NumberOfValves = apiEngine.NumberOfValves,
                        BodyType = apiEngine.BodyType,
                        DriveType = apiEngine.DriveType,
                        BrakeSystem = apiEngine.BrakeSystem,
                        CatalysatorType = apiEngine.CatalysatorType,
                        ConstructionIntervalStart = apiEngine.ConstructionIntervalStart,
                        ConstructionIntervalEnd = apiEngine.ConstructionIntervalEnd,
                        ProductionPeriod = prodPeriod,
                        IsActive = true
                    });
                }
                else
                {
                    if (string.IsNullOrEmpty(existing.Hpower) || existing.FuelType == "Bilinmiyor" || string.IsNullOrEmpty(existing.EngineType))
                    {
                        existing.Hpower = hpClean ?? existing.Hpower;
                        existing.KWPower = kwClean ?? existing.KWPower;
                        existing.EngineType = !string.IsNullOrEmpty(combinedCodes) ? combinedCodes : existing.EngineType;
                        existing.FuelType = !string.IsNullOrEmpty(apiEngine.FuelType) ? apiEngine.FuelType : existing.FuelType;
                        existing.CapacityTech = capClean ?? existing.CapacityTech;
                        existing.NumberOfCylinders = apiEngine.NumberOfCylinders ?? existing.NumberOfCylinders;
                        existing.NumberOfValves = apiEngine.NumberOfValves ?? existing.NumberOfValves;
                        existing.BodyType = apiEngine.BodyType ?? existing.BodyType;
                        existing.DriveType = apiEngine.DriveType ?? existing.DriveType;
                        existing.ConstructionIntervalStart = apiEngine.ConstructionIntervalStart ?? existing.ConstructionIntervalStart;
                        existing.ConstructionIntervalEnd = apiEngine.ConstructionIntervalEnd ?? existing.ConstructionIntervalEnd;
                        existing.ProductionPeriod = prodPeriod ?? existing.ProductionPeriod;
                        updatedExisting = true;
                    }
                }
            }

            if (newVehicles.Any() || updatedExisting)
            {
                if (newVehicles.Any())
                {
                    await dbContext.Vehicles.AddRangeAsync(newVehicles);
                }
                await dbContext.SaveChangesAsync();
                _logger.LogInformation("Synced {Count} vehicles (variants) for ModelId {ModelId} to database.", newVehicles.Count, modelId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to sync vehicles to local database for ModelId {ModelId}.", modelId);
        }
    }


    public async Task SyncArticlesToDbAsync(int vehicleOldId, List<RapidApiArticleDto> articles)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            foreach (var art in articles)
            {
                var cleanedNo = (art.ArticleNumber ?? art.ArticleNo ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                var brandName = art.BrandName?.Trim();
                var productKey = $"{brandName}_{cleanedNo}";

                // Safely ensure supplier exists in AllSuppliers before saving referencing keys
                if (art.SupplierId.HasValue && art.SupplierId.Value > 0)
                {
                    await EnsureSupplierExistsAsync(dbContext, art.SupplierId.Value, art.SupplierName ?? brandName);
                }

                var existingProduct = await dbContext.Products
                    .FirstOrDefaultAsync(p => p.ProductKey == productKey);

                if (existingProduct == null)
                {
                    var newProduct = new Product
                    {
                        ProductKey = productKey,
                        ProductNumber = art.ArticleNumber,
                        ProductName = art.GenericArticleName ?? "Bilinmeyen Ürün",
                        BrandName = brandName,
                        IsInTdc = true,
                        IsActive = true,
                        CreatedAt = DateTime.Now,
                        AllSupplierId = art.SupplierId,
                        EanNumber = art.EanNo?.EanNumbers
                    };
                    dbContext.Products.Add(newProduct);
                }
                else
                {
                    // Yanlış verileri düzelt (VKBA 007 gibi isimleri gerçek adıyla değiştir)
                    if (existingProduct.ProductName == existingProduct.ProductNumber || 
                        string.IsNullOrEmpty(existingProduct.ProductName) ||
                        existingProduct.ProductName == $"{existingProduct.BrandName} {existingProduct.ProductNumber}")
                    {
                        existingProduct.ProductName = art.GenericArticleName ?? existingProduct.ProductName;
                    }

                    if (art.SupplierId.HasValue && art.SupplierId.Value > 0)
                    {
                        existingProduct.AllSupplierId = art.SupplierId.Value;
                    }

                    if (art.EanNo != null && !string.IsNullOrWhiteSpace(art.EanNo.EanNumbers))
                    {
                        existingProduct.EanNumber = art.EanNo.EanNumbers;
                    }
                }

                // Sync to AllImages table
                if (!string.IsNullOrWhiteSpace(art.S3Image))
                {
                    bool imageExists = await dbContext.AllImages
                        .AnyAsync(img => img.ProductKey == productKey && img.ImageUrl == art.S3Image);
                    if (!imageExists)
                    {
                        var newImg = new AllImage
                        {
                            ProductKey = productKey,
                            ImageUrl = art.S3Image,
                            S3Url = art.S3Image,
                            MediaType = art.ArticleMediaType ?? "JPEG",
                            IsPrimary = true,
                            DisplayOrder = 1,
                            AllSupplierId = art.SupplierId
                        };
                        dbContext.AllImages.Add(newImg);
                    }
                }

                // 2. Sync to Articles table (Devreye alma adımı)
                var existingArticle = await dbContext.Articles
                    .FirstOrDefaultAsync(a => a.ProductKey == productKey);

                if (existingArticle == null)
                {
                    var newArticle = new Article
                    {
                        ProductKey = productKey,
                        ArticleNumber = art.ArticleNumber ?? art.ArticleNo,
                        GenericArticleId = art.ArticleId, // Real TecDoc ArticleId stored in GenericArticleId
                        ProductTitle = art.GenericArticleName ?? art.ArticleProductName,
                        ProductSubTitle = art.ArticleProductName,
                        SupplierId = art.SupplierId,
                        SpecificationsCount = art.AllSpecifications?.Count ?? 0,
                        InStock = 1,
                        ImageCount = !string.IsNullOrWhiteSpace(art.S3Image) ? 1 : 0
                    };
                    dbContext.Articles.Add(newArticle);
                }
                else
                {
                    existingArticle.ArticleNumber = art.ArticleNumber ?? art.ArticleNo ?? existingArticle.ArticleNumber;
                    existingArticle.GenericArticleId = art.ArticleId;
                    existingArticle.ProductTitle = art.GenericArticleName ?? art.ArticleProductName ?? existingArticle.ProductTitle;
                    existingArticle.ProductSubTitle = art.ArticleProductName ?? existingArticle.ProductSubTitle;
                    if (art.SupplierId.HasValue && art.SupplierId.Value > 0)
                    {
                        existingArticle.SupplierId = art.SupplierId.Value;
                    }
                    if (art.AllSpecifications != null)
                    {
                        existingArticle.SpecificationsCount = art.AllSpecifications.Count;
                    }
                    if (!string.IsNullOrWhiteSpace(art.S3Image))
                    {
                        existingArticle.ImageCount = 1;
                    }
                }

                // 3. Araç uyumluluğunu (ProductVehicleCompat) ekle
                var vehicle = await dbContext.Vehicles.FirstOrDefaultAsync(v => v.VehicleOldId == vehicleOldId);
                if (vehicle != null)
                {
                    var compat = await dbContext.ProductVehicleCompats
                        .FirstOrDefaultAsync(c => c.ProductKey == productKey && c.VehicleId == vehicle.VehicleId);

                    if (compat == null)
                    {
                        dbContext.ProductVehicleCompats.Add(new ProductVehicleCompat
                        {
                            ProductKey = productKey,
                            VehicleId = vehicle.VehicleId,
                            Tecdoc = "RapidAPI",
                            CompatibilityNotes = "Sync via Vehicle Articles"
                        });
                    }
                }
            }

            await dbContext.SaveChangesAsync();
            _logger.LogInformation("Synced {Count} articles, products and compatibilities for VehicleOldId {VehicleId}", articles.Count, vehicleOldId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SyncArticlesToDbAsync for VehicleOldId: {VehicleId}", vehicleOldId);
        }
    }

    public async Task SyncArticlesAndOemsToDbAsync(List<RapidApiArticleDto> articles, string searchedOem)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            // 1. Pre-calculate product keys
            var productKeys = new List<string>();
            var productKeyToDto = new Dictionary<string, RapidApiArticleDto>(StringComparer.OrdinalIgnoreCase);
            
            foreach (var art in articles)
            {
                var cleanedNo = (art.ArticleNumber ?? art.ArticleNo ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                var brandName = art.BrandName?.Trim();
                var productKey = $"{brandName}_{cleanedNo}";
                
                if (!productKeyToDto.ContainsKey(productKey))
                {
                    productKeys.Add(productKey);
                    productKeyToDto[productKey] = art;
                }
            }

            if (!productKeys.Any()) return;

            // 2. Batch load existing entities
            var existingProducts = await dbContext.Products
                .Where(p => p.ProductKey != null && productKeys.Contains(p.ProductKey))
                .ToDictionaryAsync(p => p.ProductKey!, p => p, StringComparer.OrdinalIgnoreCase);

            var existingArticles = await dbContext.Articles
                .Where(a => a.ProductKey != null && productKeys.Contains(a.ProductKey))
                .ToDictionaryAsync(a => a.ProductKey!, a => a, StringComparer.OrdinalIgnoreCase);

            var existingImages = await dbContext.AllImages
                .Where(img => img.ProductKey != null && productKeys.Contains(img.ProductKey))
                .GroupBy(img => img.ProductKey!)
                .ToDictionaryAsync(g => g.Key, g => g.Select(img => img.ImageUrl).ToHashSet(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);

            var existingOems = await dbContext.Oemnumbers
                .Where(o => o.ProductKey != null && productKeys.Contains(o.ProductKey))
                .GroupBy(o => o.ProductKey!)
                .ToDictionaryAsync(g => g.Key, g => g.Select(o => o.OemNumber!).ToList(), StringComparer.OrdinalIgnoreCase);

            var supplierIds = articles
                .Where(art => art.SupplierId.HasValue && art.SupplierId.Value > 0)
                .Select(art => art.SupplierId!.Value)
                .Distinct()
                .ToList();

            var existingSuppliers = await dbContext.AllSuppliers
                .Where(s => supplierIds.Contains(s.SupplierId))
                .Select(s => s.SupplierId)
                .ToHashSetAsync();

            // Ensure all missing suppliers exist in database in a single batch
            var missingSupplierIds = supplierIds.Where(id => !existingSuppliers.Contains(id)).ToList();
            if (missingSupplierIds.Any())
            {
                foreach (var id in missingSupplierIds)
                {
                    var firstArt = articles.FirstOrDefault(a => a.SupplierId == id);
                    var sName = firstArt?.SupplierName ?? firstArt?.BrandName ?? $"Supplier {id}";
                    dbContext.AllSuppliers.Add(new AllSupplier
                    {
                        SupplierId = id,
                        SupplierName = sName,
                        IsInTdc = true,
                        IsActive = true,
                        CreatedAt = DateTime.Now
                    });
                }
                await dbContext.SaveChangesAsync();
                foreach (var id in missingSupplierIds)
                {
                    existingSuppliers.Add(id);
                }
            }

            // 3. Loop over unique product keys and sync in-memory
            foreach (var productKey in productKeys)
            {
                var art = productKeyToDto[productKey];
                var cleanedNo = (art.ArticleNumber ?? art.ArticleNo ?? "").Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                var brandName = art.BrandName?.Trim();

                // Sync Product
                if (!existingProducts.TryGetValue(productKey, out var existingProduct))
                {
                    existingProduct = new Product
                    {
                        ProductKey = productKey,
                        ProductNumber = art.ArticleNumber,
                        CleanedProductNumber = cleanedNo,
                        ProductName = art.GenericArticleName ?? "Bilinmeyen Ürün",
                        BrandName = brandName,
                        IsInTdc = true,
                        IsActive = true,
                        IsDeleted = false,
                        CreatedAt = DateTime.Now,
                        AllSupplierId = art.SupplierId,
                        EanNumber = art.EanNo?.EanNumbers
                    };
                    dbContext.Products.Add(existingProduct);
                    existingProducts[productKey] = existingProduct;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(existingProduct.CleanedProductNumber))
                    {
                        existingProduct.CleanedProductNumber = cleanedNo;
                    }
                    if (existingProduct.ProductName == existingProduct.ProductNumber || 
                        string.IsNullOrEmpty(existingProduct.ProductName) ||
                        existingProduct.ProductName == $"{existingProduct.BrandName} {existingProduct.ProductNumber}")
                    {
                        existingProduct.ProductName = art.GenericArticleName ?? existingProduct.ProductName;
                    }
                    if (art.SupplierId.HasValue && art.SupplierId.Value > 0)
                    {
                        existingProduct.AllSupplierId = art.SupplierId.Value;
                    }
                    if (art.EanNo != null && !string.IsNullOrWhiteSpace(art.EanNo.EanNumbers))
                    {
                        existingProduct.EanNumber = art.EanNo.EanNumbers;
                    }
                }

                // Sync Image
                if (!string.IsNullOrWhiteSpace(art.S3Image))
                {
                    if (!existingImages.TryGetValue(productKey, out var imagesSet))
                    {
                        imagesSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        existingImages[productKey] = imagesSet;
                    }

                    if (!imagesSet.Contains(art.S3Image))
                    {
                        var newImg = new AllImage
                        {
                            ProductKey = productKey,
                            ImageUrl = art.S3Image,
                            S3Url = art.S3Image,
                            MediaType = art.ArticleMediaType ?? "JPEG",
                            IsPrimary = true,
                            DisplayOrder = 1,
                            AllSupplierId = art.SupplierId
                        };
                        dbContext.AllImages.Add(newImg);
                        imagesSet.Add(art.S3Image);
                    }
                }

                // Sync Article
                if (!existingArticles.TryGetValue(productKey, out var existingArticle))
                {
                    existingArticle = new Article
                    {
                        ProductKey = productKey,
                        ArticleNumber = art.ArticleNumber ?? art.ArticleNo,
                        GenericArticleId = art.ArticleId,
                        ProductTitle = art.GenericArticleName ?? art.ArticleProductName,
                        ProductSubTitle = art.ArticleProductName,
                        SupplierId = art.SupplierId,
                        SpecificationsCount = art.AllSpecifications?.Count ?? 0,
                        InStock = 1,
                        ImageCount = !string.IsNullOrWhiteSpace(art.S3Image) ? 1 : 0
                    };
                    dbContext.Articles.Add(existingArticle);
                    existingArticles[productKey] = existingArticle;
                }
                else
                {
                    existingArticle.ArticleNumber = art.ArticleNumber ?? art.ArticleNo ?? existingArticle.ArticleNumber;
                    existingArticle.GenericArticleId = art.ArticleId;
                    existingArticle.ProductTitle = art.GenericArticleName ?? art.ArticleProductName ?? existingArticle.ProductTitle;
                    existingArticle.ProductSubTitle = art.ArticleProductName ?? existingArticle.ProductSubTitle;
                    if (art.SupplierId.HasValue && art.SupplierId.Value > 0)
                    {
                        existingArticle.SupplierId = art.SupplierId.Value;
                    }
                    if (art.AllSpecifications != null)
                    {
                        existingArticle.SpecificationsCount = art.AllSpecifications.Count;
                    }
                }

                // Sync OEM numbers (including original formatted values)
                if (!existingOems.TryGetValue(productKey, out var productOemList))
                {
                    productOemList = new List<string>();
                    existingOems[productKey] = productOemList;
                }

                var oemsToSync = new List<(string Raw, string Cleaned, string Brand)>();

                // Add OEMs from API response DTO
                if (art.OemNo != null)
                {
                    foreach (var oem in art.OemNo)
                    {
                        if (!string.IsNullOrWhiteSpace(oem.OemDisplayNo))
                        {
                            var raw = oem.OemDisplayNo.Trim();
                            var clean = raw.Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                            if (!oemsToSync.Any(x => x.Cleaned == clean))
                            {
                                oemsToSync.Add((raw, clean, oem.OemBrand ?? "GENERIC"));
                            }
                        }
                    }
                }

                // Add searched OEM as fallback if not empty
                if (!string.IsNullOrWhiteSpace(searchedOem))
                {
                    var raw = searchedOem.Trim();
                    var clean = raw.Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                    if (!oemsToSync.Any(x => x.Cleaned == clean))
                    {
                        oemsToSync.Add((raw, clean, "GENERIC"));
                    }
                }

                // Add new OEMs if clean version not found in productOemList
                foreach (var oemInfo in oemsToSync)
                {
                    bool oemExists = productOemList.Any(existingOem => 
                        existingOem.Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper() == oemInfo.Cleaned);

                    if (!oemExists)
                    {
                        var newOem = new Oemnumber
                        {
                            ProductKey = productKey,
                            OemNumber = oemInfo.Raw, // Keep original format
                            CleanedOemNumber = oemInfo.Cleaned,
                            Manufacturer = oemInfo.Brand,
                            ReferenceType = "OEM",
                            SearchLevel = "OEM"
                        };
                        dbContext.Oemnumbers.Add(newOem);
                        productOemList.Add(oemInfo.Raw);
                    }
                }
            }

            await dbContext.SaveChangesAsync();
            _logger.LogInformation("Successfully synced {Count} articles and mapped OEMs", articles.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in SyncArticlesAndOemsToDbAsync for OEM: {Oem}", searchedOem);
            try
            {
                var errorPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot", "search_error_log.txt");
                var errMsg = $"[{DateTime.Now}] Error in SyncArticlesAndOemsToDbAsync for OEM '{searchedOem}': {ex.Message}\nStack: {ex.StackTrace}\nInner: {ex.InnerException?.Message}\n\n";
                File.AppendAllText(errorPath, errMsg);
            }
            catch {}
            throw;
        }
    }

    #endregion

    #region Helper Methods

    private async Task EnsureSupplierExistsAsync(ApplicationDbContext context, int supplierId, string? supplierName)
    {
        try
        {
            var exists = await context.AllSuppliers.AnyAsync(s => s.SupplierId == supplierId);
            if (!exists)
            {
                var newSupplier = new AllSupplier
                {
                    SupplierId = supplierId,
                    SupplierName = !string.IsNullOrWhiteSpace(supplierName) ? supplierName : $"Supplier {supplierId}",
                    IsInTdc = true,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };
                context.AllSuppliers.Add(newSupplier);
                await context.SaveChangesAsync();
                _logger.LogInformation("Automatically registered stub supplier {SupplierId} ({SupplierName}) in AllSuppliers to satisfy foreign key constraints.", supplierId, newSupplier.SupplierName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to dynamically register stub supplier with ID: {SupplierId}", supplierId);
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
                if (valTrim == "WD") return "Sağ ve Sol yön (Değişken dönüşlü)";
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

    private async Task SaveJsonToFileAsync(string folderName, string fileName, string jsonContent)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_env.WebRootPath)) return;

            var basePath = Path.Combine(_env.WebRootPath, "json", folderName);
            if (!Directory.Exists(basePath))
            {
                Directory.CreateDirectory(basePath);
            }

            var filePath = Path.Combine(basePath, fileName);
            await File.WriteAllTextAsync(filePath, jsonContent);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not save JSON to {Folder}/{File}", folderName, fileName);
        }
    }

    #endregion
}
