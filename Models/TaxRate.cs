using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class TaxRate
{
    public int TaxRateId { get; set; }

    public string TaxName { get; set; } = null!;

    public decimal TaxRate1 { get; set; }

    public string? Description { get; set; }

    public bool? IsActive { get; set; }

    public virtual ICollection<Category> Categories { get; set; } = new List<Category>();

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
