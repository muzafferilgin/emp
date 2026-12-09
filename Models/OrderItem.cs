using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class OrderItem
{
    public int OrderItemId { get; set; }

    public int? OrderId { get; set; }

    public string? ProductKey { get; set; }

    public int? Quantity { get; set; }

    public decimal? UnitPrice { get; set; }

    public decimal? TaxRate { get; set; }

    public decimal? TaxAmount { get; set; }

    public decimal? TotalPrice { get; set; }

    public decimal? DiscountAmount { get; set; }

    public string? AppliedDiscounts { get; set; }

    public string? Currency { get; set; }

    public decimal? ExchangeRate { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_line_no")]
    public int? ErpLineNo { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_item_code")]
    public string? ErpItemCode { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("backorder_quantity")]
    public int BackorderQuantity { get; set; } = 0;

    public virtual ICollection<DiscountApplication> DiscountApplications { get; set; } = new List<DiscountApplication>();

    public virtual Order? Order { get; set; }

    public virtual Product? Product { get; set; }
}
