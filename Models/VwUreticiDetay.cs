using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class VwUreticiDetay
{
    public int ManufacturerId { get; set; }

    public string CompanyName { get; set; } = null!;

    public string? ShortName { get; set; }

    public string? TaxNumber { get; set; }

    public string? Country { get; set; }

    public int? TotalProducts { get; set; }

    public int? ActiveProducts { get; set; }

    public decimal? AvgRating { get; set; }
}
