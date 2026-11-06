using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Şirket adı zorunludur.")]
    [Display(Name = "Şirket Adı / Ünvan")]
    public string CompanyName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ad zorunludur.")]
    [Display(Name = "Ad")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [Display(Name = "Soyad")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçersiz e-posta adresi.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(100, ErrorMessage = "{0} en az {2} karakter uzunluğunda olmalıdır.", MinimumLength = 6)]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Password { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Display(Name = "Şifre Onay")]
    [Compare("Password", ErrorMessage = "Şifreler uyuşmuyor.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Müşteri tipi seçimi zorunludur.")]
    [Display(Name = "Müşteri Tipi")]
    public int? GroupId { get; set; }

    // Optional Initial Address
    [Display(Name = "Adres Başlığı")]
    public string? AddressName { get; set; } = "Merkez Adres";

    [Display(Name = "Adres")]
    public string? AddressLine1 { get; set; }

    [Display(Name = "Şehir")]
    public string? City { get; set; }

    [Display(Name = "İlçe")]
    public string? District { get; set; }

    [Display(Name = "Ülke")]
    public int? CountryId { get; set; }

    [Display(Name = "İl")]
    public int? CityId { get; set; }

    [Display(Name = "İlçe (ID)")]
    public int? DistrictId { get; set; }

    [Display(Name = "Posta Kodu")]
    public string? PostalCode { get; set; }

    [Display(Name = "Telefon")]
    public string? CellPhone { get; set; }

    [Display(Name = "Müşteri Numarası")]
    public string? CustomerNo { get; set; }

    [Display(Name = "Muhasebe Numarası")]
    public string? AccountingNo { get; set; }

    [Display(Name = "Danışman")]
    public string? AdvisorName { get; set; }

    [Display(Name = "Danışman (ID)")]
    public int? DanismanId { get; set; }

    [Display(Name = "Vergi No")]
    public string? TaxNumber { get; set; }

    [Display(Name = "Vergi Dairesi")]
    public string? TaxOffice { get; set; }

    [Display(Name = "Telefon")]
    public string? Phone { get; set; }

    [Display(Name = "Fax")]
    public string? Fax { get; set; }

    [Display(Name = "Adres")]
    public string? Address { get; set; }

    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Display(Name = "Açık Hesap Limiti")]
    public decimal? CreditLimit { get; set; }

    [Display(Name = "Stok Görme Yetkisi")]
    public int? StockGormeYetkisi { get; set; }

    [Display(Name = "İhracat Çalışma Şartları")]
    public string? IhracatCalismaSartlari { get; set; }

    [Display(Name = "Para Birimi")]
    public string? PreferredCurrency { get; set; }

    [Display(Name = "Geriye Dönük Cari Borç Kontrolü Yapılsın Mı?")]
    public bool? GeriyeDonukBorcKontrol { get; set; }

    [Display(Name = "Müşteri Kartında Sevk İrsaliyesi Gönderilsin Mi?")]
    public bool? SevkIrsaliyesiGonderilsinMi { get; set; }

    [Display(Name = "Ödeme Türü")]
    public int? OdemeTuruId { get; set; }

    [Display(Name = "Cari Tipi")]
    public string? CariType { get; set; } = "Customer";

    // Honeypot field for anti-bot trap (hidden from users, bots will fill it)
    public string? WebsiteUrl { get; set; }
}




