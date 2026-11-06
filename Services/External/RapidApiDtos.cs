using System.Text.Json;
using System.Text.Json.Serialization;


namespace EMP.Services.External;

public class RapidApiManufacturerDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    public string? LogoPath { get; set; }

    public bool IsPopular { get; set; } = false;
}

public class RapidApiModelDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("modelYearFrom")]
    public string? ModelYearFrom { get; set; }

    [JsonPropertyName("modelYearTo")]
    public string? ModelYearTo { get; set; }
}

public class RapidApiModelResponse
{
    [JsonPropertyName("models")]
    public List<RapidApiModelDto> Models { get; set; } = new();
}

public class RapidApiEngineResponse
{
    [JsonPropertyName("modelTypes")]
    public List<RapidApiEngineDto> Engines { get; set; } = new();
}

public class RapidApiEngineDto
{
    [JsonPropertyName("vehicleId")]
    public int Id { get; set; }

    [JsonPropertyName("typeEngineName")]
    public string Name { get; set; } = "";

    [JsonPropertyName("powerPs")]
    public string? PowerHpFrom { get; set; }

    [JsonPropertyName("powerKw")]
    public string? PowerKwFrom { get; set; }

    [JsonPropertyName("capacityTech")]
    public string? CapacityTech { get; set; }

    [JsonPropertyName("capacityTax")]
    public string? CylinderCapacity { get; set; }

    [JsonPropertyName("engineCodes")]
    public string? EngCodes { get; set; }

    [JsonPropertyName("bodyType")]
    public string? BodyType { get; set; }

    [JsonPropertyName("driveType")]
    public string? DriveType { get; set; }

    [JsonPropertyName("numberOfCylinders")]
    public int? NumberOfCylinders { get; set; }

    [JsonPropertyName("numberOfValves")]
    public int? NumberOfValves { get; set; }
    
    [JsonPropertyName("brakeSystem")]
    public string? BrakeSystem { get; set; }
    
    [JsonPropertyName("catalysatorType")]
    public string? CatalysatorType { get; set; }
    
    [JsonPropertyName("constructionIntervalStart")]
    public string? ConstructionIntervalStart { get; set; }
    
    [JsonPropertyName("constructionIntervalEnd")]
    public string? ConstructionIntervalEnd { get; set; }

    [JsonPropertyName("fuelType")]
    public string? FuelType { get; set; }
}

public class RapidApiArticleDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    private string _articleNumber = "";
    [JsonPropertyName("articleNumber")]
    public string ArticleNumber
    {
        get => !string.IsNullOrEmpty(_articleNumber) ? _articleNumber : (ArticleNo ?? "");
        set => _articleNumber = value ?? "";
    }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    private string _brandName = "";
    [JsonPropertyName("brandName")]
    public string BrandName
    {
        get => !string.IsNullOrEmpty(_brandName) ? _brandName : (SupplierName ?? "");
        set => _brandName = value ?? "";
    }

    [JsonPropertyName("genericArticleName")]
    public string GenericArticleName { get; set; } = "";

    [JsonPropertyName("articleProductName")]
    public string? ArticleProductName { get; set; }

    [JsonPropertyName("supplierId")]
    public int? SupplierId { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("articleMediaType")]
    public string? ArticleMediaType { get; set; }

    [JsonPropertyName("articleMediaFileName")]
    public string? ArticleMediaFileName { get; set; }

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }

    [JsonPropertyName("allSpecifications")]
    public List<RapidApiCriteriaDetailDto>? AllSpecifications { get; set; }

    [JsonPropertyName("oemNo")]
    public List<RapidApiOemDto>? OemNo { get; set; }

    [JsonPropertyName("compatibleCars")]
    public List<RapidApiCompatibleCarDto>? CompatibleCars { get; set; }

    [JsonPropertyName("eanNo")]
    public RapidApiEanDto? EanNo { get; set; }
}

public class RapidApiCriteriaDetailDto
{
    [JsonPropertyName("criteriaName")]
    public string? CriteriaName { get; set; }

