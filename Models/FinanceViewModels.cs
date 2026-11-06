using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class ManualTransactionViewModel
{
    [Required(ErrorMessage = "Müşteri hesabı seçilmelidir.")]
    public int AccountId { get; set; }

    [Required(ErrorMessage = "İşlem tipi seçilmelidir.")]
    public string TransactionType { get; set; } = "Debit"; // Debit (Borç) veya Credit (Alacak)

    [Required(ErrorMessage = "Tutar zorunludur.")]
    [Range(0.01, double.MaxValue, ErrorMessage = "Tutar 0'dan büyük olmalıdır.")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Para birimi seçilmelidir.")]
    public string Currency { get; set; } = "TRY";

    [Required(ErrorMessage = "Açıklama zorunludur.")]
    [StringLength(255)]
    public string Description { get; set; } = string.Empty;

    public int? InvoiceId { get; set; }
    public int? PaymentId { get; set; }

    public List<CustomerAccount>? AvailableAccounts { get; set; }
}
