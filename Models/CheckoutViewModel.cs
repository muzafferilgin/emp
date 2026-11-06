using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class CheckoutViewModel
{
    public List<Address>? Addresses { get; set; }

    [Required(ErrorMessage = "Lütfen bir fatura adresi seçiniz.")]
    public int SelectedBillingAddressId { get; set; }

    [Required(ErrorMessage = "Lütfen bir teslimat adresi seçiniz.")]
    public int SelectedShippingAddressId { get; set; }

    [Required(ErrorMessage = "Lütfen bir ödeme yöntemi seçiniz.")]
    public string SelectedPaymentMethod { get; set; } = "havale"; // havale, kredi_karti, cari

    public string? OrderNotes { get; set; }

    // Summary Info
    public decimal Subtotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public List<CartItem>? CartItems { get; set; }

    public CreditCardViewModel? CreditCard { get; set; }
}