    [JsonPropertyName("criteriaValue")]
    public string? CriteriaValue { get; set; }
}

public class RapidApiOemDto
{
    [JsonPropertyName("oemBrand")]
    public string? OemBrand { get; set; }

    [JsonPropertyName("oemDisplayNo")]
    public string? OemDisplayNo { get; set; }
}

public class RapidApiCompatibleCarDto
{
    [JsonPropertyName("vehicleId")]
    public int VehicleId { get; set; }

    [JsonPropertyName("modelId")]
    public int ModelId { get; set; }

    [JsonPropertyName("manufacturerName")]
    public string ManufacturerName { get; set; } = string.Empty;

    [JsonPropertyName("modelName")]
    public string ModelName { get; set; } = string.Empty;

    [JsonPropertyName("typeEngineName")]
    public string TypeEngineName { get; set; } = string.Empty;

    [JsonPropertyName("constructionIntervalStart")]
    public string? ConstructionIntervalStart { get; set; }

    [JsonPropertyName("constructionIntervalEnd")]
    public string? ConstructionIntervalEnd { get; set; }
}

public class RapidApiEanDto
{
    [JsonPropertyName("eanNumbers")]
    public string? EanNumbers { get; set; }
}

public class RapidApiArticleLookupResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiArticleDto> Articles { get; set; } = new();
}

public class RapidApiCategoryDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("parentId")]
    public int? ParentId { get; set; }

    [JsonPropertyName("hasChildren")]
    public bool HasChildren { get; set; }
}

public class RapidApiCriteriaDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("values")]
    public List<RapidApiCriteriaValueDto> Values { get; set; } = new();
}

public class RapidApiCriteriaValueDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("value")]
    public string Value { get; set; } = "";
}

public class RapidApiCategoryTreeDto
{
    [JsonPropertyName("categoryId")]
    public int CategoryId { get; set; }

    [JsonPropertyName("categoryName")]
    public string CategoryName { get; set; } = "";

    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("productId")]
    public int? ProductId { get; set; }

    [JsonPropertyName("children")]
    public Dictionary<string, RapidApiCategoryTreeDto> Children { get; set; } = new();
}

public class RapidApiCategoryTreeResponseDto
{
    public Dictionary<string, RapidApiCategoryTreeDto> Categories { get; set; } = new();
}

public class PolymorphicChildrenConverter : JsonConverter<Dictionary<string, RapidApiCategoryV3Dto>>
{
    public override Dictionary<string, RapidApiCategoryV3Dto> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartArray)
        {
            // Empty array "children": []
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) { }
            return new Dictionary<string, RapidApiCategoryV3Dto>();
        }

        if (reader.TokenType == JsonTokenType.StartObject)
        {
            return JsonSerializer.Deserialize<Dictionary<string, RapidApiCategoryV3Dto>>(ref reader, options) ?? new Dictionary<string, RapidApiCategoryV3Dto>();
        }

        throw new JsonException($"Unexpected token type {reader.TokenType} when deserializing children.");
    }

    public override void Write(Utf8JsonWriter writer, Dictionary<string, RapidApiCategoryV3Dto> value, JsonSerializerOptions options)
    {
        JsonSerializer.Serialize(writer, value, options);
    }
}

public class RapidApiCategoryV3ResponseDto
{
    public Dictionary<string, RapidApiCategoryV3Dto> Categories { get; set; } = new();
}

public class RapidApiCategoryV3Dto
{
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    [JsonPropertyName("children")]
    [JsonConverter(typeof(PolymorphicChildrenConverter))]
    public Dictionary<string, RapidApiCategoryV3Dto> Children { get; set; } = new();
}


public class RapidApiArticleCategoryDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string ArticleNo { get; set; } = string.Empty;

    [JsonPropertyName("categoryId")]
    public int CategoryId { get; set; }

    [JsonPropertyName("categoryParentId")]
    public int? CategoryParentId { get; set; }

    [JsonPropertyName("categoryName")]
    public string CategoryName { get; set; } = string.Empty;

    [JsonPropertyName("vehicleTypes")]
    public string VehicleTypes { get; set; } = string.Empty;

    [JsonPropertyName("categoryParentName")]
    public List<RapidApiCategoryParentDto> CategoryParentName { get; set; } = new();
}

