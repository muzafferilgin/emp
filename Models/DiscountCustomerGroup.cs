using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class DiscountCustomerGroup
{
    public int DiscountGroupId { get; set; }

    public int? DiscountId { get; set; }

    public int? GroupId { get; set; }

    public virtual Discount? Discount { get; set; }

    public virtual CustomerGroup? Group { get; set; }
}
