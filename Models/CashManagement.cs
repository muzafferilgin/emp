using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class CashDesk
{
    [Key]
    public int CashDeskId { get; set; }

    [Required]
    [Display(Name = "Kasa Adı")]
    public string CashDeskName { get; set; } = null!;

    [Display(Name = "Para Birimi")]
    public string Currency { get; set; } = "TRY";

    [Display(Name = "Açılış Bakiyesi")]
    public decimal OpeningBalance { get; set; } = 0;

    [Display(Name = "Güncel Bakiye")]
    public decimal CurrentBalance { get; set; } = 0;

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual ICollection<CashTransaction> CashTransactions { get; set; } = new List<CashTransaction>();
}

public class CashTransaction
{
    [Key]
    public int TransactionId { get; set; }

    public int CashDeskId { get; set; }

    [Display(Name = "İşlem Tarihi")]
    public DateTime TransactionDate { get; set; } = DateTime.Now;

    [Display(Name = "İşlem Tipi")]
    public string TransactionType { get; set; } = "In"; // In (Giriş) or Out (Çıkış)

    [Display(Name = "Tutar")]
    public decimal Amount { get; set; }

    [Display(Name = "Açıklama")]
    public string Description { get; set; } = null!;

    // Related IDs
    public int? PaymentId { get; set; } // If from customer payment
    public int? OrderId { get; set; }
    public int? StockMovementId { get; set; }

    public string? ReferenceType { get; set; }
 // CustomerPayment, Expense, Transfer, etc.

    public virtual CashDesk CashDesk { get; set; } = null!;
    public virtual Payment? Payment { get; set; }
}