public class RapidApiCategoryParentDto
{
    [JsonPropertyName("categoryId")]
    public int CategoryId { get; set; }

    [JsonPropertyName("categoryName")]
    public string CategoryName { get; set; } = string.Empty;
}

public class RapidApiCategoryForVehicleDto
{
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("categoryName1")]
    public string? CategoryName1 { get; set; }
    [JsonPropertyName("categoryId1")]
    public int? CategoryId1 { get; set; }

    [JsonPropertyName("categoryName2")]
    public string? CategoryName2 { get; set; }
    [JsonPropertyName("categoryId2")]
    public int? CategoryId2 { get; set; }

    [JsonPropertyName("categoryName3")]
    public string? CategoryName3 { get; set; }
    [JsonPropertyName("categoryId3")]
    public int? CategoryId3 { get; set; }

    [JsonPropertyName("categoryName4")]
    public string? CategoryName4 { get; set; }
    [JsonPropertyName("categoryId4")]
    public int? CategoryId4 { get; set; }
}

public class RapidApiProductTypeDto
{
    [JsonPropertyName("productId")]
    public int ProductId { get; set; }

    [JsonPropertyName("productName")]
    public string ProductName { get; set; } = string.Empty;
}

public class RapidApiArticleDetailDto
{
    [JsonPropertyName("articleId")]
    public string ArticleId { get; set; } = string.Empty;

    [JsonPropertyName("article")]
    public RapidApiArticleInfoDto Article { get; set; } = new();

    [JsonPropertyName("articleAllSpecifications")]
    public List<RapidApiArticleSpecificationDto> Specifications { get; set; } = new();

    [JsonPropertyName("articleEanNo")]
    public RapidApiArticleEanDto? EanNo { get; set; }

    [JsonPropertyName("articleOemNo")]
    public List<RapidApiArticleOemDto> OemNumbers { get; set; } = new();
}

public class RapidApiCompleteArticleDetailResponseDto
{
    [JsonPropertyName("article")]
    public RapidApiCompleteArticleDetailDto Article { get; set; } = new();
}

public class RapidApiCompleteArticleDetailDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string ArticleNo { get; set; } = string.Empty;

    [JsonPropertyName("articleProductName")]
    public string ArticleProductName { get; set; } = string.Empty;

    [JsonPropertyName("supplierName")]
    public string SupplierName { get; set; } = string.Empty;

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("allSpecifications")]
    public List<RapidApiArticleSpecificationDto> Specifications { get; set; } = new();

    [JsonPropertyName("eanNo")]
    public RapidApiArticleEanDto? EanNo { get; set; }

    [JsonPropertyName("oemNo")]
    public List<RapidApiArticleOemDto> OemNumbers { get; set; } = new();

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }

    [JsonPropertyName("compatibleCars")]
    public List<RapidApiCompatibleCarDto> CompatibleCars { get; set; } = new();

    [JsonPropertyName("articleInfo")]
    public RapidApiArticleInfoDto? ArticleInfo { get; set; }
}

public class RapidApiCompatibleCarsResponseDto
{
    [JsonPropertyName("compatibleCars")]
    public List<RapidApiCompatibleCarDto> CompatibleCars { get; set; } = new();
}

public class RapidApiCompatibleCarsByNoResponseDto
{
    [JsonPropertyName("countArticles")]
    public int Count { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiArticleWithCompatCarsDto> Articles { get; set; } = new();
}

public class RapidApiArticleWithCompatCarsDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string ArticleNo { get; set; } = string.Empty;

    [JsonPropertyName("articleProductName")]
    public string ArticleProductName { get; set; } = string.Empty;

    [JsonPropertyName("supplierName")]
    public string SupplierName { get; set; } = string.Empty;

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("compatibleCars")]
    public List<RapidApiCompatibleCarDto> CompatibleCars { get; set; } = new();
}

