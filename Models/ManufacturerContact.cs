using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ManufacturerContact
{
    public int ContactId { get; set; }

    public int? ManufacturerId { get; set; }

    public string FullName { get; set; } = null!;

    public string? Position { get; set; }

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? Mobile { get; set; }

    public bool? IsPrimary { get; set; }

    public string? Notes { get; set; }

    public virtual Manufacturer? Manufacturer { get; set; }
}
