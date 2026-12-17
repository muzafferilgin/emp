using System.Globalization;
using System.Text.Json;
using EMP.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EMP.Controllers;

/// <summary>
/// ENDER1 yönetim paneli (tek sayfalık uygulama). Dosya wwwroot dışında (AdminApp/) tutulur,
/// bu yüzden herkese açık statik dosya olarak sunulmaz; yalnızca SuperAdmin oturumuna verilir.
/// Gerçek veri (SALT OKUNUR): ürünler/stok/ortalama-son maliyet, OEM numaraları ve OEM arama geçmişi
/// window.__DB olarak sayfaya enjekte edilir. Siparişler, cari ve diğer modüller hâlâ tarayıcıdaki demo veridir.
/// </summary>
[Authorize(Roles = "SuperAdmin")]
[Route("Admin/Yonetim")]
public class AdminAppController : Controller
{
    private readonly IWebHostEnvironment _env;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<AdminAppController> _log;

    private const int MaxProducts = 3000;
    private const int MaxOemPerProduct = 12;
    private const int MaxSearches = 5000;
    private const int MaxOrders = 2000;
    private const int MaxCustomers = 3000;
    private const int MaxPayments = 2000;

    public AdminAppController(IWebHostEnvironment env, ApplicationDbContext context, ILogger<AdminAppController> log)
    {
        _env = env;
        _context = context;
        _log = log;
    }

    // Panel kendi giriş ekranını atlasın: gerçek admin oturumu zaten doğrulandı.
    // Ayrıca önceki sürümlerden kalan uyumsuz velo_adm_* localStorage kayıtlarını bir kez temizle.
    private const string HeadScript =
        "<script>try{" +
        "if(localStorage.getItem(\"velo_adm_ver\")!==\"v4\"){" +
        "for(var i=localStorage.length-1;i>=0;i--){var k=localStorage.key(i);if(k&&k.indexOf(\"velo_adm_\")===0)localStorage.removeItem(k);}" +
        "localStorage.setItem(\"velo_adm_ver\",\"v4\");}" +
        "sessionStorage.setItem(\"velo_admin\",\"1\");sessionStorage.setItem(\"velo_admin_u\",\"ENDER1\");" +
        "}catch(e){}</script>";

    // html.adm-on body>*:not(#adm):not(#xpm)... kuralını geçmek için yüksek özgüllüklü stil
    private const string OverlayStyle =
        "<style>html.adm-on body>#emp-adm-back#emp-adm-back#emp-adm-back," +
        "html.adm-on body>#emp-adm-pill#emp-adm-pill#emp-adm-pill{display:block!important}</style>";

    private const string BackLink =
        "<a id=\"emp-adm-back\" href=\"/Admin?classic=true\" style=\"position:fixed;right:14px;bottom:14px;z-index:2147483000;" +
        "background:#0B2545;color:#fff;font:600 12.5px/1 system-ui,sans-serif;padding:10px 14px;border-radius:999px;" +
        "text-decoration:none;box-shadow:0 4px 14px rgba(0,0,0,.25)\">&larr; Gerçek admin</a>";

    private const string PillCss =
        "position:fixed;left:50%;transform:translateX(-50%);bottom:14px;z-index:2147483000;" +
        "font:600 12px/1 system-ui,sans-serif;padding:8px 12px;border-radius:999px;box-shadow:0 4px 14px rgba(0,0,0,.2);pointer-events:none;";

    private const string LivePill =
        "<div id=\"emp-adm-pill\" style=\"" + PillCss + "background:#128058;color:#fff\">Ürün/stok/maliyet ve OEM aramaları: GERÇEK veri (salt okunur): ürün, stok, OEM, müşteri, sipariş, cari</div>";

