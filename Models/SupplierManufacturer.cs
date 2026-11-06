using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class SupplierManufacturer
{
    public int SupplierManufacturerId { get; set; }

    public int SupplierId { get; set; }

    public int ManufacturerId { get; set; }

    public bool? IsAuthorized { get; set; }

    public string? RelationshipType { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public string? Notes { get; set; }

    public virtual Manufacturer Manufacturer { get; set; } = null!;

    public virtual Supplier Supplier { get; set; } = null!;
}
