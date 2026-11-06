using System;

namespace EMP.Models;

public partial class District
{
    public int DistrictId { get; set; }

    public int CityId { get; set; }

    public string DistrictName { get; set; } = null!;

    public virtual City? City { get; set; }
}
