using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class CustomerGroupViewModel
{
    public int GroupId { get; set; }

    [Required(ErrorMessage = "Grup adı zorunludur.")]
    [Display(Name = "Grup Adı")]
    [StringLength(100)]
    public string GroupName { get; set; } = null!;

    [Display(Name = "İndirim Oranı (%)")]
    [Range(0, 100, ErrorMessage = "İndirim oranı 0 ile 100 arasında olmalıdır.")]
    public decimal? DiscountRate { get; set; }

    [Display(Name = "Açıklama")]
    public string? Description { get; set; }
}
