using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class AdminUserViewModel
{
    public int AuthUserId { get; set; }
    public int UserId { get; set; }

    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "E-posta / Kullanıcı Adı")]
    public string Email { get; set; } = null!;

    [Display(Name = "Şifre (Boş bırakılırsa değişmez)")]
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [Display(Name = "Ad")]
    public string FirstName { get; set; } = null!;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [Display(Name = "Soyad")]
    public string LastName { get; set; } = null!;

    [Display(Name = "Telefon")]
    public string? PhoneNumber { get; set; }

    [Display(Name = "Aktif mi?")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Bağlı Şirket")]
    public int? CustomerId { get; set; }

    [Display(Name = "Kilitli mi?")]
    public bool IsLocked { get; set; }

    [Display(Name = "Atanan Roller")]
    public List<int> SelectedRoleIds { get; set; } = new List<int>();

    [Display(Name = "Özel Yetkiler (Claims)")]
    public List<ClaimItem> UserClaims { get; set; } = new List<ClaimItem>();

    // Dropdown listeleri
    public List<AuthRole>? AvailableRoles { get; set; }
    public List<CustomerLookupItem>? AvailableCustomers { get; set; }
    
    [Display(Name = "Bağlı B2B Sitesi (Kiracı)")]
    public string? TenantId { get; set; }
    public List<Tenant>? AvailableTenants { get; set; }

    [Display(Name = "Bu Kiracıdaki Rolü")]
    public string? Role { get; set; }
}

public class AdminRoleViewModel
{
    public int RoleId { get; set; }

    [Required(ErrorMessage = "Rol adı zorunludur.")]
    [Display(Name = "Rol Adı")]
    public string RoleName { get; set; } = null!;

    [Display(Name = "Açıklama / Damga")]
    public string? ConcurrencyStamp { get; set; }

    [Display(Name = "Rol Yetkileri (Claims)")]
    public List<ClaimItem> RoleClaims { get; set; } = new List<ClaimItem>();
}

public class ClaimItem
{
    public string Type { get; set; } = null!;
    public string Value { get; set; } = null!;
    public bool IsDeleted { get; set; }
}

public class CustomerLookupItem
{
    public string TenantId { get; set; } = null!;
    public int CustomerId { get; set; }
    public string CompanyName { get; set; } = null!;
}
