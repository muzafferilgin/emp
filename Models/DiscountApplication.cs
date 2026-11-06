using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class DiscountApplication
{
    public int ApplicationId { get; set; }

    public int? DiscountId { get; set; }

    public int? OrderId { get; set; }

    public int? OrderItemId { get; set; }

    public decimal? AppliedValue { get; set; }

    public DateTime? ApplicationDate { get; set; }

    public virtual Discount? Discount { get; set; }

    public virtual Order? Order { get; set; }

    public virtual OrderItem? OrderItem { get; set; }
}
