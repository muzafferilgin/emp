using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ManufacturerRating
{
    public int RatingId { get; set; }

    public int ManufacturerId { get; set; }

    public int UserId { get; set; }

    public byte Rating { get; set; }

    public string? RatingType { get; set; }

    public string? Comments { get; set; }

    public DateTime? RatingDate { get; set; }

    public bool? IsApproved { get; set; }

    public virtual Manufacturer Manufacturer { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}
