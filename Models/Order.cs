using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Order
{
    public int OrderId { get; set; }

    public int? UserId { get; set; }

    public DateTime? OrderDate { get; set; }

    public decimal SubtotalAmount { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public decimal? TotalDiscount { get; set; }

    public decimal? PaidAmount { get; set; }

    public string? Currency { get; set; }

    public decimal? ExchangeRate { get; set; }

    public string? Status { get; set; }

    public string? SalesChannel { get; set; } // "Web", "Tezgah"

    public bool IsDeleted { get; set; } = false;

    public int? InvoiceId { get; set; }

    public int? BillingAddressId { get; set; }

    public int? ShippingAddressId { get; set; }

    public string? Notes { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_order_no")]
    public string? ErpOrderNo { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_ref_id")]
    public string? ErpRefId { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_sync_status")]
    public string? ErpSyncStatus { get; set; } = "Pending";

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_last_synced_at")]
    public DateTime? ErpLastSyncedAt { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_error_message")]
    public string? ErpErrorMessage { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("idempotency_key")]
    public string? IdempotencyKey { get; set; }

    public virtual Address? BillingAddress { get; set; }

    public virtual ICollection<DiscountApplication> DiscountApplications { get; set; } = new List<DiscountApplication>();

    public virtual ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();

    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public virtual ICollection<ProductReview> ProductReviews { get; set; } = new List<ProductReview>();

    public virtual ICollection<Shipment> Shipments { get; set; } = new List<Shipment>();

    public virtual Address? ShippingAddress { get; set; }

    public virtual ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    public virtual User? User { get; set; }
}
