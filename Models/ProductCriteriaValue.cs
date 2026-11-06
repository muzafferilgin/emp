using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ProductCriteriaValue
{
    public string ProductKey { get; set; } = null!;

    public int CriteriaTypeId { get; set; }

    public string CriteriaValue { get; set; } = null!;

    public virtual ProductCriteriaType CriteriaType { get; set; } = null!;

    public virtual Product Product { get; set; } = null!;
}
