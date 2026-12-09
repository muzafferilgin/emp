using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Invoice
{
    public int InvoiceId { get; set; }

    public string InvoiceNumber { get; set; } = null!;

    public int? OrderId { get; set; }

    public int? UserId { get; set; }

    public DateOnly? IssueDate { get; set; }

    public DateOnly? DueDate { get; set; }

    public decimal? SubtotalAmount { get; set; }

    public decimal? TaxAmount { get; set; }

    public decimal? TotalAmount { get; set; }

    public string? Currency { get; set; }

    public decimal? ExchangeRate { get; set; }

    public string? Status { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_invoice_no")]
    public string? ErpInvoiceNo { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_ref_id")]
    public string? ErpRefId { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("ettn_uuid")]
    public string? EttnUuid { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_last_synced_at")]
    public DateTime? ErpLastSyncedAt { get; set; }

    public virtual ICollection<AccountTransaction> AccountTransactions { get; set; } = new List<AccountTransaction>();

    public virtual Order? Order { get; set; }

    public virtual User? User { get; set; }
}
