using EMP.Models;

namespace EMP.Services;

public class PriceResult
{
    public decimal BasePrice { get; set; }
    public decimal DiscountedPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public string DiscountSource { get; set; } = "None";
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal FinalTotalPrice { get; set; }
    public string Currency { get; set; } = "TRY";
}

public interface IPriceCalculationService
{
    Task<PriceResult> CalculatePriceAsync(string productKey, int userId);
    Task<PriceResult> CalculatePriceForGroupAsync(string productKey, int groupId);
}
