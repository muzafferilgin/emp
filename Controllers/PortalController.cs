using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EMP.Data;

namespace EMP.Controllers;

/// <summary>
/// Bayi portalı sekme sayfaları (Kampanyalar, Ürün detayları). Yalnızca okuma yapar;
/// mevcut hiçbir controller / servis davranışını değiştirmez.
/// </summary>
[Authorize]
public class PortalController : Controller
{
    private readonly ApplicationDbContext _context;

    public PortalController(ApplicationDbContext context)
    {
        _context = context;
    }

    public class CampaignCardVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string Code { get; set; } = "";
        public string ValueText { get; set; } = "";
        public int? DaysLeft { get; set; }
        public DateTime? ValidTo { get; set; }
        public string? BrandName { get; set; }
        public string? BrandLogo { get; set; }
        public int? MinQuantity { get; set; }
        public decimal? MinOrderAmount { get; set; }
    }

    public class CampaignPageVm
    {
        public List<CampaignCardVm> Active { get; set; } = new();
        public int EndedCount { get; set; }
    }

    [HttpGet]
    public async Task<IActionResult> Kampanyalar()
    {
        var now = DateTime.Now;
        var rows = await _context.Discounts
            .AsNoTracking()
            .Include(d => d.DiscountBrands).ThenInclude(b => b.Manufacturer)
            .Where(d => d.IsActive == true)
            .OrderByDescending(d => d.ShowOnBanner == true)
            .ThenBy(d => d.ValidTo)
            .ToListAsync();

        var vm = new CampaignPageVm();
        foreach (var d in rows)
        {
            var started = d.ValidFrom == null || d.ValidFrom <= now;
            var ended = d.ValidTo != null && d.ValidTo < now;
            if (ended) { vm.EndedCount++; continue; }
            if (!started) continue;

            var brand = d.DiscountBrands.Select(b => b.Manufacturer).FirstOrDefault(m => m != null);
            var isPercent = (d.DiscountType ?? "").Contains("Percent", StringComparison.OrdinalIgnoreCase)
                            || (d.DiscountType ?? "").Contains("Yüzde", StringComparison.OrdinalIgnoreCase);
            vm.Active.Add(new CampaignCardVm
            {
                Id = d.DiscountId,
                Name = d.CampaignName ?? d.DiscountCode,
                Description = d.Description,
                Code = d.DiscountCode,
                ValueText = isPercent ? $"%{d.DiscountValue:0.##}'e varan" : $"{d.DiscountValue:N2} ₺ indirim",
                ValidTo = d.ValidTo,
                DaysLeft = d.ValidTo == null ? null : Math.Max(0, (int)Math.Ceiling((d.ValidTo.Value - now).TotalDays)),
                BrandName = brand?.ShortName ?? brand?.CompanyName,
                BrandLogo = brand?.LogoPath,
                MinQuantity = d.MinQuantity,
                MinOrderAmount = d.MinOrderAmount
            });
        }
        return View(vm);
    }

    [HttpGet]
    public IActionResult UrunDetaylari() => View();
}
