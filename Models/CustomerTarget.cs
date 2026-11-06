using System;

namespace EMP.Models;

public partial class CustomerTarget
{
    public int TargetId { get; set; }

    public int CustomerId { get; set; }

    public int Year { get; set; }

    public string TargetType { get; set; } = null!;

    public decimal Month1 { get; set; }

    public decimal Month2 { get; set; }

    public decimal Month3 { get; set; }

    public decimal Month4 { get; set; }

    public decimal Month5 { get; set; }

    public decimal Month6 { get; set; }

    public decimal Month7 { get; set; }

    public decimal Month8 { get; set; }

    public decimal Month9 { get; set; }

    public decimal Month10 { get; set; }

    public decimal Month11 { get; set; }

    public decimal Month12 { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual Customer? Customer { get; set; }
}
