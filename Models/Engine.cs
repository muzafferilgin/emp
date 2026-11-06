using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Engine
{
    public int EngineId { get; set; }

    public int? ManufacturerId { get; set; }
    public int? ManufacturerOldId { get; set; }

    public int? EngineOldId { get; set; } // TecDoc engId

    public string? EngineCode { get; set; }

    public string? EngPowerKwStart { get; set; }
    public string? EngPowerKwUpto { get; set; }
    public string? EngPowerPsStart { get; set; }
    public string? EngPowerPsUpto { get; set; }

    public string? EngCapacityCcmStart { get; set; }
    public string? EngCapacityCcmUpto { get; set; }
    public string? EngBore { get; set; }
    public string? EngStroke { get; set; }

    public int? EngNumberOfCylinders { get; set; }
    public int? EngNumberOfValves { get; set; }

    public string? EngineConstruction { get; set; }
    public string? FuelType { get; set; }
    public string? FuelMixture { get; set; }
    public string? ChargeType { get; set; }
    public string? EmissionNorm { get; set; }
    public string? CylinderConstruction { get; set; }
    public string? EngineManagement { get; set; }

    public string? ProductionPeriod { get; set; }

    public virtual Manufacturer? Manufacturer { get; set; }

    public virtual ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();
}
