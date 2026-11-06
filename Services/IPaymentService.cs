using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using EMP.Models;

namespace EMP.Services;

public class PaymentResult
{
    public bool Success { get; set; }
    public bool RequiresRedirect { get; set; }
    public string? RedirectHtml { get; set; }
    public string Message { get; set; } = "";
    public string TransactionId { get; set; } = "";
    public string ErrorCode { get; set; } = "";
}

public interface IPaymentService
{
    Task<PaymentResult> ProcessPaymentAsync(decimal amount, string currency, CreditCardViewModel cardInfo);
}
