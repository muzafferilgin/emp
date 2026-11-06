using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class PurchaseOrderItem
{
    public int ItemId { get; set; }

    public int? PurchaseOrderId { get; set; }

    public string? ProductKey { get; set; }

    public int? Quantity { get; set; }

    public decimal? UnitCost { get; set; }

    public virtual Product? Product { get; set; }

    public virtual PurchaseOrder? PurchaseOrder { get; set; }
}
