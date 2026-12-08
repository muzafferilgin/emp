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
        public string? BannerUrl { get; set; }
        public List<string> Brands { get; set; } = new();
        public int? MinQuantity { get; set; }
        public decimal? MinOrderAmount { get; set; }
        public int ProductCount { get; set; }
    }

    public class CampaignPageVm
    {
        public List<CampaignCardVm> Active { get; set; } = new();
        public int EndedCount { get; set; }
    }

    /// <summary>Favorilerim sayfası: veriler tarayıcıda (localStorage) tutulur, sayfa istemci tarafında çizilir.</summary>
    [HttpGet]
    public IActionResult Favoriler() => View();

    [HttpGet]
    public IActionResult Duyurular() => View();

    [HttpGet]
    public IActionResult Iadeler() => View();

    /// <summary>İadeler sayfası için kullanıcının teslim edilmiş siparişleri (yalnızca okuma).</summary>
    [HttpGet]
    public async Task<IActionResult> IadeData()
    {
        var userIdStr = User.FindFirst("UserId")?.Value;
        if (!int.TryParse(userIdStr, out int userId)) return Json(new { orders = new List<object>() });

        var profile = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (profile == null) return Json(new { orders = new List<object>() });

        var rows = await _context.Orders.AsNoTracking()
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .Include(o => o.Shipments)
            .Where(o => o.UserId == profile.UserId && o.Status == "Delivered" && !o.IsDeleted)
            .OrderByDescending(o => o.OrderDate)
            .Take(60)
            .ToListAsync();

        var list = rows.Select(o =>
        {
            var delivered = o.Shipments.Select(s => s.ActualDeliveryDate).Max() ?? o.OrderDate ?? DateTime.Now;
            return new
            {
                no = "SP-" + o.OrderId,
                date = (o.OrderDate ?? delivered).ToString("dd.MM.yyyy"),
                eta = delivered.ToString("dd.MM.yyyy"),
                total = o.TotalAmount,
                items = o.OrderItems.Where(i => (i.Quantity ?? 0) > 0).Select(i => new
                {
                    name = i.Product != null ? i.Product.ProductName : "Ürün",
                    code = i.Product != null ? (i.Product.ProductNumber ?? "") : "",
                    brand = i.Product != null ? (i.Product.BrandName ?? "—") : "—",
                    cat = i.Product != null ? (i.Product.ProductGroupDescription ?? i.Product.ProductGroup ?? "Diğer") : "Diğer",
                    qty = i.Quantity ?? 1,
                    unit = i.UnitPrice ?? 0m
                }).ToList()
            };
        }).ToList();

        return Json(new { orders = list });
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
            var brandList = d.DiscountBrands.Select(b => b.Manufacturer).Where(m => m != null)
                .Select(m => (m!.ShortName ?? m.CompanyName ?? "").Trim()).Where(n => n.Length > 0).ToList();
            if (!string.IsNullOrWhiteSpace(d.ApplicableBrands))
                brandList.AddRange(d.ApplicableBrands.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0));
            if (brandList.Count == 0 && !string.IsNullOrWhiteSpace(d.ApplicableProducts))
            {
                var toks = d.ApplicableProducts.Split(new[] { ',', ';', '|', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).Take(60).ToList();
                if (toks.Count > 0)
                {
                    var pb = await _context.Products.AsNoTracking()
                        .Where(p => (toks.Contains(p.ProductKey) || (p.ProductNumber != null && toks.Contains(p.ProductNumber))) && p.BrandName != null)
                        .Select(p => p.BrandName!).Distinct().Take(4).ToListAsync();
                    brandList.AddRange(pb);
                }
            }
            brandList = brandList.Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToList();
            vm.Active.Add(new CampaignCardVm
            {
                Id = d.DiscountId,
                Name = d.CampaignName ?? d.DiscountCode,
                Description = d.Description,
                Code = d.DiscountCode,
                ValueText = isPercent ? $"%{d.DiscountValue:0.##}'e varan" : $"{d.DiscountValue:N2} ₺ indirim",
                ValidTo = d.ValidTo,
                DaysLeft = d.ValidTo == null ? null : Math.Max(0, (int)Math.Ceiling((d.ValidTo.Value - now).TotalDays)),
                BrandName = brandList.FirstOrDefault() ?? brand?.ShortName ?? brand?.CompanyName,
                BrandLogo = brand?.LogoPath,
                BannerUrl = string.IsNullOrWhiteSpace(d.BannerImageUrl) ? null : d.BannerImageUrl,
                Brands = brandList,
                MinQuantity = d.MinQuantity,
                MinOrderAmount = d.MinOrderAmount
            });
        }
        // Marka kartlarındaki "N ürün": markaya ait aktif ve stoktaki ürün sayısı
        foreach (var c in vm.Active.Where(x => !string.IsNullOrWhiteSpace(x.BrandName)))
        {
            var bn = c.BrandName!.Trim().ToLower();
            c.ProductCount = await _context.Products.AsNoTracking()
                .CountAsync(p => p.IsActive == true && !p.IsDeleted && (p.QuantityInStock ?? 0) > 0 && p.BrandName != null && p.BrandName.ToLower() == bn);
        }
        return View(vm);
    }

    [HttpGet]
    public IActionResult UrunDetaylari() => View();

    public class EkstreRowVm
    {
        public DateTime? Date { get; set; }
        public string Type { get; set; } = "";
        public string DocNo { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public string Kind { get; set; } = "";
        public DateTime? Due { get; set; }
        public bool Paid { get; set; }
    }

    public class EkstreVm
    {
        public string CompanyName { get; set; } = "";
        public string CustomerNo { get; set; } = "";
        public decimal Balance { get; set; }
        public decimal CreditLimit { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public string Currency { get; set; } = "₺";
        public List<EkstreRowVm> Rows { get; set; } = new();
    }

    public class PosInvVm
    {
        public string No { get; set; } = "";
        public string Issue { get; set; } = "";
        public string Due { get; set; } = "";
        public decimal Amount { get; set; }
    }

    public class SanalPosVm
    {
        public string CompanyName { get; set; } = "";
        public decimal Balance { get; set; }
        public decimal CreditLimit { get; set; }
        public string Currency { get; set; } = "₺";
        public List<PosInvVm> Invoices { get; set; } = new();
    }

    /// <summary>Sanal POS sayfası: cari bakiye, limit ve açık faturalar veritabanından; kart akışı demodur.</summary>
    [HttpGet]
    public async Task<IActionResult> SanalPos()
    {
        var vm = new SanalPosVm();
        if (int.TryParse(User.FindFirst("CustomerId")?.Value, out int cid))
        {
            var customer = await _context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == cid);
            if (customer != null)
            {
                vm.CompanyName = customer.CompanyName ?? "";
                vm.Balance = customer.CurrentBalance ?? 0m;
                vm.CreditLimit = customer.CreditLimit ?? 0m;
                var uids = await _context.Users.AsNoTracking().Where(u => u.CustomerId == cid).Select(u => u.UserId).ToListAsync();
                var closed = new[] { "paid", "ödendi", "odendi", "cancelled", "iptal" };
                var invs = await _context.Invoices.AsNoTracking()
                    .Where(i => i.UserId.HasValue && uids.Contains(i.UserId.Value)
                        && (i.TotalAmount ?? 0m) > 0
                        && (i.Status == null || !closed.Contains(i.Status.ToLower())))
                    .OrderBy(i => i.DueDate)
                    .Take(20)
                    .ToListAsync();
                vm.Invoices = invs.Select(i => new PosInvVm
                {
                    No = i.InvoiceNumber,
                    Issue = (i.IssueDate ?? DateOnly.FromDateTime(DateTime.Today)).ToString("yyyy-MM-dd"),
                    Due = (i.DueDate ?? i.IssueDate ?? DateOnly.FromDateTime(DateTime.Today)).ToString("yyyy-MM-dd"),
                    Amount = i.TotalAmount ?? 0m
                }).ToList();
            }
        }
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> CariEkstre()
    {
        var vm = new EkstreVm();
        Models.Customer? customer = null;
        if (int.TryParse(User.FindFirst("CustomerId")?.Value, out int cid))
        {
            customer = await _context.Customers.AsNoTracking()
                .Include(c => c.CustomerAccounts)
                .FirstOrDefaultAsync(c => c.CustomerId == cid);
        }
        if (customer != null)
        {
            vm.CompanyName = customer.CompanyName ?? "";
            vm.CustomerNo = !string.IsNullOrWhiteSpace(customer.CustomerNo) ? customer.CustomerNo : $"S{customer.CustomerId:D6}";
            vm.Balance = customer.CurrentBalance ?? 0m;
            vm.CreditLimit = customer.CreditLimit ?? 0m;
            vm.Currency = string.IsNullOrWhiteSpace(customer.AccountCurrency) ? "₺" : customer.AccountCurrency!;
            var ids = customer.CustomerAccounts.Select(a => a.AccountId).ToList();
            if (ids.Count > 0)
            {
                var tx = await _context.AccountTransactions.AsNoTracking()
                    .Include(t => t.Invoice)
                    .Where(t => t.AccountId.HasValue && ids.Contains(t.AccountId.Value))
                    .OrderByDescending(t => t.TransactionDate ?? DateTime.MinValue)
                    .Take(500).ToListAsync();
                foreach (var t in tx)
                {
                    var ty = t.TransactionType ?? "";
                    bool has(params string[] k) => k.Any(x => ty.Contains(x, StringComparison.OrdinalIgnoreCase));
                    string kind;
                    if (has("iade", "return", "refund")) kind = "iade";
                    else if (has("odeme", "ödeme", "payment", "tahsil", "havale", "kredi")) kind = "odeme";
                    else if (has("siparis", "sipariş", "order")) kind = "siparis";
                    else if (has("borc", "borç", "invoice", "fatura", "satis", "satış", "debit")) kind = "fatura";
                    else kind = t.InvoiceId.HasValue ? "fatura" : "odeme";
                    bool debit = kind == "fatura" || kind == "siparis";
                    var inv = t.Invoice;
                    var st = (inv?.Status ?? "").ToLowerInvariant();
                    bool paid = st.Contains("paid") || st.Contains("öden") || st.Contains("oden") || st.Contains("closed") || st.Contains("kapal");
                    vm.Rows.Add(new EkstreRowVm
                    {
                        Date = t.TransactionDate,
                        Type = ty,
                        Kind = kind,
                        DocNo = inv?.InvoiceNumber ?? t.InvoiceId?.ToString() ?? t.PaymentId?.ToString() ?? ("TR-" + t.TransactionId),
                        Description = t.Description ?? "",
                        Debit = debit ? t.Amount : 0,
                        Credit = debit ? 0 : t.Amount,
                        Due = inv?.DueDate?.ToDateTime(TimeOnly.MinValue),
                        Paid = paid
                    });
                }
                vm.TotalDebit = vm.Rows.Sum(r => r.Debit);
                vm.TotalCredit = vm.Rows.Sum(r => r.Credit);
            }
        }
        return View(vm);
    }

}