public class RapidApiArticleInfoDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string ArticleNo { get; set; } = string.Empty;

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("supplierName")]
    public string SupplierName { get; set; } = string.Empty;

    [JsonPropertyName("articleProductName")]
    public string ArticleProductName { get; set; } = string.Empty;

    [JsonPropertyName("isAccessory")]
    public int IsAccessory { get; set; }
}

public class RapidApiAccessoryItemDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("articleProductName")]
    public string? ArticleProductName { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }
}

public class RapidApiAccessoryResponseDto
{
    [JsonPropertyName("articles")]
    public List<RapidApiAccessoryItemDto> Articles { get; set; } = new();
}

public class RapidApiArticleSpecificationDto
{
    [JsonPropertyName("criteriaName")]
    public string CriteriaName { get; set; } = string.Empty;

    [JsonPropertyName("criteriaValue")]
    public string CriteriaValue { get; set; } = string.Empty;
}

public class RapidApiArticleEanDto
{
    [JsonPropertyName("eanNumbers")]
    public string EanNumbers { get; set; } = string.Empty;
}

public class RapidApiArticleOemDto
{
    [JsonPropertyName("oemBrand")]
    public string OemBrand { get; set; } = string.Empty;

    [JsonPropertyName("oemDisplayNo")]
    public string OemDisplayNo { get; set; } = string.Empty;
}

public class RapidApiBulkArticleSpecsRequestDto
{
    [JsonPropertyName("langId")]
    public int LangId { get; set; }

    [JsonPropertyName("articleIds")]
    public List<int> ArticleIds { get; set; } = new();
}

public class RapidApiBulkArticleSpecsResponseDto
{
    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiArticleWithSpecsDto> Articles { get; set; } = new();
}

public class RapidApiArticleWithSpecsDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("allSpecifications")]
    public List<RapidApiArticleSpecificationDto> Specifications { get; set; } = new();
}

public class RapidApiArticleListResponseDto
{
    [JsonPropertyName("countArticles")]
    public int Count { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiArticleListItemDto> Articles { get; set; } = new();
}

public class RapidApiArticleListItemDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string ArticleNo { get; set; } = string.Empty;

    [JsonPropertyName("supplierName")]
    public string SupplierName { get; set; } = string.Empty;

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("articleProductName")]
    public string ArticleProductName { get; set; } = string.Empty;

    [JsonPropertyName("productId")]
    public int? ProductId { get; set; }

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }
}

public class RapidApiCategoryForVehicleResponseDto
{
    [JsonPropertyName("categories")]
    public List<RapidApiCategoryForVehicleDto> Categories { get; set; } = new();
}

public class RapidApiOemResponseDto
{
    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiArticleDto> Articles { get; set; } = new();
}

public class RapidApiDiagramCoordinateDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string ArticleNo { get; set; } = string.Empty;

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("supplierName")]
    public string SupplierName { get; set; } = string.Empty;

    [JsonPropertyName("articleMediaFileName")]
    public string ArticleMediaFileName { get; set; } = string.Empty;

    [JsonPropertyName("articleMediaType")]
    public string ArticleMediaType { get; set; } = string.Empty;

    [JsonPropertyName("senCoordId")]
    public int SenCoordId { get; set; }

    [JsonPropertyName("senCoordX")]
    public int SenCoordX { get; set; }

    [JsonPropertyName("senCoordY")]
    public int SenCoordY { get; set; }

    [JsonPropertyName("senCoordWidth")]
    public int SenCoordWidth { get; set; }

    [JsonPropertyName("senCoordHeight")]
    public int SenCoordHeight { get; set; }

    [JsonPropertyName("senCordType")]
    public string SenCordType { get; set; } = string.Empty;

    [JsonPropertyName("s3image")]
    public string S3Image { get; set; } = string.Empty;
}

public class RapidApiArticlePartResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiArticlePartDto> Articles { get; set; } = new();
}

public class RapidApiArticlePartDto
{
    [JsonPropertyName("articleNo")]
    public string ArticleNo { get; set; } = string.Empty;

