using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class DiscountCombinationRule
{
    public int RuleId { get; set; }

    public string RuleName { get; set; } = null!;

    public string? Description { get; set; }

    public bool? IsActive { get; set; }
}
