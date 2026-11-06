using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Vehicle
{
    public int VehicleId { get; set; }

    public int? ManufacturerId { get; set; }
    public int? ManufacturerOldId { get; set; }

    public int? ModelId { get; set; }

    public int? ModelOldId { get; set; }

    public int? VehicleOldId { get; set; } // TecDoc K-Type ID

    public int? EngineId { get; set; } // Gerçek motor referansı

    public string? EShortName { get; set; }

    public string? EngineType { get; set; }

    public string? FuelType { get; set; }

    public string? KWPower { get; set; }

    public string? Hpower { get; set; }

    public string? ProductionPeriod { get; set; }

    public string? GroupLabel { get; set; }

    // Hata veren ek alanlar
    public string? BodyType { get; set; }
    public string? BrakeSystem { get; set; }
    public string? CapacityTech { get; set; }
    public string? CapacityTax { get; set; }
    public string? PowerKw { get; set; }
    public string? PowerPs { get; set; }
    public string? ConstructionIntervalStart { get; set; }
    public string? ConstructionIntervalEnd { get; set; }
    public string? CatalysatorType { get; set; }
    public string? DriveType { get; set; }
    public string? EngineDesc { get; set; }
    public int? NumberOfCylinders { get; set; }
    public int? NumberOfValves { get; set; }
    public string? Vin { get; set; }

    public bool IsActive { get; set; } = true;

    public virtual Manufacturer? Manufacturer { get; set; }

    public virtual VehicleModel? Model { get; set; }

    public virtual Engine? Engine { get; set; }

    public virtual ICollection<ProductVehicleCompat> ProductVehicleCompats { get; set; } = new List<ProductVehicleCompat>();
}
