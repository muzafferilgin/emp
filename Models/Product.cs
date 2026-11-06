using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

public partial class Product
{
    public long ProductId { get; set; }

    public int? ProTypeId { get; set; }

    public string ProductName { get; set; } = null!;

    public string? ProDescription { get; set; }

    public int? QuantityInStock { get; set; }

    public decimal? BasePrice { get; set; }

    public string? BaseCurrency { get; set; }

    public int? TaxRateId { get; set; }

    public string? CategoryIds { get; set; }

    public int? GroupId { get; set; }

    public int? ManufacturerId { get; set; }

    public int? AllSupplierId { get; set; }

    public string? BrandName { get; set; }

    public string? ProductNumber { get; set; }
    
    public string? CleanedProductNumber { get; set; }
    
    [Column("product_key")]
    public string? ProductKey { get; set; }

    public string? ProductGroup { get; set; }

    public string? ProductGroupDescription { get; set; }

    public int? PackagingUnit { get; set; }

    public int? QuantityPerPackagingUnit { get; set; }

    public string? Status { get; set; }

    [Column("is_active")]
    public bool? IsActive { get; set; }

    public bool IsDeleted { get; set; } = false;
    
    public string? EanNumber { get; set; }
    
    public bool? IsAccessory { get; set; }

    [Column("IsInTdc")]
    public bool IsInTdc { get; set; } = true;

    [Column("CloneProductKey")]
    public string? CloneProductKey { get; set; }

    public int? RatingStars { get; set; }

    public int? RatingCounts { get; set; }

    public decimal? AvgRating { get; set; }

    public int? TotalRatings { get; set; }

    public string? QuantityUnit { get; set; }

    [Column("created_at")]
    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<AllImage> AllImages { get; set; } = new List<AllImage>();

    public virtual ICollection<Article> Articles { get; set; } = new List<Article>();

    public virtual ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();

    public virtual ICollection<CustomerGroupPricing> CustomerGroupPricings { get; set; } = new List<CustomerGroupPricing>();

    public virtual CustomerGroupPricing? CustomerGroupPricing { get; set; }

    public virtual ProductGroup? Group { get; set; }

    public virtual ProductType? ProductType { get; set; }

    public virtual ICollection<Inventory> Inventories { get; set; } = new List<Inventory>();

    public virtual Manufacturer? Manufacturer { get; set; }

    public virtual AllSupplier? AllSupplier { get; set; }

    public virtual ICollection<Oemnumber> Oemnumbers { get; set; } = new List<Oemnumber>();

    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    public virtual ICollection<PriceHistory> PriceHistories { get; set; } = new List<PriceHistory>();

    public virtual ICollection<ProductCriteriaValue> ProductCriteriaValues { get; set; } = new List<ProductCriteriaValue>();

    public virtual ICollection<ProductReview> ProductReviews { get; set; } = new List<ProductReview>();

    public virtual ICollection<ProductVehicleCompat> ProductVehicleCompats { get; set; } = new List<ProductVehicleCompat>();

    public virtual ICollection<PurchaseOrderItem> PurchaseOrderItems { get; set; } = new List<PurchaseOrderItem>();

    public virtual ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    public virtual TaxRate? TaxRate { get; set; }
}