    [JsonPropertyName("articleStatus")]
    public string? ArticleStatus { get; set; }

    [JsonPropertyName("articleProductName")]
    public string? ArticleProductName { get; set; }

    [JsonPropertyName("articleCriteria")]
    public string? ArticleCriteria { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("orderInList")]
    public int OrderInList { get; set; }
}

public class RapidApiArticleMediaDto
{
    [JsonPropertyName("articleMediaType")]
    public string? ArticleMediaType { get; set; }

    [JsonPropertyName("articleMediaFileName")]
    public string? ArticleMediaFileName { get; set; }

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("mediaInformation")]
    public string? MediaInformation { get; set; }

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }
}

public class RapidApiEquivalentOemDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleSearchNo")]
    public string? ArticleSearchNo { get; set; }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("oemNo")]
    public List<RapidApiArticleOemDto> OemNumbers { get; set; } = new();
}

public class RapidApiCrossReferenceOemListResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiCrossReferenceOemDto> Articles { get; set; } = new();
}

public class RapidApiCrossReferenceOemDto
{
    [JsonPropertyName("articleBrandRoot")]
    public string? ArticleBrandRoot { get; set; }

    [JsonPropertyName("articleNumberRoot")]
    public string? ArticleNumberRoot { get; set; }

    [JsonPropertyName("crossManufacturerName")]
    public string? CrossManufacturerName { get; set; }

    [JsonPropertyName("crossNumber")]
    public string? CrossNumber { get; set; }

    [JsonPropertyName("searchLevel")]
    public string? SearchLevel { get; set; }

    [JsonPropertyName("articleMediaFileName")]
    public string? ArticleMediaFileName { get; set; }

    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("articleMediaType")]
    public string? ArticleMediaType { get; set; }

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }
}

public class RapidApiVinCheckResponseDto
{
    [JsonPropertyName("data")]
    public RapidApiVinCheckDataDto? Data { get; set; }

    [JsonPropertyName("status")]
    public int Status { get; set; }
}

public class RapidApiVinCheckDataDto
{
    [JsonPropertyName("matchingModels")]
    public RapidApiVinCheckMatchingModelsDto? MatchingModels { get; set; }

    [JsonPropertyName("matchingVehicles")]
    public RapidApiVinCheckMatchingVehiclesDto? MatchingVehicles { get; set; }

    [JsonPropertyName("matchingManufacturers")]
    public RapidApiVinCheckMatchingManufacturersDto? MatchingManufacturers { get; set; }

    [JsonPropertyName("matchingVehiclesCount")]
    public int MatchingVehiclesCount { get; set; }
}

public class RapidApiVinCheckMatchingModelsDto
{
    [JsonPropertyName("array")]
    public List<RapidApiVinMatchingModelDto> Array { get; set; } = new();
}

public class RapidApiVinCheckMatchingVehiclesDto
{
    [JsonPropertyName("array")]
    public List<RapidApiVinMatchingVehicleDto> Array { get; set; } = new();
}

public class RapidApiVinCheckMatchingManufacturersDto
{
    [JsonPropertyName("array")]
    public List<RapidApiVinMatchingManufacturerDto> Array { get; set; } = new();
}

public class RapidApiVinMatchingModelDto
{
    [JsonPropertyName("manuId")]
    public int ManuId { get; set; }

    [JsonPropertyName("modelId")]
    public int ModelId { get; set; }

    [JsonPropertyName("modelName")]
    public string? ModelName { get; set; }
}

public class RapidApiVinMatchingVehicleDto
{
    [JsonPropertyName("manuId")]
    public int ManuId { get; set; }

    [JsonPropertyName("carName")]
    public string? CarName { get; set; }

    [JsonPropertyName("modelId")]
    public int ModelId { get; set; }

    [JsonPropertyName("vehicleId")]
    public int VehicleId { get; set; }

    [JsonPropertyName("linkageTargetType")]
    public string? LinkageTargetType { get; set; }

