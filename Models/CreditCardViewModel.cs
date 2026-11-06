using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class CreditCardViewModel
{
    [Required(ErrorMessage = "Kart üzerindeki isim zorunludur.")]
    public string HolderName { get; set; } = "";

    [Required(ErrorMessage = "Kart numarası zorunludur.")]
    [CreditCard(ErrorMessage = "Geçerli bir kart numarası giriniz.")]
    public string CardNumber { get; set; } = "";

    [Required(ErrorMessage = "AA/YY zorunludur.")]
    [RegularExpression(@"^(0[1-9]|1[0-2])\/?([0-9]{2})$", ErrorMessage = "Geçersiz format (AA/YY)")]
    public string ExpirationDate { get; set; } = "";

    [Required(ErrorMessage = "CVV zorunludur.")]
    [StringLength(3, MinimumLength = 3, ErrorMessage = "CVV 3 haneli olmalıdır.")]
    public string CVV { get; set; } = "";
}
