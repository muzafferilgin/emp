using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class ManufacturerViewModel
{
    public int ManufacturerId { get; set; }

    [Required(ErrorMessage = "Şirket adı zorunludur.")]
    [Display(Name = "Şirket Adı")]
    public string CompanyName { get; set; } = null!;

    [Display(Name = "Kısa Ad")]
    public string? ShortName { get; set; }

    [Display(Name = "Vergi Numarası")]
    public string? TaxNumber { get; set; }

    [Display(Name = "Vergi Dairesi")]
    public string? TaxOffice { get; set; }

    [Display(Name = "Web Sitesi")]
    public string? Website { get; set; }

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "E-posta")]
    public string? Email { get; set; }

    [Display(Name = "Telefon")]
    public string? Telephone { get; set; }

    [Display(Name = "Faks")]
    public string? Fax { get; set; }

    [Display(Name = "Ülke")]
    public string? Country { get; set; }

    [Display(Name = "Şehir")]
    public string? City { get; set; }

    [Display(Name = "Adres")]
    public string? Address { get; set; }

    [Display(Name = "Aktif mi?")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Onaylı mı?")]
    public bool IsApproved { get; set; }

    [Display(Name = "Global Verisi mi?")]
    public bool IsInTdc { get; set; }

    // Sub-items for management
    public List<ManufacturerContactViewModel> Contacts { get; set; } = new();
    public List<ManufacturerCategoryViewModel> SpecializedCategories { get; set; } = new();
    
    // Dropdowns
    public List<Category>? AllCategories { get; set; }
}

public class ManufacturerContactViewModel
{
    public int ContactId { get; set; }
    public string FullName { get; set; } = null!;
    public string? Position { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsDeleted { get; set; }
}

public class ManufacturerCategoryViewModel
{
    public int ManufacturerCategoryId { get; set; }
    public int CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public bool IsSpecialized { get; set; }
    public bool IsDeleted { get; set; }
}
