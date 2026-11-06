using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class CustomerEditViewModel
{
    public int CustomerId { get; set; }

    [Required(ErrorMessage = "Şirket adı zorunludur.")]
    [Display(Name = "Şirket Adı")]
    public string CompanyName { get; set; } = string.Empty;

    [Display(Name = "Vergi Numarası")]
    public string? TaxNumber { get; set; }

    [Display(Name = "Vergi Dairesi")]
    public string? TaxOffice { get; set; }

    [Required(ErrorMessage = "Müşteri grubu seçilmelidir.")]
    [Display(Name = "Müşteri Grubu")]
    public int GroupId { get; set; }

    public bool IsActive { get; set; }

    [Display(Name = "Müşteri Numarası")]
    public string? CustomerNo { get; set; }

    [Display(Name = "Şehir")]
    public string? City { get; set; }

    [Display(Name = "Muhasebe Numarası")]
    public string? AccountingNo { get; set; }

    [Display(Name = "Danışman")]
    public string? AdvisorName { get; set; }

    // For SelectList
    public List<CustomerGroup>? Groups { get; set; }
}