    private const string DemoPill =
        "<div id=\"emp-adm-pill\" style=\"" + PillCss + "background:#C8102E;color:#fff\">Veritabanı okunamadı veya ürün sayısı yetersiz · tüm veri demo</div>";

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var path = Path.Combine(_env.ContentRootPath, "AdminApp", "velo-admin-v4.html");
        if (!System.IO.File.Exists(path))
            return NotFound("Yönetim paneli dosyası bulunamadı: AdminApp/velo-admin-v4.html");

        var html = await System.IO.File.ReadAllTextAsync(path);

        string dbScript = "";
        try
        {
            dbScript = await BuildDbScriptAsync();
        }
        catch (Exception ex)
        {
            // Veritabanı okunamazsa panel demo veriyle açılır.
            _log.LogWarning(ex, "AdminApp: gerçek veri yüklenemedi, demo veriyle açılıyor");
        }

        var head = html.IndexOf("<head>", StringComparison.Ordinal);
        if (head >= 0)
            html = html.Insert(head + "<head>".Length, HeadScript + dbScript);

        var body = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (body >= 0)
            html = html.Insert(body, OverlayStyle + BackLink + (dbScript.Length > 0 ? LivePill : DemoPill));

        Response.Headers["Cache-Control"] = "no-store";
        return Content(html, "text/html; charset=utf-8");
    }

    private static decimal ToTry(decimal amount, string? currency, decimal? customRate, Dictionary<string, decimal> rates)
    {
        if (string.IsNullOrEmpty(currency)) return amount;
        var c = currency.ToUpperInvariant();
        if (c == "TRY" || c == "TL") return amount;
        if (customRate.HasValue && customRate.Value > 0) return amount * customRate.Value;
        if (rates.TryGetValue(c, out var rate) && rate > 0) return amount * rate;
        return amount;
    }

    private static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Panelin beklediği biçimde window.__DB üretir (salt okunur sorgular).
    /// p: [ad, kod, araç/açıklama, marka, stok, depo, teslim, liste fiyat, fiyat, durum]
    /// pm: kod -> {avg,last,cur,fx,fxp,bc}; oe: kod -> [{b,o}]; oq: arama kayıtları.
    /// Panel 20'den az ürünle gerçek moda geçmez (demo sipariş verisi çökmesin diye).
    /// </summary>
    private async Task<string> BuildDbScriptAsync()
    {
        var inv = CultureInfo.InvariantCulture;

        var rateList = await _context.ExchangeRates
            .Select(r => new { r.CurrencyCode, r.RateValue, r.RateDate })
            .ToListAsync();
        var rates = rateList
            .GroupBy(r => r.CurrencyCode.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.RateDate).First().RateValue);

        // Stoku olan veya hareket görmüş ürünler (silinmemiş)
        var withMoves = _context.StockMovements
            .Where(m => m.ProductKey != null)
            .Select(m => m.ProductKey!)
            .Distinct();

        // Son siparişler ve kalemleri (ürün kartları da buradan tamamlanır)
        var orderRows = await _context.Orders
            .AsNoTracking()
            .Where(o => !o.IsDeleted && o.OrderDate != null)
            .OrderByDescending(o => o.OrderDate)
            .Take(MaxOrders)
            .Select(o => new
            {
                o.OrderId, o.OrderDate, o.Status, o.SubtotalAmount, o.TaxAmount, o.TotalAmount,
                o.Currency, o.ExchangeRate, o.SalesChannel,
                CustomerId = o.User != null ? o.User.CustomerId : (int?)null
            })
            .ToListAsync();
        var orderIds = orderRows.Select(o => o.OrderId).ToList();
        var itemRows = await _context.OrderItems
            .AsNoTracking()
            .Where(i => i.OrderId != null && orderIds.Contains(i.OrderId.Value) && i.ProductKey != null)
            .Select(i => new { i.OrderId, i.ProductKey, i.Quantity, i.UnitPrice, i.Currency, i.ExchangeRate })
            .ToListAsync();
        var orderKeys = itemRows.Select(i => i.ProductKey!).Distinct().ToList();

        var products = await _context.Products
            .AsNoTracking()
            .Where(p => !p.IsDeleted && p.ProductKey != null
                        && ((p.QuantityInStock ?? 0) > 0 || withMoves.Contains(p.ProductKey)))
            .OrderByDescending(p => p.QuantityInStock ?? 0)
            .ThenBy(p => p.ProductKey)
            .Take(MaxProducts)
            .Select(p => new
            {
                p.ProductKey, p.ProductNumber, p.ProductName, p.ProDescription,
                p.BrandName, p.QuantityInStock, p.BasePrice, p.BaseCurrency, p.EanNumber
            })
            .ToListAsync();

        if (products.Count < 20) return "";

        // Siparişlerde geçen ama listede olmayan ürünleri de ekle (panel satırı eşleyebilsin)
        var have = new HashSet<string>(products.Select(x => x.ProductKey!));
        var missing = orderKeys.Where(k => !have.Contains(k)).ToList();
        if (missing.Count > 0)
        {
            var extra = await _context.Products
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.ProductKey != null && missing.Contains(p.ProductKey))
                .Select(p => new
                {
                    p.ProductKey, p.ProductNumber, p.ProductName, p.ProDescription,
                    p.BrandName, p.QuantityInStock, p.BasePrice, p.BaseCurrency, p.EanNumber
                })
                .ToListAsync();
            products.AddRange(extra);
        }

        var keys = products.Select(p => p.ProductKey!).ToList();

        // Ortalama / son alış maliyeti (TL) — AdminController.StockDetails ile aynı mantık
        var moves = await _context.StockMovements
            .AsNoTracking()
            .Where(m => keys.Contains(m.ProductKey!)
                        && (m.MovementType == "Giriş" || m.MovementType == "SatınAlma" || m.MovementType == "Devir")
                        && (m.UnitCost ?? 0) > 0 && (m.Quantity ?? 0) > 0)
            .Select(m => new { m.ProductKey, m.Quantity, m.UnitCost, m.Currency, m.ExchangeRate, m.MovementDate })
            .ToListAsync();
        var costs = new Dictionary<string, (decimal Avg, decimal Last)>();
        foreach (var g in moves.GroupBy(m => m.ProductKey!))
        {
            decimal total = 0; int qty = 0;
            foreach (var m in g)
            {
                var q = m.Quantity ?? 0;
                total += q * ToTry(m.UnitCost ?? 0, m.Currency, m.ExchangeRate, rates);
                qty += q;
            }
            var last = g.OrderByDescending(m => m.MovementDate).First();
            costs[g.Key] = (qty > 0 ? total / qty : 0, ToTry(last.UnitCost ?? 0, last.Currency, last.ExchangeRate, rates));
        }

        var pRows = new List<object[]>();
        var pmMap = new Dictionary<string, object>();
        var codeByKey = new Dictionary<string, string>();
        var usedCodes = new HashSet<string>();
        foreach (var x in products)
        {
            var code = string.IsNullOrWhiteSpace(x.ProductNumber) ? x.ProductKey! : x.ProductNumber!.Trim();
            if (!usedCodes.Add(code)) { code = x.ProductKey!; usedCodes.Add(code); }   // aynı kod iki ürüne düşmesin
            codeByKey[x.ProductKey!] = code;

            var price = R2(x.BasePrice ?? 0);
            var desc = (x.ProDescription ?? "").Trim();
            if (desc.Length > 120) desc = desc.Substring(0, 120);
            pRows.Add(new object[]
            {
                x.ProductName ?? code, code, desc, x.BrandName ?? "", x.QuantityInStock ?? 0,
                "Ana depo", "Aynı gün", price, price, "s"
            });

            var cm = new Dictionary<string, object> { ["cur"] = "TRY", ["fx"] = 1, ["fxp"] = 0 };
            if (costs.TryGetValue(x.ProductKey!, out var c))
            {
                cm["avg"] = R2(c.Avg > 0 ? c.Avg : c.Last);
                cm["last"] = R2(c.Last > 0 ? c.Last : c.Avg);
            }
            if (!string.IsNullOrWhiteSpace(x.EanNumber)) cm["bc"] = x.EanNumber!.Trim();
            pmMap[code] = cm;
        }

        // OEM numaraları (ürün başına en fazla MaxOemPerProduct)
        var oemRows = await _context.Oemnumbers
            .AsNoTracking()
            .Where(o => o.ProductKey != null && o.OemNumber != null && keys.Contains(o.ProductKey))
            .Select(o => new { o.ProductKey, o.OemNumber, o.Manufacturer })
            .ToListAsync();
        var oeMap = new Dictionary<string, List<object>>();
        foreach (var g in oemRows.GroupBy(o => o.ProductKey!))
        {
            if (!codeByKey.TryGetValue(g.Key, out var code)) continue;
            oeMap[code] = g.GroupBy(o => o.OemNumber!.Trim()).Select(h => h.First())
                .Take(MaxOemPerProduct)
                .Select(o => (object)new { b = o.Manufacturer ?? "", o = o.OemNumber!.Trim(), v = "", n = "" })
                .ToList();
        }

        // OEM arama geçmişi (en yeni MaxSearches kayıt)
        var searches = await _context.OemSearchHistories
            .AsNoTracking()
            .OrderByDescending(s => s.SearchDate)
            .Take(MaxSearches)
            .Select(s => new
            {
                s.Id, s.OemNumber, s.ResultCount, s.IsFound, s.SearchDate,
                Company = s.User != null && s.User.Customer != null ? s.User.Customer.CompanyName : null
            })
            .ToListAsync();
        var oqList = searches.Select(s => (object)new
        {
            id = "o" + s.Id.ToString(inv),
            q = s.OemNumber,
            n = s.ResultCount,
            f = s.IsFound ? 1 : 0,
            t = new DateTimeOffset(DateTime.SpecifyKind(s.SearchDate, DateTimeKind.Utc)).ToUnixTimeMilliseconds(),
            u = (int?)null,
            s = 1,
            cn = s.Company ?? "Misafir / bilinmiyor"
        }).ToList();

        // Müşteriler (tedarikçi kartları hariç) ve cari bakiyeleri. Bakiye eksi = müşteri bize borçlu.
        var custRows = await _context.Customers
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.CariType != "Vendor")
            .OrderBy(c => c.CustomerId)
            .Take(MaxCustomers)
            .Select(c => new
            {
                c.CustomerId, c.CompanyName, c.City, c.AdvisorName, c.Phone, c.Email,
                c.CreditLimit, c.CurrentBalance, c.IsActive, c.CreatedAt
            })
            .ToListAsync();
        var accRows = await _context.CustomerAccounts
            .AsNoTracking()
            .Where(a => a.CustomerId != null)
            .Select(a => new { a.CustomerId, a.CurrentBalance, a.CreditLimit })
            .ToListAsync();
        var accByCust = accRows.GroupBy(a => a.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => (Bal: g.Sum(a => a.CurrentBalance ?? 0), Lim: g.Max(a => a.CreditLimit ?? 0)));
        var dlList = custRows.Select(c =>
        {
            decimal bal = c.CurrentBalance ?? 0, lim = c.CreditLimit ?? 0;
            if (accByCust.TryGetValue(c.CustomerId, out var ac)) { bal = ac.Bal; if (ac.Lim > 0) lim = ac.Lim; }
            return (object)new
            {
                id = c.CustomerId,
                name = c.CompanyName,
                city = c.City ?? "",
                ct = c.AdvisorName ?? "",
                tel = c.Phone ?? "",
                mail = c.Email ?? "",
                limit = R2(lim),
                debt = R2(bal < 0 ? -bal : 0),
                st = c.IsActive == false ? "Pasif" : "Aktif",
                tier = "B",
                since = c.CreatedAt.HasValue ? c.CreatedAt.Value.Year.ToString(inv) : "",
                note = ""
            };
        }).ToList();
        var custIds = new HashSet<int>(custRows.Select(c => c.CustomerId));

        string MapStatus(string? st) => (st ?? "").ToLowerInvariant() switch
        {
            "confirmed" => "Hazırlanıyor",
            "shipped" => "Sevk edildi",
            "delivered" => "Teslim edildi",
            "cancelled" => "İptal",
            _ => "Onay bekliyor"
        };
        var itemsByOrder = itemRows.GroupBy(i => i.OrderId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        var ordList = new List<object>();
        foreach (var o in orderRows)
        {
            if (o.CustomerId == null || !custIds.Contains(o.CustomerId.Value)) continue;
            if (!itemsByOrder.TryGetValue(o.OrderId, out var its)) continue;
            var lines = new List<object[]>();
            decimal net = 0;
            foreach (var i in its)
            {
                if (!codeByKey.TryGetValue(i.ProductKey!, out var code)) continue;
                var qty = i.Quantity ?? 0;
                if (qty <= 0) continue;
                var unit = R2(ToTry(i.UnitPrice ?? 0, i.Currency ?? o.Currency, i.ExchangeRate ?? o.ExchangeRate, rates));
                lines.Add(new object[] { code, qty, unit });
                net += qty * unit;
            }
            if (lines.Count == 0) continue;
            var kdv = R2(ToTry(o.TaxAmount, o.Currency, o.ExchangeRate, rates));
            var tot = R2(ToTry(o.TotalAmount, o.Currency, o.ExchangeRate, rates));
            ordList.Add(new
            {
                no = "S-" + o.OrderId.ToString(inv),
                dl = o.CustomerId.Value,
                t = new DateTimeOffset(DateTime.SpecifyKind(o.OrderDate!.Value, DateTimeKind.Local)).ToUnixTimeMilliseconds(),
                lines,
                net = R2(net),
                sh = 0,
                kdv,
                tot,
                s = MapStatus(o.Status),
                pay = "Cari hesap",
                ship = "Standart kargo"
            });
        }

        // Ödemeler (son MaxPayments); müşteri, sipariş → kullanıcı üzerinden bulunur
        var payRows = await _context.Payments
            .AsNoTracking()
            .Where(p => p.Amount != null && p.PaymentDate != null)
            .OrderByDescending(p => p.PaymentDate)
            .Take(MaxPayments)
            .Select(p => new
            {
                p.PaymentId, p.Amount, p.Currency, p.ExchangeRate, p.PaymentMethod, p.PaymentDate, p.Status, p.TransactionId,
                CustomerId = p.Order.User != null ? p.Order.User.CustomerId : (int?)null
            })
            .ToListAsync();
        var payList = new List<object>();
        foreach (var py in payRows)
        {
            if (py.CustomerId == null || !custIds.Contains(py.CustomerId.Value)) continue;
            var st = (py.Status ?? "").ToLowerInvariant();
            var ps = st.Contains("pend") || st.Contains("bekle") ? "Bekliyor"
                   : st.Contains("fail") || st.Contains("declin") || st.Contains("red") ? "Reddedildi"
                   : "Onaylandı";
            payList.Add(new
            {
                id = "TH-" + py.PaymentId.ToString(inv),
                dl = py.CustomerId.Value,
                t = new DateTimeOffset(DateTime.SpecifyKind(py.PaymentDate!.Value, DateTimeKind.Local)).ToUnixTimeMilliseconds(),
                m = py.PaymentMethod,
                a = R2(ToTry(py.Amount ?? 0, py.Currency, py.ExchangeRate, rates)),
                s = ps,
                @ref = py.TransactionId ?? ""
            });
        }

        var json = JsonSerializer.Serialize(new { p = pRows, pm = pmMap, oe = oeMap, oq = oqList, dl = dlList, ord = ordList, pay = payList });
        // Varsayılan kodlayıcı < > & karakterlerini kaçırdığı için </script> kırılması olmaz.
        return "<script>window.__DB=" + json + ";</script>";
    }
}