    [JsonPropertyName("subLinkageTargetType")]
    public string? SubLinkageTargetType { get; set; }

    [JsonPropertyName("vehicleTypeDescription")]
    public string? VehicleTypeDescription { get; set; }
}

public class RapidApiVinMatchingManufacturerDto
{
    [JsonPropertyName("manuId")]
    public int ManuId { get; set; }

    [JsonPropertyName("manuName")]
    public string? ManuName { get; set; }
}

public class RapidApiVinDecoderV1Dto
{
    [JsonPropertyName("vin")]
    public string? Vin { get; set; }

    [JsonPropertyName("wmi")]
    public string? Wmi { get; set; }

    [JsonPropertyName("vds")]
    public string? Vds { get; set; }

    [JsonPropertyName("vis")]
    public string? Vis { get; set; }

    [JsonPropertyName("region")]
    public string? Region { get; set; }

    [JsonPropertyName("country")]
    public string? Country { get; set; }

    [JsonPropertyName("manufacturer")]
    public string? Manufacturer { get; set; }

    [JsonPropertyName("modelYear")]
    public List<int> ModelYear { get; set; } = new();
}

public class RapidApiVinDecoderV2Dto
{
    [JsonPropertyName("error_text")]
    public string? ErrorText { get; set; }

    [JsonPropertyName("vehicle_descriptor")]
    public string? VehicleDescriptor { get; set; }

    [JsonPropertyName("make")]
    public string? Make { get; set; }

    [JsonPropertyName("manufacturer_name")]
    public string? ManufacturerName { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("model_year")]
    public string? ModelYear { get; set; }

    [JsonPropertyName("plant_city")]
    public string? PlantCity { get; set; }

    [JsonPropertyName("trim")]
    public string? Trim { get; set; }

    [JsonPropertyName("vehicle_type")]
    public string? VehicleType { get; set; }

    [JsonPropertyName("plant_country")]
    public string? PlantCountry { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("body_class")]
    public string? BodyClass { get; set; }

    [JsonPropertyName("doors")]
    public string? Doors { get; set; }

    [JsonPropertyName("gross_vehicle_weight_rating_from")]
    public string? GrossVehicleWeightRatingFrom { get; set; }

    [JsonPropertyName("gross_vehicle_weight_rating_to")]
    public string? GrossVehicleWeightRatingTo { get; set; }

    [JsonPropertyName("bed_type")]
    public string? BedType { get; set; }

    [JsonPropertyName("cab_type")]
    public string? CabType { get; set; }

    [JsonPropertyName("trailer_type_connection")]
    public string? TrailerTypeConnection { get; set; }

    [JsonPropertyName("trailer_body_type")]
    public string? TrailerBodyType { get; set; }

    [JsonPropertyName("custom_motorcycle_type")]
    public string? CustomMotorcycleType { get; set; }

    [JsonPropertyName("motorcycle_suspension_type")]
    public string? MotorcycleSuspensionType { get; set; }

    [JsonPropertyName("motorcycle_chassis_type")]
    public string? MotorcycleChassisType { get; set; }

    [JsonPropertyName("bus_floor_configuration_type")]
    public string? BusFloorConfigurationType { get; set; }

    [JsonPropertyName("bus_type")]
    public string? BusType { get; set; }

    [JsonPropertyName("engine_number_of_cylinders")]
    public string? EngineNumberOfCylinders { get; set; }

    [JsonPropertyName("displacement_(cc)")]
    public string? DisplacementCc { get; set; }

    [JsonPropertyName("displacement_(ci)")]
    public string? DisplacementCi { get; set; }

    [JsonPropertyName("displacement_(l)")]
    public string? DisplacementL { get; set; }

    [JsonPropertyName("fuel_type_-_primary")]
    public string? FuelTypePrimary { get; set; }

    [JsonPropertyName("engine_configuration")]
    public string? EngineConfiguration { get; set; }

    [JsonPropertyName("engine_brake_(hp)_from")]
    public string? EngineBrakeHpFrom { get; set; }

