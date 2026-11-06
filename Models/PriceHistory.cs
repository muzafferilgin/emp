using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class PriceHistory
{
    public int PriceHistoryId { get; set; }

    public string? ProductKey { get; set; }

    public decimal? OldPrice { get; set; }

    public decimal? NewPrice { get; set; }

    public string? Currency { get; set; }

    public DateTime? ChangeDate { get; set; }

    public int? ChangedBy { get; set; }

    public string? Reason { get; set; }

    public virtual User? ChangedByNavigation { get; set; }

    public virtual Product? Product { get; set; }
}
