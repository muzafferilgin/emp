using System.Collections.Generic;
using System.Threading.Tasks;

namespace EMP.Services.External;

public interface ICatalogService
{
    Task<List<RapidApiManufacturerDto>> GetManufacturersAsync(int typeId = 1, int langId = 23, int countryId = 255);
    Task<List<RapidApiModelDto>> GetModelsAsync(int manufacturerId, int typeId = 1, int langId = 23, int countryId = 255);
    Task<List<RapidApiEngineDto>> GetEnginesAsync(int modelId, int manufacturerId, int typeId = 1, int langId = 23, int countryId = 255);
    Task<List<RapidApiArticleDto>> GetArticlesForVehicleAsync(int carId, int langId = 23, int countryId = 255);
    Task<List<RapidApiArticleDto>> SearchArticlesByNumberAsync(string articleNumber, int langId = 23);
    Task<List<int>> GetCompatibleVehiclesForArticleAsync(int articleId, int langId = 23, int countryId = 255);
    Task<List<RapidApiCategoryDto>> GetCategoriesAsync(int? brandId, int? modelId, int? vehicleId, int typeId = 1, int langId = 23, int countryId = 255);
    Task<List<RapidApiArticleDto>> GetArticlesForVehicleAndCategoryAsync(int vehicleId, int categoryId, int typeId = 1, int langId = 23, int countryId = 255);
    Task<List<RapidApiCriteriaDto>> GetArticleCriteriaAsync(int typeId, int productId, int vehicleId, int supplierId, int langId = 23, int countryId = 255);
    Task<List<RapidApiArticleDto>> GetOemsByArticleIdsAsync(List<int> articleIds);
    Task<Dictionary<string, RapidApiCategoryTreeDto>> GetCategoryTreeAsync(int typeId = 1, int langId = 23);
    Task<bool> SyncCategoryTreeToDbAsync(int typeId = 1, int langId = 23);
    Task<List<RapidApiCategoryForVehicleDto>> GetCategoriesByVehicleAsync(int vehicleId, int typeId = 1, int langId = 23);
    Task<Dictionary<string, RapidApiCategoryTreeDto>> GetCategoriesByVehicleTreeAsync(int vehicleId, int typeId = 1, int langId = 23);
    Task<Dictionary<string, RapidApiCategoryV3Dto>> GetCategoriesByVehicleV3Async(int vehicleId, int typeId = 1, int langId = 23);
    Task<List<RapidApiArticleCategoryDto>> GetArticleCategoriesAsync(int articleId, int langId = 23);
    Task<Dictionary<string, RapidApiCategoryTreeDto>> SearchCategoriesAsync(string searchText, int typeId = 1, int langId = 23);
    Task<List<RapidApiProductTypeDto>> GetProductTypesAsync(int langId = 23);
    Task<RapidApiArticleDetailDto?> GetArticleDetailAsync(int articleId, int langId = 23);
    Task<RapidApiCompleteArticleDetailDto?> GetCompleteArticleDetailAsync(int articleId, int typeId = 1, int langId = 23, int countryFilterId = 63);
    Task<List<RapidApiArticleSpecificationDto>> GetArticleSpecificationsAsync(int articleId, int langId = 23, int countryFilterId = 63);
    Task<List<RapidApiArticleWithSpecsDto>> GetBulkArticleSpecificationsAsync(List<int> articleIds, int langId = 23);
    Task<List<RapidApiArticleListItemDto>> GetArticlesByVehicleAndCategoryAsync(int vehicleId, int categoryId, int typeId = 1, int langId = 23);
    Task<List<RapidApiArticleListItemDto>> GetArticlesByVehicleAndCategoryPostAsync(int vehicleId, int categoryId, int typeId = 1, int langId = 23);
    Task<List<RapidApiCompatibleCarDto>> GetCompatibleVehiclesByNoAsync(string articleNo, int supplierId, int typeId = 1, int langId = 23, int countryFilterId = 255);
    Task<List<RapidApiAccessoryItemDto>> GetAccessoryPartsAsync(int articleId, int langId = 23, int countryFilterId = 255);
    Task<List<RapidApiArticleSpecificationDto>> GetVehicleCriteriaAsync(int vehicleId, int typeId = 1, int langId = 23, int countryFilterId = 255);
    Task<List<RapidApiDiagramCoordinateDto>> GetDiagramCoordinatesAsync(int articleId);
    Task<List<RapidApiArticlePartDto>> GetArticlePartsAsync(int articleId, int langId = 23, int countryFilterId = 255);
    Task<List<RapidApiArticleMediaDto>> GetArticleMediaAsync(int articleId, int langId = 23);
    Task<List<RapidApiArticleMediaDto>> GetArticleMediaPostAsync(int articleId, int langId = 23);
    Task<List<RapidApiArticleListItemDto>> GetCrossReferencesAsync(int articleId, int langId = 23);
    Task<List<RapidApiArticleListItemDto>> GetCrossReferencesOENumberAsync(int articleId, int langId = 23);
    Task<List<RapidApiEquivalentOemDto>> GetEquivalentOemNumbersAsync(string articleOemNo, int langId = 23);
    Task<List<RapidApiCrossReferenceOemDto>> GetCrossReferencesThroughOemNumbersAsync(int articleId, int supplierId, int langId = 23);
    Task<List<RapidApiCrossReferenceOemDto>> GetCrossReferencesThroughOemNumbersPostAsync(string articleNo, int supplierId, int langId = 23);
    Task<RapidApiVinCheckResponseDto?> CheckVinAsync(string vinNo);
    Task<RapidApiVinDecoderV1Dto?> DecodeVinV1Async(string vinNo);
    Task<RapidApiVinDecoderV2Dto?> DecodeVinV2Async(string vinNo);
    Task<List<RapidApiVinDecoderV3SectionDto>> DecodeVinV3Async(string vinNo);
    Task<RapidApiVinAllInOneParsedResponseDto?> DecodeVinAllInOneAsync(string vinNo);
    Task<RapidApiDeprecatedArticleListResponseDto?> SearchAnalogSparePartsByArticleNoAsync(string articleNo, int langId = 23);
    Task<RapidApiCrossReferenceResponseDto?> GetCrossReferencesByArticleNoAsync(string articleNo, int supplierId);
    Task<RapidApiSearchByArticleNoResponseDto?> SearchArticlesByArticleNoAsync(string articleNo, int langId = 23);
    Task<RapidApiSearchByArticleNoResponseDto?> SearchArticlesByArticleNoAndSupplierIdAsync(string articleNo, int supplierId, int langId = 23);
    Task<List<RapidApiOemSearchResultDto>> SearchArticlesByOemAsync(string oemNo, int langId = 23);
    Task<RapidApiSearchArticlesByArticleNoV2ResponseDto?> SearchArticlesByArticleNoV2Async(string articleNo, string articleType = "ArticleNumber", int langId = 23);
    Task<System.Text.Json.JsonElement?> GetOemPartsByVehicleIdAsync(int typeId, int vehicleId, string searchParam, int langId = 23);
    Task<RapidApiCompatibleCarsByArticleNoResponseDto?> GetCompatibleCarsByArticleNoAsync(string articleNo, int typeId = 1, int langId = 23, int countryFilterId = 255);
    Task<RapidApiAnalogSparePartsResponseDto?> GetAnalogSparePartsByOemNoAsync(string oemNo);
    Task<RapidApiOemCrossReferenceResponseDto?> GetOemCrossReferencesByOemNoAsync(string oemNo);
    Task<List<RapidApiOemVehicleDto>> GetVehiclesByOemNoAsync(string articleOemNo, int manufacturerId, int typeId = 1, int langId = 23, int countryFilterId = 255);
    Task<RapidApiArticleDetailsByNoResponseDto?> GetArticleDetailsByNoAsync(string articleNo, int typeId = 1, int langId = 23, int countryFilterId = 255);
    Task<RapidApiSearchArticlesByArticleNoV2ResponseDto?> SearchCrossNumbersAsync(string articleNo, string articleType = "ArticleNumber", int langId = 23);
    Task<RapidApiCompatibleCarsByArticleNoResponseDto?> GetCompatibleCarsListByArticleNoPostAsync(string articleNo, int supplierId, int typeId = 1, int langId = 23, int countryFilterId = 255);
    Task SyncArticleDetailToProductAsync(string productKey, RapidApiArticleDetailDto detail);
    Task SyncCompleteArticleDetailToProductAsync(string productKey, RapidApiCompleteArticleDetailDto detail);
    Task SyncArticlesToDbAsync(int vehicleOldId, List<RapidApiArticleDto> articles);
    Task SyncArticlesAndOemsToDbAsync(List<RapidApiArticleDto> articles, string searchedOem);
}

