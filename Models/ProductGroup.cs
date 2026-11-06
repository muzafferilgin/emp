using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ProductGroup
{
    public int GroupId { get; set; }

    public int? ParentGroupId { get; set; }

    public string GroupName { get; set; } = null!;

    public string? GroupCode { get; set; }

    public string? Description { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<ProductGroup> InverseParentGroup { get; set; } = new List<ProductGroup>();

    public virtual ProductGroup? ParentGroup { get; set; }

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
