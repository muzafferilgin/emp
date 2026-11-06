using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ProductCriteriaType
{
    public int CriteriaTypeId { get; set; }

    public string CriteriaName { get; set; } = null!;

    public virtual ICollection<ProductCriteriaValue> ProductCriteriaValues { get; set; } = new List<ProductCriteriaValue>();
}
