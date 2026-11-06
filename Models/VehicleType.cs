using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class VehicleType
{
    public int Id { get; set; }

    public string VehicleType1 { get; set; } = null!;

    public string VehicleTypeEng { get; set; } = null!;

    public string VehicleTypeTr { get; set; } = null!;

    public string? Desc { get; set; }

    public DateTime? CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public bool? IsActive { get; set; }
}
