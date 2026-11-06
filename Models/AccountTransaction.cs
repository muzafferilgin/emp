using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class AccountTransaction
{
    public int TransactionId { get; set; }

    public int? AccountId { get; set; }

    public int? InvoiceId { get; set; }

    public int? PaymentId { get; set; }

    public int? StockMovementId { get; set; }

    public string TransactionType { get; set; } = null!;

    public decimal Amount { get; set; }

    public string? Currency { get; set; }

    public string? Description { get; set; }

    public DateTime? TransactionDate { get; set; }

    public virtual CustomerAccount? Account { get; set; }

    public virtual Invoice? Invoice { get; set; }

    public virtual Payment? Payment { get; set; }
}
