using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ManufacturerDocument
{
    public int DocumentId { get; set; }

    public int? ManufacturerId { get; set; }

    public string? Tecdoc { get; set; }

    public string DocumentType { get; set; } = null!;

    public string DocumentName { get; set; } = null!;

    public string DocumentPath { get; set; } = null!;

    public DateTime? UploadDate { get; set; }

    public DateOnly? ValidUntil { get; set; }

    public bool? IsApproved { get; set; }

    public string? Notes { get; set; }

    public virtual Manufacturer? Manufacturer { get; set; }
}
