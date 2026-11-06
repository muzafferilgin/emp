using EMP.Services;

namespace EMP.Models;

public class ProductDetailViewModel
{
    public Product Product { get; set; } = null!;
    public PriceResult Price { get; set; } = null!;
    public bool IsLoggedIn { get; set; }
}

public class ProductListViewModel
{
    public List<ProductItemViewModel> Products { get; set; } = new();
    public string? Query { get; set; }
    
    // Pagination and Filter State
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalItems { get; set; }
    public int FilteredItems { get; set; }
    public List<string> SelectedBrands { get; set; } = new();
    public List<string> SelectedCategories { get; set; } = new();
    public int ActualTotalCount { get; set; }
    public bool IsCapped { get; set; }
    public List<SupplierWarehouse> Warehouses { get; set; } = new();

    public int TotalPages => FilteredItems == 0 ? 0 : (int)Math.Ceiling((double)FilteredItems / PageSize);
    public int StartItemIndex => FilteredItems == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int EndItemIndex => Math.Min(Page * PageSize, FilteredItems);
}

public class ProductItemViewModel
{
    public string? ProductKey { get; set; }
    public string ProductNumber { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string BrandName { get; set; } = "";
    public PriceResult Price { get; set; } = null!;
    public string? ImageUrl { get; set; }
    public string? FoundVia { get; set; }
    public List<string> Criteria { get; set; } = new();
    public string? PackagingUnitText { get; set; }
    public string? QuantityPerPackagingUnitText { get; set; }
    public int? QuantityInStock { get; set; }
    public Dictionary<int, int> WarehouseStocks { get; set; } = new();
}

public class AdminProductSearchViewModel
{
    public string? SearchTerm { get; set; }
    public string? Source { get; set; } // "all", "tecdoc", "local"
    public string? StatusFilter { get; set; } // "", "active", "passive"
    public int? ManufacturerId { get; set; }
    public int? CategoryId { get; set; }
    public int? EngineId { get; set; }
    public string? Vin { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public int TotalItems { get; set; }
    
    public int TotalCount { get; set; }
    public int TecDocCount { get; set; }
    public int GlobalCount { get => TecDocCount; set => TecDocCount = value; }
    public int LocalCount { get; set; }

    public List<Product> Results { get; set; } = new();
    
    // Select lists
    public List<Manufacturer>? Manufacturers { get; set; }
    public List<Category>? Categories { get; set; }

    public int TotalPages => (int)Math.Ceiling((double)TotalItems / PageSize);
}

public class CategoryArticlesViewModel
{
    public string CategoryName { get; set; } = "";
    public int VehicleId { get; set; }
    public int CategoryId { get; set; }
    public Vehicle? SelectedVehicle { get; set; }
    public List<Services.External.RapidApiArticleDto> Articles { get; set; } = new();
    public List<ProductItemViewModel> LocalProducts { get; set; } = new();
}

