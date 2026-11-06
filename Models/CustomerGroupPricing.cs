using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class CustomerGroupPricing
{
    public int GroupPricingId { get; set; }

    public string? ProductKey { get; set; }

    public int? GroupId { get; set; }

    public decimal? Price { get; set; }

    public string? Currency { get; set; }

    public int? MinQuantity { get; set; }

    public DateTime ValidFrom { get; set; }

    public DateTime? ValidTo { get; set; }

    public bool? IsActive { get; set; }

    public virtual CustomerGroup? Group { get; set; }

    public virtual Product? Product { get; set; }
}
