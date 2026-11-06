using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Payment
{
    public int PaymentId { get; set; }

    public int OrderId { get; set; }

    public decimal? Amount { get; set; }

    public string? Currency { get; set; }

    public decimal? ExchangeRate { get; set; }

    public string PaymentMethod { get; set; } = null!;

    public DateTime? PaymentDate { get; set; }

    public string? Status { get; set; }

    public string? TransactionId { get; set; }

    public string? Notes { get; set; }

    public virtual ICollection<AccountTransaction> AccountTransactions { get; set; } = new List<AccountTransaction>();

    public virtual Order Order { get; set; } = null!;
}
