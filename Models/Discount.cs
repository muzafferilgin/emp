using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Discount
{
    public int DiscountId { get; set; }

    public string DiscountCode { get; set; } = null!;

    public string? CampaignName { get; set; }

    public string? Description { get; set; }

    public string DiscountType { get; set; } = null!;

    public decimal DiscountValue { get; set; }

    public decimal? SecondaryDiscountValue { get; set; }

    public string? DiscountScope { get; set; }

    public int? DiscountPriority { get; set; }

    public decimal? MinOrderAmount { get; set; }

    public decimal? MaxDiscountAmount { get; set; }

    public int? MinQuantity { get; set; }

    public int? BuyQuantity { get; set; }

    public int? PayQuantity { get; set; }

    public int? MaxUsagePerCustomer { get; set; }

    public DateTime? ValidFrom { get; set; }

    public DateTime? ValidTo { get; set; }

    public int? UsageLimit { get; set; }

    public int? UsedCount { get; set; }

    public bool? IsActive { get; set; }

    public bool? IsAutoApply { get; set; }

    public bool? CanCombine { get; set; }

    public string? ApplicableCategories { get; set; }

    public string? ApplicableProducts { get; set; }

    public string? ApplicableProductGroups { get; set; }

    public string? ApplicableBrands { get; set; }

    public string? CustomerTypeRestriction { get; set; }

    public string? BadgeText { get; set; }

    public string? BadgeColor { get; set; }

    public string? BannerImageUrl { get; set; }

    public bool? ShowOnBanner { get; set; }

    public string? BannerTargetUrl { get; set; }

    public string? ProductQuotasJson { get; set; }

    public bool? AutoEndOnStockOut { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<DiscountApplication> DiscountApplications { get; set; } = new List<DiscountApplication>();

    public virtual ICollection<DiscountBrand> DiscountBrands { get; set; } = new List<DiscountBrand>();

    public virtual ICollection<DiscountCategory> DiscountCategories { get; set; } = new List<DiscountCategory>();

    public virtual ICollection<DiscountCustomerGroup> DiscountCustomerGroups { get; set; } = new List<DiscountCustomerGroup>();
}
