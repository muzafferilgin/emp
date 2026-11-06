using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class CustomerGroupPricingViewModel
{
    public int GroupPricingId { get; set; }

    [Required(ErrorMessage = "Ürün seçimi zorunludur.")]
    [Display(Name = "Ürün")]
    public string? ProductKey { get; set; }

    [Required(ErrorMessage = "Müşteri grubu seçimi zorunludur.")]
    [Display(Name = "Müşteri Grubu")]
    public int GroupId { get; set; }

    [Required(ErrorMessage = "Fiyat zorunludur.")]
    [Display(Name = "Özel Fiyat")]
    [DataType(DataType.Currency)]
    public decimal Price { get; set; }

    [Display(Name = "Para Birimi")]
    public string? Currency { get; set; } = "TL";

    [Display(Name = "Min. Miktar")]
    public int? MinQuantity { get; set; } = 1;

    [Required(ErrorMessage = "Başlangıç tarihi zorunludur.")]
    [Display(Name = "Başlangıç Tarihi")]
    [DataType(DataType.Date)]
    public DateTime ValidFrom { get; set; } = DateTime.Now;

    [Display(Name = "Bitiş Tarihi")]
    [DataType(DataType.Date)]
    public DateTime? ValidTo { get; set; }

    [Display(Name = "Aktif mi?")]
    public bool IsActive { get; set; } = true;

    // Dropdown verileri
    public List<Product>? Products { get; set; }
    public List<CustomerGroup>? Groups { get; set; }
}
