using EMP.Models;

namespace EMP.Services;

public class MockPaymentService : IPaymentService
{
    public async Task<PaymentResult> ProcessPaymentAsync(decimal amount, string currency, CreditCardViewModel cardInfo)
    {
        // Gerçek dünya simülasyonu: 1 saniye beklet (API gecikmesi)
        await Task.Delay(1000);

        // Basit simülasyon kuralları:
        // Kart numarası '4444' ile başlıyorsa BAŞARILI
        // Kart numarası '5555' ile başlıyorsa RED
        
        if (cardInfo.CardNumber.Replace(" ", "").StartsWith("4444"))
        {
            return new PaymentResult
            {
                Success = true,
                Message = "Ödeme başarıyla tahsil edildi.",
                TransactionId = "TXN-" + Guid.NewGuid().ToString().Substring(0, 8).ToUpper()
            };
        }

        return new PaymentResult
        {
            Success = false,
            Message = "Banka tarafından reddedildi: Yetersiz Bakiye veya Geçersiz Kart.",
            ErrorCode = "1005"
        };
    }
}
