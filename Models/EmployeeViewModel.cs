using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class EmployeeViewModel
{
    public int EmployeeId { get; set; }

    [Required(ErrorMessage = "Kullanıcı seçimi zorunludur.")]
    [Display(Name = "Kullanıcı / Personel")]
    public int UserId { get; set; }

    [Display(Name = "Bağlı Olduğu Müşteri (Opsiyonel)")]
    public int? CustomerId { get; set; }

    [Display(Name = "Unvan")]
    public string? Title { get; set; }

    [Display(Name = "Departman")]
    public string? Department { get; set; }

    [Display(Name = "Maaş")]
    [DataType(DataType.Currency)]
    public decimal? Salary { get; set; }

    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    // Dropdown verileri
    public List<User>? Users { get; set; }
    public List<Customer>? Customers { get; set; }
}
