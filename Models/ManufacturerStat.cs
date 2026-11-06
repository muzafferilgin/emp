using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ManufacturerStat
{
    public int StatId { get; set; }

    public int ManufacturerId { get; set; }

    public int? TotalProducts { get; set; }

    public int? ActiveProducts { get; set; }

    public decimal? AvgRating { get; set; }

    public int? TotalRatings { get; set; }

    public DateTime? LastUpdated { get; set; }

    public virtual Manufacturer Manufacturer { get; set; } = null!;
}
