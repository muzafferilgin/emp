using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace EMP.Models;

public class ProductCampaignQuotaEntry
{
    public int Quota { get; set; }
    public int Sold { get; set; }
}

public static class CampaignQuotaHelper
{
    public static Dictionary<string, ProductCampaignQuotaEntry> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<string, ProductCampaignQuotaEntry>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, ProductCampaignQuotaEntry>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return dict != null
                ? new Dictionary<string, ProductCampaignQuotaEntry>(dict, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, ProductCampaignQuotaEntry>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, ProductCampaignQuotaEntry>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static string? Serialize(Dictionary<string, ProductCampaignQuotaEntry>? dict)
    {
        if (dict == null || dict.Count == 0)
            return null;
        return JsonSerializer.Serialize(dict);
    }
}

public class CampaignProductItemDto
{
    public string ProductKey { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string? ProductNumber { get; set; }
    public string? BrandName { get; set; }
    public string? ProductGroup { get; set; }
    public decimal BasePrice { get; set; }
    public string Currency { get; set; } = "TRY";
    public int Stock { get; set; }
    public int? CampaignQuota { get; set; }
    public int SoldQuantity { get; set; }
}

public class ProductGroupSummaryDto
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = "";
    public string? GroupCode { get; set; }
    public int ProductCount { get; set; }
}

public class DiscountViewModel
{
    public int DiscountId { get; set; }

    [Required(ErrorMessage = "Kampanya / Kupon kodu zorunludur.")]
    [Display(Name = "Kampanya / Kupon Kodu")]
    public string DiscountCode { get; set; } = "";

    [Display(Name = "Kampanya Başlığı / Adı")]
    public string? CampaignName { get; set; }

    [Display(Name = "Kampanya Açıklaması ve Koşullar")]
    public string? Description { get; set; }

    [Required]
    [Display(Name = "Kampanya Kurgusu / İndirim Tipi")]
    public string DiscountType { get; set; } = "yüzde"; 
    // yüzde, sabit, x_al_y_ode, cok_al_az_ode, ozel_fiyat, kargo_bedava, odeme_iskontosu

    [Required]
    [Display(Name = "İndirim Değeri")]
    public decimal DiscountValue { get; set; }

    [Display(Name = "2. Kademe (Kaskad) İskonto Oranı (%)")]
    public decimal? SecondaryDiscountValue { get; set; }

    [Display(Name = "Kapsam")]
    public string DiscountScope { get; set; } = "global"; 
    // global, product, product_group, category, brand, customer_group

    [Display(Name = "Öncelik Sırası")]
    public int DiscountPriority { get; set; } = 1;

    [Display(Name = "Minimum Sepet Tutarı")]
    public decimal? MinOrderAmount { get; set; }

    [Display(Name = "Maksimum İndirim Tutarı")]
    public decimal? MaxDiscountAmount { get; set; }

    [Display(Name = "Minimum Alım Adedi")]
    public int? MinQuantity { get; set; } = 1;

    [Display(Name = "Alınacak Adet (X)")]
    public int? BuyQuantity { get; set; }

    [Display(Name = "Ödenecek Adet (Y)")]
    public int? PayQuantity { get; set; }

    [Display(Name = "Müşteri Başına Kullanım Limiti")]
    public int? MaxUsagePerCustomer { get; set; }

    [Display(Name = "Başlangıç Tarihi")]
    public DateTime? ValidFrom { get; set; } = DateTime.Today;

    [Display(Name = "Bitiş Tarihi")]
    public DateTime? ValidTo { get; set; } = DateTime.Today.AddMonths(1);

    [Display(Name = "Toplam Kullanım Limiti")]
    public int? UsageLimit { get; set; }

    public int UsedCount { get; set; }

    [Display(Name = "Kampanya Aktif")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Sepette Otomatik Uygulansın")]
    public bool IsAutoApply { get; set; } = true;

    [Display(Name = "Diğer İndirimlerle Birleştirilebilir")]
    public bool CanCombine { get; set; } = false;

    [Display(Name = "Müşteri Türü Kısıtlaması")]
    public string? CustomerTypeRestriction { get; set; } // null/all, Customer, Bayi, Both, VIP

    [Display(Name = "Vitrin Rozet Metni")]
    public string? BadgeText { get; set; }

    [Display(Name = "Rozet Rengi")]
    public string? BadgeColor { get; set; } = "purple"; // purple, emerald, amber, rose, sky

    [Display(Name = "Ana Sayfa Kampanya Banner Görseli")]
    public string? BannerImageUrl { get; set; }

    [Display(Name = "Açılış Sayfası Slider'ında Göster")]
    public bool ShowOnBanner { get; set; } = false;

    [Display(Name = "Banner Tıklama Hedef Linki")]
    public string? BannerTargetUrl { get; set; }

    [Display(Name = "Banner Görsel Dosyası")]
    public IFormFile? BannerFile { get; set; }

    public string? GeneratedBannerBase64 { get; set; }

    public string? ProductQuotasJson { get; set; }

    [Display(Name = "Stok / Kampanya Adedi Bitince Otomatik Sonlandır")]
    public bool AutoEndOnStockOut { get; set; } = true;

    // Relations & Multi-select bindings
    public List<int>? SelectedCategoryIds { get; set; } = new();
    public List<int>? SelectedManufacturerIds { get; set; } = new();
    public List<int>? SelectedCustomerGroupIds { get; set; } = new();
    public List<string>? SelectedProductGroups { get; set; } = new();
    public List<string>? SelectedProductKeys { get; set; } = new();

    // Preloaded Selected Products for Edit View
    public List<CampaignProductItemDto> SelectedProductsDetails { get; set; } = new();

    // Lookups
    public List<Category>? AvailableCategories { get; set; }
    public List<Manufacturer>? AvailableManufacturers { get; set; }
    public List<CustomerGroup>? AvailableGroups { get; set; }
    public List<ProductGroupSummaryDto>? AvailableProductGroups { get; set; }
}
