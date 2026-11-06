using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

public partial class ProductAnalogue
{
    public int Id { get; set; }

    public string SourceProductKey { get; set; } = null!;

    public string TargetProductKey { get; set; } = null!;

    public decimal? MatchConfidence { get; set; }

    [Column("created_at")]
    public DateTime? CreatedAt { get; set; } = DateTime.Now;

    public virtual Product SourceProduct { get; set; } = null!;
    public virtual Product TargetProduct { get; set; } = null!;
}
