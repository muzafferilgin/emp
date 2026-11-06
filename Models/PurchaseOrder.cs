using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class PurchaseOrder
{
    public int PurchaseOrderId { get; set; }

    public int? SupplierId { get; set; }

    public DateOnly? OrderDate { get; set; }

    public DateOnly? ExpectedDeliveryDate { get; set; }

    public decimal? TotalAmount { get; set; }

    public string? CurrencyCode { get; set; }

    public decimal? ExchangeRateToTry { get; set; }

    public string? Status { get; set; }

    public string? Notes { get; set; }

    public virtual ICollection<PurchaseOrderItem> PurchaseOrderItems { get; set; } = new List<PurchaseOrderItem>();

    public virtual Supplier? Supplier { get; set; }
}
