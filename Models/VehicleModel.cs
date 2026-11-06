using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class VehicleModel
{
    public int ModelId { get; set; }

    public int? ModelOldId { get; set; }

    public int? ManufacturerId { get; set; }
    public int? ManufacturerOldId { get; set; }

    public int? ModelIndex { get; set; }

    public string? ModelName { get; set; }

    public string? GroupLabel { get; set; }

    public string? Vin { get; set; }

    public string? EngineType { get; set; }

    public string? FuelType { get; set; }

    public string? ProductionYears { get; set; }

    public DateTime? ModelYearFrom { get; set; }

    public DateTime? ModelYearTo { get; set; }

    public int? VehicleTypeId { get; set; }

    public bool IsActive { get; set; } = true;

    public bool? EnginesSynced { get; set; }

    public virtual Manufacturer? Manufacturer { get; set; }

    public virtual VehicleType? VehicleType { get; set; }

    public virtual ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();


    public virtual ICollection<ProductVehicleCompat> ProductVehicleCompats { get; set; } = new List<ProductVehicleCompat>();
}
