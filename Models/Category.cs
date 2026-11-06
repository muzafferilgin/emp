using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Category
{
    public int CategoryId { get; set; }

    public string CategoryNameEng { get; set; } = null!;

    public string CategoryNameTr { get; set; } = null!;

    public string? CategoryImageUrl { get; set; }

    public int? ParentCategoryId { get; set; }
    
    public int Level { get; set; } = 1;
    
    public bool IsActive { get; set; } = true;

    public string? Slug { get; set; }

    public string? Description { get; set; }

    public int? DefaultTaxRateId { get; set; }

    public virtual TaxRate? DefaultTaxRate { get; set; }

    public virtual ICollection<DiscountCategory> DiscountCategories { get; set; } = new List<DiscountCategory>();

    public virtual ICollection<ManufacturerCategory> ManufacturerCategories { get; set; } = new List<ManufacturerCategory>();
}
