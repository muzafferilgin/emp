using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace EMP.Models;

public class AdvancedProductViewModel
{
    // --- Ana Ürün Bilgileri (Product) ---
    public string? ProductKey { get; set; }

    [Required(ErrorMessage = "Ürün adı zorunludur.")]
    public string ProductName { get; set; } = null!;

    [Required(ErrorMessage = "Parça numarası zorunludur.")]
    public string ProductNumber { get; set; } = null!; // ArticleNumber ile senkronize olacak

    public string? BrandName { get; set; } // Parça markası (Bosch, LUK vb.)
    public decimal? BasePrice { get; set; }
    public string? BaseCurrency { get; set; } = "TRY";
    public int? TaxRateId { get; set; }
    public int? CategoryId { get; set; }
    public int? ManufacturerId { get; set; }
    public int? AllSupplierId { get; set; }
    public int? QuantityInStock { get; set; }
    public int ReorderLevel { get; set; } = 5;
    public string? ImageUrl { get; set; }
    public List<string> Images { get; set; } = new();
    public IFormFile? UploadedImage { get; set; }

    // --- Klonlama Bilgileri (Cloning Info) ---
    public bool IsInTdc { get; set; } = false;
    public string? CloneProductKey { get; set; }

    // --- TecDoc Article Bilgileri ---
    public int ArticleId { get; set; }
    
    public int? GenericArticleId { get; set; } // Örn: 101 (Fren Diski), 82 (Yağ Filtresi)
    
    public string? ProductTitle { get; set; } // TecDoc Parça Başlığı
    public string? ProductSubTitle { get; set; }

    // --- OE Numaraları (Oemnumber) ---
    public List<OEReferenceItem> OEReferences { get; set; } = new();

    // --- Teknik Kriterler (ProductCriteria) ---
    public List<ProductCriteriaItem> Criteria { get; set; } = new();

    // --- Stok Konumları (Inventory) ---
    public List<ProductInventoryLocationItem> StockLocations { get; set; } = new();

    // --- Stok Giriş Bilgileri (Stock Entry / Financial Info) ---
    public string StockEntryType { get; set; } = "Devir"; // "Devir" or "SatınAlma"
    public int? SelectedVendorId { get; set; }
    public decimal? PurchaseUnitCost { get; set; }
    public string PurchaseCurrency { get; set; } = "TRY";
    public string PaymentMethod { get; set; } = "Cari"; // "Cari", "Nakit", "KrediKartı"
    public int? CashDeskId { get; set; }

    // --- Lookup Listeleri ---
    public List<Manufacturer>? Manufacturers { get; set; }
    public List<Category>? Categories { get; set; }
    public List<TaxRate>? TaxRates { get; set; }
    public List<GenericArticleLookup>? GenericArticles { get; set; }
    public List<ProductCriteriaType>? AvailableCriteriaTypes { get; set; }
    public List<AllSupplier>? AllSuppliers { get; set; }
    public List<SupplierWarehouse>? AvailableWarehouses { get; set; }
    public List<SupplierWarehouseShelf>? AvailableShelves { get; set; }
    public ProductCostAnalysis CostAnalysis { get; set; } = new();
}

public class ProductCostAnalysis
{
    public decimal AverageCostTRY { get; set; }
    public decimal AverageCostCurrency { get; set; }
    public string BaseCurrency { get; set; } = "TRY";
    
    public decimal? LastPurchaseCost { get; set; }
    public string? LastPurchaseCurrency { get; set; }
    public decimal LastPurchaseCostTRY { get; set; }
    public DateTime? LastPurchaseDate { get; set; }
    public string? LastSupplierName { get; set; }
    
    public decimal? MinCostTRY { get; set; }
    public decimal? MaxCostTRY { get; set; }
    
    public decimal BasePriceTRY { get; set; }
    public decimal? ProfitMarginPercent { get; set; }
    public decimal? ProfitAmountTRY { get; set; }
    
    public int TotalStockQuantity { get; set; }
    public decimal TotalInventoryValueTRY { get; set; }
    public int TotalPurchasedQuantity { get; set; }
    public int TotalPurchaseCount { get; set; }
    
    public bool HasCostData => TotalPurchasedQuantity > 0 && AverageCostTRY > 0;
}

public class ProductInventoryLocationItem
{
    public int InventoryId { get; set; }
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public int ShelfId { get; set; }
    public string? ShelfName { get; set; }
    public int StockQuantity { get; set; }
    public int ReorderLevel { get; set; }
    public bool IsDeleted { get; set; }
}

public class ProductCriteriaItem
{
    public int CriteriaTypeId { get; set; }
    public string? CriteriaName { get; set; } // Bilgi amaçlı
    public string Value { get; set; } = "";
    public bool IsDeleted { get; set; }
}

public class OEReferenceItem
{
    public string ManufacturerName { get; set; } = ""; // Örn: BMW, Mercedes
    public string OENumber { get; set; } = "";
    public bool IsDeleted { get; set; }
}

public class GenericArticleLookup
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int GenericArticleId { get => Id; set => Id = value; }
    public string GenericArticleDescription { get => Name; set => Name = value; }
}

public class CategorySelectDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