    [JsonPropertyName("engine_manufacturer")]
    public string? EngineManufacturer { get; set; }

    [JsonPropertyName("pretensioner")]
    public string? Pretensioner { get; set; }

    [JsonPropertyName("seat_belt_type")]
    public string? SeatBeltType { get; set; }

    [JsonPropertyName("other_restraint_system_info")]
    public string? OtherRestraintSystemInfo { get; set; }

    [JsonPropertyName("front_air_bag_locations")]
    public string? FrontAirBagLocations { get; set; }

    [JsonPropertyName("knee_air_bag_locations")]
    public string? KneeAirBagLocations { get; set; }

    [JsonPropertyName("side_air_bag_locations")]
    public string? SideAirBagLocations { get; set; }
}

public class RapidApiVinDecoderV3SectionDto
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("information")]
    public Dictionary<string, string> Information { get; set; } = new();
}

public class RapidApiVinAllInOneResponseDto
{
    [JsonPropertyName("vin-data-1")]
    public RapidApiVinAllInOneSectionDto? VinData1 { get; set; }

    [JsonPropertyName("vin-data-2")]
    public RapidApiVinAllInOneSectionDto? VinData2 { get; set; }

    [JsonPropertyName("vin-data-3")]
    public RapidApiVinAllInOneSectionDto? VinData3 { get; set; }
}

public class RapidApiVinAllInOneSectionDto
{
    [JsonPropertyName("content")]
    public string? Content { get; set; }

    [JsonPropertyName("statusCode")]
    public int StatusCode { get; set; }

    [JsonPropertyName("successful")]
    public bool Successful { get; set; }
}

public class RapidApiVinAllInOneParsedResponseDto
{
    public RapidApiVinDecoderV1Dto? V1 { get; set; }
    public RapidApiVinDecoderV2Dto? V2 { get; set; }
    public List<RapidApiVinDecoderV3SectionDto>? V3 { get; set; }
}

public class RapidApiDeprecatedArticleDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("articleProductName")]
    public string? ArticleProductName { get; set; }

    [JsonPropertyName("foundVia")]
    public string? FoundVia { get; set; }
}

public class RapidApiDeprecatedArticleListResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiDeprecatedArticleDto> Articles { get; set; } = new();
}

public class RapidApiCrossReferenceArticleDto
{
    [JsonPropertyName("articleBrandRoot")]
    public string? ArticleBrandRoot { get; set; }

    [JsonPropertyName("articleNumberRoot")]
    public string? ArticleNumberRoot { get; set; }

    [JsonPropertyName("crossManufacturerName")]
    public string? CrossManufacturerName { get; set; }

    [JsonPropertyName("crossNumber")]
    public string? CrossNumber { get; set; }

    [JsonPropertyName("searchLevel")]
    public string? SearchLevel { get; set; }

    [JsonPropertyName("articleMediaFileName")]
    public string? ArticleMediaFileName { get; set; }

    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("articleMediaType")]
    public string? ArticleMediaType { get; set; }

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }
}

public class RapidApiCrossReferenceResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiCrossReferenceArticleDto> Articles { get; set; } = new();
}

public class RapidApiSearchByArticleNoResponseDto
{
    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiArticleDto> Articles { get; set; } = new();
}

public class RapidApiOemSearchResultDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleSearchNo")]
    public string? ArticleSearchNo { get; set; }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("articleProductName")]
    public string? ArticleProductName { get; set; }

    [JsonPropertyName("manufacturerId")]
    public int ManufacturerId { get; set; }

    [JsonPropertyName("manufacturerName")]
    public string? ManufacturerName { get; set; }

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("articleMediaType")]
    public string? ArticleMediaType { get; set; }

    [JsonPropertyName("articleMediaFileName")]
    public string? ArticleMediaFileName { get; set; }

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }
}

public class RapidApiSearchArticlesByArticleNoV2Dto
{
    [JsonPropertyName("articleSearchNo")]
    public string? ArticleSearchNo { get; set; }

    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("articleProductName")]
    public string? ArticleProductName { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("articleMediaType")]
    public string? ArticleMediaType { get; set; }

    [JsonPropertyName("articleMediaFileName")]
    public string? ArticleMediaFileName { get; set; }

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }
}

