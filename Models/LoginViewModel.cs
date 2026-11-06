using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Firma Kodu gereklidir.")]
    [Display(Name = "Firma Kodu")]
    public string TenantCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Kullanıcı adı gereklidir.")]
    [Display(Name = "Kullanıcı Adı")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre gereklidir.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Beni Hatırla")]
    public bool RememberMe { get; set; }
}
