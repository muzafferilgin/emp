using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class CustomerAccount
{
    public int AccountId { get; set; }

    public int? CustomerId { get; set; }

    public decimal? CurrentBalance { get; set; }

    public decimal? CreditLimit { get; set; }

    public string? Currency { get; set; }

    public DateTime? LastUpdated { get; set; }

    public virtual ICollection<AccountTransaction> AccountTransactions { get; set; } = new List<AccountTransaction>();

    public virtual Customer? Customer { get; set; }
}