public class RapidApiSearchArticlesByArticleNoV2ResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiSearchArticlesByArticleNoV2Dto> Articles { get; set; } = new();
}

public class RapidApiCompatibleCarsByArticleNoArticleDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("articleProductName")]
    public string? ArticleProductName { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("compatibleCars")]
    public List<RapidApiCompatibleCarDto> CompatibleCars { get; set; } = new();
}

public class RapidApiCompatibleCarsByArticleNoResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiCompatibleCarsByArticleNoArticleDto> Articles { get; set; } = new();
}

public class RapidApiAnalogSparePartDto
{
    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("crossManufacturerName")]
    public string? CrossManufacturerName { get; set; }

    [JsonPropertyName("crossNumber")]
    public string? CrossNumber { get; set; }

    [JsonPropertyName("searchLevel")]
    public string? SearchLevel { get; set; }
}

public class RapidApiAnalogSparePartsResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiAnalogSparePartDto> Articles { get; set; } = new();
}

public class RapidApiOemCrossReferenceDto
{
    [JsonPropertyName("crossManufacturerName")]
    public string? CrossManufacturerName { get; set; }

    [JsonPropertyName("crossNumber")]
    public string? CrossNumber { get; set; }
}

public class RapidApiOemCrossReferenceResponseDto
{
    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiOemCrossReferenceDto> Articles { get; set; } = new();
}

public class RapidApiOemVehicleDto
{
    [JsonPropertyName("manufacturerName")]
    public string? ManufacturerName { get; set; }

    [JsonPropertyName("modelName")]
    public string? ModelName { get; set; }

    [JsonPropertyName("typeEngineName")]
    public string? TypeEngineName { get; set; }

    [JsonPropertyName("bodyType")]
    public string? BodyType { get; set; }

    [JsonPropertyName("constructionIntervalStart")]
    public string? ConstructionIntervalStart { get; set; }

    [JsonPropertyName("constructionIntervalEnd")]
    public string? ConstructionIntervalEnd { get; set; }

    [JsonPropertyName("powerKw")]
    public string? PowerKw { get; set; }

    [JsonPropertyName("powerPs")]
    public string? PowerPs { get; set; }

    [JsonPropertyName("capacityTax")]
    public string? CapacityTax { get; set; }
}

public class RapidApiOemNoDto
{
    [JsonPropertyName("oemBrand")]
    public string? OemBrand { get; set; }

    [JsonPropertyName("oemDisplayNo")]
    public string? OemDisplayNo { get; set; }
}

public class RapidApiArticleDetailByNoArticleDto
{
    [JsonPropertyName("articleId")]
    public int ArticleId { get; set; }

    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("articleProductName")]
    public string? ArticleProductName { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("articleMediaType")]
    public string? ArticleMediaType { get; set; }

    [JsonPropertyName("articleMediaFileName")]
    public string? ArticleMediaFileName { get; set; }

    [JsonPropertyName("articleInfo")]
    public RapidApiArticleInfoDto? ArticleInfo { get; set; }

    [JsonPropertyName("allSpecifications")]
    public List<RapidApiArticleSpecificationDto>? AllSpecifications { get; set; }

    [JsonPropertyName("oemNo")]
    public List<RapidApiOemNoDto>? OemNo { get; set; }

    [JsonPropertyName("compatibleCars")]
    public List<RapidApiCompatibleCarDto>? CompatibleCars { get; set; }

    [JsonPropertyName("s3image")]
    public string? S3Image { get; set; }
}

public class RapidApiArticleDetailsByNoResponseDto
{
    [JsonPropertyName("articleNo")]
    public string? ArticleNo { get; set; }

    [JsonPropertyName("countArticles")]
    public int CountArticles { get; set; }

    [JsonPropertyName("articles")]
    public List<RapidApiArticleDetailByNoArticleDto> Articles { get; set; } = new();
}
