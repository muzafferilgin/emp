using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ManufacturerCategory
{
    public int ManufacturerCategoryId { get; set; }

    public int ManufacturerId { get; set; }

    public string? Tecdoc { get; set; }

    public int CategoryId { get; set; }

    public bool? IsSpecialized { get; set; }

    public string? Notes { get; set; }

    public virtual Category Category { get; set; } = null!;

    public virtual Manufacturer Manufacturer { get; set; } = null!;
}
