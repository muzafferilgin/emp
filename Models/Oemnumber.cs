using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Oemnumber
{
    public int OemId { get; set; }

    public string? OemNumber { get; set; }

    public string? ProductKey { get; set; }

    public string? Tecdoc { get; set; }

    public string? Ecenorm { get; set; }

    public string? Vinto { get; set; }

    public int? Wvanumber { get; set; }

    public string? Barkod { get; set; }

    public string? Manufacturer { get; set; }

    public string? ReferenceInfo { get; set; }
    
    public string? SearchLevel { get; set; } // Örn: IAM->OEM
    
    public string? ReferenceType { get; set; } // OEM, IAM, Analog

    public int? ManufacturerId { get; set; }

    public string? CleanedOemNumber { get; set; }

    public virtual Manufacturer? ManufacturerNavigation { get; set; }

    public virtual Product? Product { get; set; }
}
