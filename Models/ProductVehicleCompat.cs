using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ProductVehicleCompat
{
    public int CompatId { get; set; }

    public string? ProductKey { get; set; }

    public int? ManufacturerId { get; set; }

    public int? ModelId { get; set; }

    public int? VehicleId { get; set; } // EngineId yerine VehicleId (K-Type)

    public string? Tecdoc { get; set; }

    public string? CompatibilityNotes { get; set; }

    /// <summary>
    /// Araca özel montaj/kullanım kısıtı (TecDoc LA_CRITERIA karşılığı — örn. "Ön aks; ABS'li; Şasi no ... sonrası")
    /// </summary>
    [System.ComponentModel.DataAnnotations.Schema.Column("usage_criteria")]
    public string? UsageCriteria { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? VehicleBrand { get; set; }

    public virtual Manufacturer? Manufacturer { get; set; }

    public virtual Vehicle? Vehicle { get; set; } // Engine yerine Vehicle

    public virtual VehicleModel? Model { get; set; }

    public virtual Product? Product { get; set; }
}
