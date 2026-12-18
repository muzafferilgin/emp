using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using EMP.Data;
using EMP.Models;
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
        "<div id=\"emp-adm-pill\" style=\"" + PillCss + "background:#128058;color:#fff\">Stok kartı &amp; Katalog: CANLI veritabanı bağlantısı aktif (PostgreSQL)</div>";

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
                        && ((p.QuantityInStock ?? 0) > 0 || p.CloneProductKey != null || withMoves.Contains(p.ProductKey)))
            .OrderByDescending(p => p.CloneProductKey != null)
            .ThenByDescending(p => p.QuantityInStock ?? 0)
            .ThenBy(p => p.ProductKey)
            .Take(MaxProducts)
            .Select(p => new
            {
                p.ProductKey, p.ProductNumber, p.ProductName, p.ProDescription,
                p.BrandName, p.QuantityInStock, p.BasePrice, p.BaseCurrency, p.EanNumber,
                p.IsActive, p.ProductGroup, p.QuantityUnit, p.PackagingUnit, p.CloneProductKey, p.CreatedAt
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
                    p.BrandName, p.QuantityInStock, p.BasePrice, p.BaseCurrency, p.EanNumber,
                    p.IsActive, p.ProductGroup, p.QuantityUnit, p.PackagingUnit, p.CloneProductKey, p.CreatedAt
                })
                .ToListAsync();
            products.AddRange(extra);
        }

        var keys = products.Select(p => p.ProductKey!).ToList();

        // Kayıtlı genişletilmiş stok kartı meta verileri (ProductCardMeta)
        var metaMap = new Dictionary<string, Dictionary<string, JsonElement>>();
        try
        {
            var metaRows = await _context.ProductCardMetas
                .AsNoTracking()
                .Where(m => keys.Contains(m.ProductKey))
                .ToListAsync();
            foreach (var mr in metaRows)
            {
                try
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(mr.MetaJson);
                    if (dict != null) metaMap[mr.ProductKey] = dict;
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "ProductCardMeta okunamadı");
        }

        // Tüm stok hareketleri (maliyet + hareket geçmişi)
        var allMoves = await _context.StockMovements
            .AsNoTracking()
            .Where(m => m.ProductKey != null && keys.Contains(m.ProductKey))
            .OrderByDescending(m => m.MovementDate)
            .Select(m => new { m.MovementId, m.ProductKey, m.MovementType, m.Quantity, m.UnitCost, m.Currency, m.ExchangeRate, m.PreviousStock, m.NewStock, m.MovementDate, m.Notes })
            .ToListAsync();

        var costs = new Dictionary<string, (decimal Avg, decimal Last, string? LastDate)>();
        foreach (var g in allMoves.Where(m =>
                     (m.MovementType == "Giriş" || m.MovementType == "SatınAlma" || m.MovementType == "Devir")
                     && (m.UnitCost ?? 0) > 0 && (m.Quantity ?? 0) > 0)
                 .GroupBy(m => m.ProductKey!))
        {
            decimal total = 0; int qty = 0;
            foreach (var m in g)
            {
                var q = m.Quantity ?? 0;
                total += q * ToTry(m.UnitCost ?? 0, m.Currency, m.ExchangeRate, rates);
                qty += q;
            }
            var last = g.OrderByDescending(m => m.MovementDate).First();
            costs[g.Key] = (qty > 0 ? total / qty : 0,
                ToTry(last.UnitCost ?? 0, last.Currency, last.ExchangeRate, rates),
                last.MovementDate?.ToString("yyyy-MM-dd", inv));
        }

        var pRows = new List<object[]>();
        var pmMap = new Dictionary<string, object>();
        var pkMap = new Dictionary<string, string>();
        var offMap = new Dictionary<string, bool>();
        var mvMap = new Dictionary<string, List<object>>();
        var codeByKey = new Dictionary<string, string>();
        var usedCodes = new HashSet<string>();
        foreach (var x in products)
        {
            var code = string.IsNullOrWhiteSpace(x.ProductNumber) ? x.ProductKey! : x.ProductNumber!.Trim();
            if (!usedCodes.Add(code)) { code = x.ProductKey!; usedCodes.Add(code); }   // aynı kod iki ürüne düşmesin
            codeByKey[x.ProductKey!] = code;
            pkMap[code] = x.ProductKey!;

            var netPrice = R2(x.BasePrice ?? 0);
            var listPrice = netPrice;
            var mainDepot = "Ana depo";

            var cm = new Dictionary<string, object>
            {
                ["cur"] = string.IsNullOrWhiteSpace(x.BaseCurrency) ? "TRY" : x.BaseCurrency!.Trim().ToUpperInvariant(),
                ["fx"] = 1,
                ["fxp"] = 0,
                ["avg"] = 0,
                ["last"] = 0,
                ["lastd"] = "",
                ["unit"] = string.IsNullOrWhiteSpace(x.QuantityUnit) ? "Adet" : x.QuantityUnit!.Trim(),
                ["ic"] = x.PackagingUnit ?? 1,
                ["grp"] = x.ProductGroup ?? ""
            };
            if (costs.TryGetValue(x.ProductKey!, out var c))
            {
                cm["avg"] = R2(c.Avg > 0 ? c.Avg : c.Last);
                cm["last"] = R2(c.Last > 0 ? c.Last : c.Avg);
                if (!string.IsNullOrEmpty(c.LastDate)) cm["lastd"] = c.LastDate;
            }
            if (!string.IsNullOrWhiteSpace(x.EanNumber)) cm["bc"] = x.EanNumber!.Trim();
            if (!string.IsNullOrWhiteSpace(x.CloneProductKey))
            {
                var cTs = x.CreatedAt.HasValue
                    ? new DateTimeOffset(DateTime.SpecifyKind(x.CreatedAt.Value, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
                    : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                cm["cl"] = new { s = new[] { x.CloneProductKey! }, t = cTs, pub = x.IsActive != false ? 1 : 0 };
            }

            if (metaMap.TryGetValue(x.ProductKey!, out var savedMeta))
            {
                foreach (var kv in savedMeta)
                {
                    if (kv.Key == "listPrice" && kv.Value.ValueKind == JsonValueKind.Number && kv.Value.TryGetDecimal(out var lp) && lp > 0)
                        listPrice = R2(lp);
                    else if (kv.Key == "mainDepot" && kv.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(kv.Value.GetString()))
                        mainDepot = kv.Value.GetString()!;
                    else
                        cm[kv.Key] = kv.Value;
                }
            }

            if (x.IsActive == false) offMap[code] = true;

            var desc = (x.ProDescription ?? "").Trim();
            if (desc.Length > 120) desc = desc.Substring(0, 120);
            pRows.Add(new object[]
            {
                x.ProductName ?? code, code, desc, x.BrandName ?? "", x.QuantityInStock ?? 0,
                mainDepot, "Aynı gün", listPrice, netPrice, "s"
            });
            pmMap[code] = cm;
        }

        foreach (var g in allMoves.GroupBy(m => m.ProductKey!))
        {
            if (!codeByKey.TryGetValue(g.Key, out var code)) continue;
            mvMap[code] = g.Take(50).Select(m =>
            {
                var q = m.Quantity ?? 0;
                var isOut = (m.MovementType ?? "").Contains("Çıkış", StringComparison.OrdinalIgnoreCase)
                            || (m.MovementType ?? "").Contains("Satış", StringComparison.OrdinalIgnoreCase)
                            || (m.NewStock.HasValue && m.PreviousStock.HasValue && m.NewStock.Value < m.PreviousStock.Value);
                var delta = isOut ? -Math.Abs(q) : Math.Abs(q);
                var ts = m.MovementDate.HasValue
                    ? new DateTimeOffset(DateTime.SpecifyKind(m.MovementDate.Value, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
                    : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                return (object)new
                {
                    t = ts,
                    k = m.MovementType ?? "Hareket",
                    d = delta,
                    q = Math.Abs(q),
                    doc = "SM-" + m.MovementId.ToString(inv),
                    dep = "Ana depo",
                    note = m.Notes ?? "",
                    u = "DB",
                    c = m.UnitCost.HasValue ? (decimal?)R2(ToTry(m.UnitCost.Value, m.Currency, m.ExchangeRate, rates)) : null
                };
            }).ToList();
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

        // Ürün görselleri (AllImages)
        var imgRows = await _context.AllImages
            .AsNoTracking()
            .Where(im => im.ProductKey != null && keys.Contains(im.ProductKey) && (!string.IsNullOrEmpty(im.S3Url) || !string.IsNullOrEmpty(im.ImageUrl)))
            .OrderByDescending(im => im.IsPrimary == true)
            .ThenBy(im => im.DisplayOrder ?? 999)
            .Select(im => new { im.ProductKey, Url = !string.IsNullOrEmpty(im.S3Url) ? im.S3Url : im.ImageUrl })
            .ToListAsync();
        var imgMap = new Dictionary<string, string>();
        foreach (var im in imgRows)
        {
            if (im.ProductKey != null && !string.IsNullOrEmpty(im.Url) && codeByKey.TryGetValue(im.ProductKey, out var c0) && !imgMap.ContainsKey(c0))
                imgMap[c0] = im.Url!;
        }

        // Tüm aktif parça üreticileri / markalar (Ürün klonla ve marka filtreleri için)
        var allBrands = await _context.AllSuppliers
            .AsNoTracking()
            .Where(s => s.IsActive && !string.IsNullOrWhiteSpace(s.SupplierName))
            .Select(s => s.SupplierName.Trim())
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync();
        var brandSet = new HashSet<string>(allBrands, StringComparer.OrdinalIgnoreCase);
        foreach (var pr in pRows)
        {
            var bn = (pr[3] as string ?? "").Trim();
            if (!string.IsNullOrEmpty(bn) && brandSet.Add(bn)) allBrands.Add(bn);
        }
        allBrands.Sort(StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true));

        var json = JsonSerializer.Serialize(new { p = pRows, pm = pmMap, pk = pkMap, off = offMap, mv = mvMap, oe = oeMap, oq = oqList, dl = dlList, ord = ordList, pay = payList, brands = allBrands, img = imgMap });
        // Varsayılan kodlayıcı < > & karakterlerini kaçırdığı için </script> kırılması olmaz.
        return "<script>window.__DB=" + json + ";</script>";
    }

    private static string CleanCode(string? s) =>
        string.IsNullOrWhiteSpace(s) ? "" : Regex.Replace(s.Trim().ToUpperInvariant(), @"[^A-Z0-9]", "");

    // =========================================================================
    // CANLI STOK KARTI API UÇLARI (PostgreSQL — Okuma / Arama / Yazma)
    // =========================================================================

    [HttpGet("api/products/search")]
    public async Task<IActionResult> SearchProducts([FromQuery] string? q, [FromQuery] string? brand, [FromQuery] int limit = 60)
    {
        var query = (q ?? "").Trim();
        var brandFilter = (brand ?? "").Trim();
        if (string.IsNullOrEmpty(query) && (string.IsNullOrEmpty(brandFilter) || brandFilter == "Tümü"))
            return Ok(new { items = Array.Empty<object>(), directCodes = Array.Empty<string>(), analogueCodes = Array.Empty<string>() });

        limit = Math.Clamp(limit, 1, 150);
        var clean = CleanCode(query);

        var pq = _context.Products.AsNoTracking().Where(p => !p.IsDeleted && p.ProductKey != null);
        if (!string.IsNullOrEmpty(brandFilter) && brandFilter != "Tümü")
            pq = pq.Where(p => p.BrandName == brandFilter);

        var oemDirectKeys = new HashSet<string>();
        if (!string.IsNullOrEmpty(query))
        {
            if (clean.Length >= 2)
            {
                var oemKeys = await _context.Oemnumbers
                    .AsNoTracking()
                    .Where(o => o.ProductKey != null && (o.CleanedOemNumber == clean || (o.OemNumber != null && o.OemNumber == query)))
                    .Select(o => o.ProductKey!)
                    .Distinct()
                    .Take(80)
                    .ToListAsync();
                foreach (var k in oemKeys) oemDirectKeys.Add(k);
            }

            pq = pq.Where(p =>
                (clean.Length >= 2 && p.CleanedProductNumber != null && (p.CleanedProductNumber == clean || p.CleanedProductNumber.StartsWith(clean)))
                || (clean.Length >= 6 && p.EanNumber != null && p.EanNumber == clean)
                || (p.ProductNumber != null && EF.Functions.ILike(p.ProductNumber, "%" + query + "%"))
                || (p.ProductName != null && EF.Functions.ILike(p.ProductName, "%" + query + "%"))
                || (clean.Length >= 2 && p.CloneProductKey != null && EF.Functions.ILike(p.CloneProductKey, "%" + clean + "%"))
                || (oemDirectKeys.Count > 0 && oemDirectKeys.Contains(p.ProductKey!)));
        }

        var directRows = await pq
            .OrderByDescending(p => clean.Length >= 2 && p.CleanedProductNumber == clean)
            .ThenByDescending(p => (p.QuantityInStock ?? 0) > 0)
            .ThenByDescending(p => p.QuantityInStock ?? 0)
            .ThenBy(p => p.ProductNumber)
            .Take(Math.Min(limit, 40))
            .Select(p => new
            {
                p.ProductKey, p.ProductNumber, p.ProductName, p.ProDescription,
                p.BrandName, p.QuantityInStock, p.BasePrice, p.BaseCurrency, p.EanNumber,
                p.IsActive, p.ProductGroup, p.QuantityUnit, p.PackagingUnit, p.CloneProductKey
            })
            .ToListAsync();

        var directKeySet = new HashSet<string>(directRows.Select(r => r.ProductKey!));

        // --- Açılış sayfasındaki (HomeController.Search) Klon + OEM Çapraz Referans Algoritması ---
        var analogueKeySet = new HashSet<string>();
        if (!string.IsNullOrEmpty(query) && directRows.Count > 0)
        {
            // 1) Çift yönlü CloneProductKey kümesi (klonun kaynağı + aynı kaynaktan klonlanan kardeşler)
            var clusterKeys = new HashSet<string>(directKeySet);
            foreach (var r in directRows)
            {
                if (!string.IsNullOrWhiteSpace(r.CloneProductKey))
                {
                    clusterKeys.Add(r.CloneProductKey!);
                    if (!directKeySet.Contains(r.CloneProductKey!))
                        analogueKeySet.Add(r.CloneProductKey!);
                }
            }

            var cloneSiblings = await _context.Products
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.ProductKey != null && p.CloneProductKey != null && clusterKeys.Contains(p.CloneProductKey))
                .Select(p => p.ProductKey!)
                .Take(60)
                .ToListAsync();
            foreach (var sk in cloneSiblings)
            {
                clusterKeys.Add(sk);
                if (!directKeySet.Contains(sk)) analogueKeySet.Add(sk);
            }

            // 1.5) Yerine geçen ürün (ProductSupersessions) yönlendirmesi
            var supList = await _context.ProductSupersessions
                .AsNoTracking()
                .Where(s => (clean.Length >= 2 && s.CleanedOldNumber == clean)
                            || clusterKeys.Contains(s.OldProductKey)
                            || clusterKeys.Contains(s.NewProductKey))
                .Take(40)
                .ToListAsync();
            foreach (var sr in supList)
            {
                if (!string.IsNullOrEmpty(sr.NewProductKey) && !directKeySet.Contains(sr.NewProductKey))
                {
                    clusterKeys.Add(sr.NewProductKey);
                    analogueKeySet.Add(sr.NewProductKey);
                }
                if (!string.IsNullOrEmpty(sr.OldProductKey) && !directKeySet.Contains(sr.OldProductKey))
                {
                    clusterKeys.Add(sr.OldProductKey);
                    analogueKeySet.Add(sr.OldProductKey);
                }
            }

            // 2) Ortak OEM numaraları üzerinden muadil ürünler (direct + klon kaynağı ürünlerin OEM'leri)
            var seedKeys = clusterKeys.Take(25).ToList();
            var sharedOems = await _context.Oemnumbers
                .AsNoTracking()
                .Where(o => o.ProductKey != null && seedKeys.Contains(o.ProductKey) && o.CleanedOemNumber != null && o.CleanedOemNumber != "")
                .Select(o => o.CleanedOemNumber!)
                .Distinct()
                .Take(40)
                .ToListAsync();

            if (sharedOems.Count > 0)
            {
                var oemAnalogueKeys = await _context.Oemnumbers
                    .AsNoTracking()
                    .Where(o => o.ProductKey != null && o.CleanedOemNumber != null && sharedOems.Contains(o.CleanedOemNumber))
                    .Select(o => o.ProductKey!)
                    .Distinct()
                    .Take(80)
                    .ToListAsync();
                foreach (var ak in oemAnalogueKeys)
                    if (!directKeySet.Contains(ak)) analogueKeySet.Add(ak);

                // Bu muadillerin klonlarını da ekle
                if (analogueKeySet.Count > 0)
                {
                    var anList = analogueKeySet.Take(60).ToList();
                    var anClones = await _context.Products
                        .AsNoTracking()
                        .Where(p => !p.IsDeleted && p.ProductKey != null && p.CloneProductKey != null && anList.Contains(p.CloneProductKey))
                        .Select(p => p.ProductKey!)
                        .Take(40)
                        .ToListAsync();
                    foreach (var ck in anClones)
                        if (!directKeySet.Contains(ck)) analogueKeySet.Add(ck);
                }
            }
        }

        var analogueRows = analogueKeySet.Count > 0
            ? await _context.Products
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.ProductKey != null && analogueKeySet.Contains(p.ProductKey))
                .OrderByDescending(p => (p.QuantityInStock ?? 0) > 0)
                .ThenByDescending(p => p.QuantityInStock ?? 0)
                .ThenBy(p => p.BrandName)
                .ThenBy(p => p.ProductNumber)
                .Take(80)
                .Select(p => new
                {
                    p.ProductKey, p.ProductNumber, p.ProductName, p.ProDescription,
                    p.BrandName, p.QuantityInStock, p.BasePrice, p.BaseCurrency, p.EanNumber,
                    p.IsActive, p.ProductGroup, p.QuantityUnit, p.PackagingUnit, p.CloneProductKey
                })
                .ToListAsync()
            : directRows.Take(0).ToList();

        var rows = directRows.Concat(analogueRows).ToList();
        var keys = rows.Select(r => r.ProductKey!).Distinct().ToList();
        var oemLookupKeys = rows.Select(r => r.ProductKey!)
            .Concat(rows.Where(r => !string.IsNullOrWhiteSpace(r.CloneProductKey)).Select(r => r.CloneProductKey!))
            .Distinct()
            .ToList();

        var metaMap = new Dictionary<string, Dictionary<string, JsonElement>>();
        if (keys.Count > 0)
        {
            try
            {
                var metas = await _context.ProductCardMetas.AsNoTracking().Where(m => keys.Contains(m.ProductKey)).ToListAsync();
                foreach (var mr in metas)
                {
                    try
                    {
                        var d = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(mr.MetaJson);
                        if (d != null) metaMap[mr.ProductKey] = d;
                    }
                    catch { }
                }
            }
            catch { }
        }

        var oemRows = oemLookupKeys.Count > 0
            ? await _context.Oemnumbers.AsNoTracking()
                .Where(o => o.ProductKey != null && o.OemNumber != null && oemLookupKeys.Contains(o.ProductKey))
                .Select(o => new { o.ProductKey, o.OemNumber, o.Manufacturer })
                .ToListAsync()
            : new();
        var oemByKey = oemRows.GroupBy(o => o.ProductKey!)
            .ToDictionary(g => g.Key, g => g.GroupBy(x => x.OemNumber!.Trim()).Select(h => h.First())
                .Take(MaxOemPerProduct)
                .Select(o => new { b = o.Manufacturer ?? "", o = o.OemNumber!.Trim(), v = "", n = "" }).ToList());

        var mvRows = keys.Count > 0
            ? await _context.StockMovements.AsNoTracking()
                .Where(m => m.ProductKey != null && keys.Contains(m.ProductKey))
                .OrderByDescending(m => m.MovementDate)
                .Select(m => new { m.MovementId, m.ProductKey, m.MovementType, m.Quantity, m.UnitCost, m.Currency, m.ExchangeRate, m.PreviousStock, m.NewStock, m.MovementDate, m.Notes })
                .ToListAsync()
            : new();

        var searchImgs = oemLookupKeys.Count > 0
            ? await _context.AllImages.AsNoTracking()
                .Where(im => im.ProductKey != null && oemLookupKeys.Contains(im.ProductKey) && (!string.IsNullOrEmpty(im.S3Url) || !string.IsNullOrEmpty(im.ImageUrl)))
                .OrderByDescending(im => im.IsPrimary == true)
                .ThenBy(im => im.DisplayOrder ?? 999)
                .Select(im => new { im.ProductKey, Url = !string.IsNullOrEmpty(im.S3Url) ? im.S3Url : im.ImageUrl })
                .ToListAsync()
            : new();
        var imgByKey = new Dictionary<string, string>();
        foreach (var im in searchImgs)
            if (im.ProductKey != null && !string.IsNullOrEmpty(im.Url) && !imgByKey.ContainsKey(im.ProductKey))
                imgByKey[im.ProductKey] = im.Url!;

        var critKeySet = oemLookupKeys.Count > 0
            ? new HashSet<string>(await _context.ProductCriteriaValues.AsNoTracking()
                .Where(cv => oemLookupKeys.Contains(cv.ProductKey))
                .Select(cv => cv.ProductKey)
                .Distinct()
                .ToListAsync())
            : new HashSet<string>();

        var rateList = await _context.ExchangeRates.Select(r => new { r.CurrencyCode, r.RateValue, r.RateDate }).ToListAsync();
        var rates = rateList.GroupBy(r => r.CurrencyCode.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.RateDate).First().RateValue);

        var items = new List<object>();
        var directCodes = new List<string>();
        var analogueCodes = new List<string>();
        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var x in rows)
        {
            var code = string.IsNullOrWhiteSpace(x.ProductNumber) ? x.ProductKey! : x.ProductNumber!.Trim();
            if (!seenCodes.Add(code)) code = x.ProductKey!;
            if (directKeySet.Contains(x.ProductKey!)) directCodes.Add(code);
            else analogueCodes.Add(code);

            var netPrice = R2(x.BasePrice ?? 0);
            var listPrice = netPrice;
            var mainDepot = "Ana depo";

            var pMoves = mvRows.Where(m => m.ProductKey == x.ProductKey).ToList();
            decimal avgCost = 0, lastCost = 0;
            string lastDate = "";
            var inMoves = pMoves.Where(m => (m.MovementType == "Giriş" || m.MovementType == "SatınAlma" || m.MovementType == "Devir") && (m.UnitCost ?? 0) > 0 && (m.Quantity ?? 0) > 0).ToList();
            if (inMoves.Count > 0)
            {
                decimal totC = 0; int totQ = 0;
                foreach (var m in inMoves) { var q0 = m.Quantity ?? 0; totC += q0 * ToTry(m.UnitCost ?? 0, m.Currency, m.ExchangeRate, rates); totQ += q0; }
                var lm = inMoves.OrderByDescending(m => m.MovementDate).First();
                avgCost = R2(totQ > 0 ? totC / totQ : 0);
                lastCost = R2(ToTry(lm.UnitCost ?? 0, lm.Currency, lm.ExchangeRate, rates));
                lastDate = lm.MovementDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
            }

            var cm = new Dictionary<string, object>
            {
                ["cur"] = string.IsNullOrWhiteSpace(x.BaseCurrency) ? "TRY" : x.BaseCurrency!.Trim().ToUpperInvariant(),
                ["fx"] = 1, ["fxp"] = 0, ["avg"] = avgCost, ["last"] = lastCost, ["lastd"] = lastDate,
                ["unit"] = string.IsNullOrWhiteSpace(x.QuantityUnit) ? "Adet" : x.QuantityUnit!.Trim(),
                ["ic"] = x.PackagingUnit ?? 1,
                ["grp"] = x.ProductGroup ?? ""
            };
            if (!string.IsNullOrWhiteSpace(x.EanNumber)) cm["bc"] = x.EanNumber!.Trim();
            if (!string.IsNullOrWhiteSpace(x.CloneProductKey))
            {
                cm["cloneKey"] = x.CloneProductKey!;
                cm["cl"] = new { s = new[] { x.CloneProductKey! }, t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), pub = x.IsActive != false ? 1 : 0 };
            }

            if (metaMap.TryGetValue(x.ProductKey!, out var sm))
            {
                foreach (var kv in sm)
                {
                    if (kv.Key == "listPrice" && kv.Value.ValueKind == JsonValueKind.Number && kv.Value.TryGetDecimal(out var lp) && lp > 0)
                        listPrice = R2(lp);
                    else if (kv.Key == "mainDepot" && kv.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(kv.Value.GetString()))
                        mainDepot = kv.Value.GetString()!;
                    else
                        cm[kv.Key] = kv.Value;
                }
            }

            var desc = (x.ProDescription ?? "").Trim();
            if (desc.Length > 120) desc = desc.Substring(0, 120);

            var mvList = pMoves.Take(50).Select(m =>
            {
                var q0 = m.Quantity ?? 0;
                var isOut = (m.MovementType ?? "").Contains("Çıkış", StringComparison.OrdinalIgnoreCase)
                            || (m.MovementType ?? "").Contains("Satış", StringComparison.OrdinalIgnoreCase)
                            || (m.NewStock.HasValue && m.PreviousStock.HasValue && m.NewStock.Value < m.PreviousStock.Value);
                var ts = m.MovementDate.HasValue
                    ? new DateTimeOffset(DateTime.SpecifyKind(m.MovementDate.Value, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
                    : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                return new
                {
                    t = ts, k = m.MovementType ?? "Hareket", d = isOut ? -Math.Abs(q0) : Math.Abs(q0), q = Math.Abs(q0),
                    doc = "SM-" + m.MovementId.ToString(CultureInfo.InvariantCulture), dep = "Ana depo",
                    note = m.Notes ?? "", u = "DB",
                    c = m.UnitCost.HasValue ? (decimal?)R2(ToTry(m.UnitCost.Value, m.Currency, m.ExchangeRate, rates)) : null
                };
            }).ToList();

            // Klon ürünün kendi OEM kaydı yoksa kaynak ürünün OEM'lerini miras al (HomeController ile aynı)
            object oemsForProduct = oemByKey.TryGetValue(x.ProductKey!, out var oel) && oel.Count > 0
                ? oel
                : (!string.IsNullOrWhiteSpace(x.CloneProductKey) && oemByKey.TryGetValue(x.CloneProductKey!, out var cloneOel)
                    ? cloneOel
                    : Array.Empty<object>());

            if (critKeySet.Contains(x.ProductKey!) || (!string.IsNullOrWhiteSpace(x.CloneProductKey) && critKeySet.Contains(x.CloneProductKey!)))
                cm["hasCrit"] = true;

            var imgForProduct = imgByKey.TryGetValue(x.ProductKey!, out var iu)
                ? iu
                : (!string.IsNullOrWhiteSpace(x.CloneProductKey) && imgByKey.TryGetValue(x.CloneProductKey!, out var ciu) ? ciu : "");

            items.Add(new
            {
                productKey = x.ProductKey,
                row = new object[] { x.ProductName ?? code, code, desc, x.BrandName ?? "", x.QuantityInStock ?? 0, mainDepot, "Aynı gün", listPrice, netPrice, "s" },
                off = x.IsActive == false,
                pm = cm,
                oe = oemsForProduct,
                mv = mvList,
                img = imgForProduct
            });
        }

        return Ok(new { items, directCodes, analogueCodes });
    }

    public class SaveProductCardRequest
    {
        public bool IsNew { get; set; }
        public string? ProductKey { get; set; }
        public string Code { get; set; } = "";
        public string? Name { get; set; }
        public string? Brand { get; set; }
        public string? Desc { get; set; }
        public decimal ListPrice { get; set; }
        public decimal NetPrice { get; set; }
        public int Stock { get; set; }
        public bool Off { get; set; }
        public string? MainDepot { get; set; }
        public string? Ean { get; set; }
        public string? ProductGroup { get; set; }
        public string? QuantityUnit { get; set; }
        public int? PackagingUnit { get; set; }
        public string? Currency { get; set; }
        public decimal? AvgCost { get; set; }
        public Dictionary<string, object?>? Meta { get; set; }
    }

    [HttpPost("api/products/save")]
    public async Task<IActionResult> SaveProductCard([FromBody] SaveProductCardRequest req)
    {
        if (req == null || string.IsNullOrWhiteSpace(req.Code))
            return BadRequest(new { ok = false, error = "Ürün kodu zorunludur." });

        var code = req.Code.Trim();
        var clean = CleanCode(code);
        var brand = (req.Brand ?? "").Trim();

        Product? prod = null;
        if (!string.IsNullOrWhiteSpace(req.ProductKey))
            prod = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == req.ProductKey && !p.IsDeleted);
        if (prod == null)
            prod = await _context.Products.FirstOrDefaultAsync(p => !p.IsDeleted && (p.ProductKey == code || p.ProductNumber == code));

        int oldStock = prod?.QuantityInStock ?? 0;
        bool created = false;

        if (prod == null)
        {
            var newKey = !string.IsNullOrEmpty(brand) ? $"{brand}_{clean}" : $"EMP_{clean}";
            if (await _context.Products.AnyAsync(p => p.ProductKey == newKey))
                newKey = $"{newKey}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

            prod = new Product
            {
                ProductKey = newKey,
                ProductNumber = code,
                CleanedProductNumber = clean,
                ProductName = string.IsNullOrWhiteSpace(req.Name) ? code : req.Name.Trim(),
                BrandName = brand,
                ProDescription = req.Desc?.Trim(),
                BasePrice = R2(req.NetPrice),
                BaseCurrency = string.IsNullOrWhiteSpace(req.Currency) ? "TRY" : req.Currency.Trim().ToUpperInvariant(),
                QuantityInStock = Math.Max(0, req.Stock),
                IsActive = !req.Off,
                IsDeleted = false,
                IsInTdc = false,
                EanNumber = string.IsNullOrWhiteSpace(req.Ean) ? null : req.Ean.Trim(),
                ProductGroup = string.IsNullOrWhiteSpace(req.ProductGroup) ? null : req.ProductGroup.Trim(),
                QuantityUnit = string.IsNullOrWhiteSpace(req.QuantityUnit) ? "Adet" : req.QuantityUnit.Trim(),
                PackagingUnit = req.PackagingUnit ?? 1,
                CreatedAt = DateTime.UtcNow
            };
            _context.Products.Add(prod);
            created = true;
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(req.Name)) prod.ProductName = req.Name.Trim();
            if (!string.IsNullOrWhiteSpace(brand)) prod.BrandName = brand;
            if (req.Desc != null) prod.ProDescription = req.Desc.Trim();
            prod.BasePrice = R2(req.NetPrice);
            if (!string.IsNullOrWhiteSpace(req.Currency)) prod.BaseCurrency = req.Currency.Trim().ToUpperInvariant();
            prod.QuantityInStock = Math.Max(0, req.Stock);
            prod.IsActive = !req.Off;
            if (req.Ean != null) prod.EanNumber = string.IsNullOrWhiteSpace(req.Ean) ? null : req.Ean.Trim();
            if (!string.IsNullOrWhiteSpace(req.ProductGroup)) prod.ProductGroup = req.ProductGroup.Trim();
            if (!string.IsNullOrWhiteSpace(req.QuantityUnit)) prod.QuantityUnit = req.QuantityUnit.Trim();
            if (req.PackagingUnit.HasValue && req.PackagingUnit.Value > 0) prod.PackagingUnit = req.PackagingUnit.Value;
        }

        var diff = Math.Max(0, req.Stock) - oldStock;
        if (diff != 0 || (created && req.Stock > 0))
        {
            _context.StockMovements.Add(new StockMovement
            {
                ProductKey = prod.ProductKey,
                MovementType = diff >= 0 ? "Giriş" : "Çıkış",
                Quantity = Math.Abs(diff),
                UnitCost = req.AvgCost.HasValue && req.AvgCost.Value > 0 ? R2(req.AvgCost.Value) : null,
                Currency = "TRY",
                PreviousStock = oldStock,
                NewStock = Math.Max(0, req.Stock),
                MovementDate = DateTime.UtcNow,
                Notes = created ? "Yeni stok kartı açılış stoku (Yönetim paneli)" : "Stok kartı güncellemesi (Yönetim paneli)"
            });
        }

        // Genişletilmiş stok kartı meta verisini ProductCardMeta tablosuna yaz
        var metaDict = req.Meta != null ? new Dictionary<string, object?>(req.Meta) : new Dictionary<string, object?>();
        metaDict["listPrice"] = R2(req.ListPrice);
        if (!string.IsNullOrWhiteSpace(req.MainDepot)) metaDict["mainDepot"] = req.MainDepot.Trim();
        var metaJson = JsonSerializer.Serialize(metaDict);

        var existingMeta = await _context.ProductCardMetas.FirstOrDefaultAsync(m => m.ProductKey == prod.ProductKey);
        if (existingMeta == null)
        {
            _context.ProductCardMetas.Add(new ProductCardMeta
            {
                ProductKey = prod.ProductKey!,
                MetaJson = metaJson,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = User.Identity?.Name ?? "SuperAdmin"
            });
        }
        else
        {
            existingMeta.MetaJson = metaJson;
            existingMeta.UpdatedAt = DateTime.UtcNow;
            existingMeta.UpdatedBy = User.Identity?.Name ?? "SuperAdmin";
        }

        // Stok kartındaki "Yerine geçen ürün" (rep) alanını dbo."ProductSupersessions" tablosuyla senkronize et
        if (metaDict.TryGetValue("rep", out var repObj))
        {
            var repCode = repObj?.ToString()?.Trim() ?? "";
            var existingSups = await _context.ProductSupersessions.Where(s => s.OldProductKey == prod.ProductKey).ToListAsync();
            if (string.IsNullOrEmpty(repCode))
            {
                if (existingSups.Count > 0) _context.ProductSupersessions.RemoveRange(existingSups);
            }
            else
            {
                var repClean = CleanCode(repCode);
                var targetProd = await _context.Products.AsNoTracking()
                    .FirstOrDefaultAsync(p => !p.IsDeleted && (p.ProductKey == repCode || p.ProductNumber == repCode || p.CleanedProductNumber == repClean));
                if (targetProd != null && targetProd.ProductKey != prod.ProductKey)
                {
                    if (existingSups.Count > 0) _context.ProductSupersessions.RemoveRange(existingSups);
                    _context.ProductSupersessions.Add(new ProductSupersession
                    {
                        OldProductKey = prod.ProductKey!,
                        OldProductNumber = prod.ProductNumber ?? prod.ProductKey,
                        CleanedOldNumber = CleanCode(prod.ProductNumber ?? prod.ProductKey),
                        NewProductKey = targetProd.ProductKey!,
                        NewProductNumber = targetProd.ProductNumber ?? targetProd.ProductKey,
                        Reason = "Stok kartı yerine geçen ürün tanımı",
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }
        }

        await _context.SaveChangesAsync();
        return Ok(new { ok = true, created, productKey = prod.ProductKey, code = prod.ProductNumber ?? prod.ProductKey });
    }

    public class UpdateStockRequest
    {
        public string? ProductKey { get; set; }
        public string Code { get; set; } = "";
        public int Stock { get; set; }
        public string? Note { get; set; }
    }

    [HttpPost("api/products/stock")]
    public async Task<IActionResult> UpdateProductStock([FromBody] UpdateStockRequest req)
    {
        if (req == null || (string.IsNullOrWhiteSpace(req.ProductKey) && string.IsNullOrWhiteSpace(req.Code)))
            return BadRequest(new { ok = false, error = "Ürün bilgisi eksik." });

        var prod = !string.IsNullOrWhiteSpace(req.ProductKey)
            ? await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == req.ProductKey && !p.IsDeleted)
            : await _context.Products.FirstOrDefaultAsync(p => !p.IsDeleted && (p.ProductNumber == req.Code || p.ProductKey == req.Code));
        if (prod == null) return NotFound(new { ok = false, error = "Ürün veritabanında bulunamadı." });

        var oldStock = prod.QuantityInStock ?? 0;
        var newStock = Math.Max(0, req.Stock);
        if (oldStock != newStock)
        {
            prod.QuantityInStock = newStock;
            _context.StockMovements.Add(new StockMovement
            {
                ProductKey = prod.ProductKey,
                MovementType = newStock > oldStock ? "Giriş" : "Çıkış",
                Quantity = Math.Abs(newStock - oldStock),
                Currency = "TRY",
                PreviousStock = oldStock,
                NewStock = newStock,
                MovementDate = DateTime.UtcNow,
                Notes = string.IsNullOrWhiteSpace(req.Note) ? "Hızlı stok güncellemesi (Yönetim paneli)" : req.Note.Trim()
            });
            await _context.SaveChangesAsync();
        }
        return Ok(new { ok = true, productKey = prod.ProductKey, stock = newStock });
    }

    public class BulkProductRequest
    {
        public List<string> Keys { get; set; } = new();
        public List<string> Codes { get; set; } = new();
        public string Action { get; set; } = ""; // "on", "off", "price"
        public decimal Percent { get; set; }
        public int Direction { get; set; } // 1 or -1
    }

    [HttpPost("api/products/bulk")]
    public async Task<IActionResult> BulkUpdateProducts([FromBody] BulkProductRequest req)
    {
        if (req == null || (req.Keys.Count == 0 && req.Codes.Count == 0))
            return BadRequest(new { ok = false, error = "Seçili ürün yok." });

        var prods = await _context.Products
            .Where(p => !p.IsDeleted && ((req.Keys.Count > 0 && p.ProductKey != null && req.Keys.Contains(p.ProductKey))
                                         || (req.Codes.Count > 0 && p.ProductNumber != null && req.Codes.Contains(p.ProductNumber))))
            .ToListAsync();

        foreach (var p in prods)
        {
            if (req.Action == "on") p.IsActive = true;
            else if (req.Action == "off") p.IsActive = false;
            else if (req.Action == "price" && req.Percent > 0 && req.Percent <= 90)
            {
                var cur = p.BasePrice ?? 0;
                p.BasePrice = R2(Math.Max(0, cur * (1m + req.Direction * req.Percent / 100m)));
            }
        }
        await _context.SaveChangesAsync();
        return Ok(new { ok = true, updated = prods.Count });
    }

    public class OemItemDto
    {
        public string B { get; set; } = "";
        public string O { get; set; } = "";
        public string? V { get; set; }
        public string? N { get; set; }
    }

    public class SaveOemRequest
    {
        public string? ProductKey { get; set; }
        public string Code { get; set; } = "";
        public List<OemItemDto> Oems { get; set; } = new();
    }

    [HttpPost("api/products/oem")]
    public async Task<IActionResult> SaveProductOems([FromBody] SaveOemRequest req)
    {
        if (req == null || (string.IsNullOrWhiteSpace(req.ProductKey) && string.IsNullOrWhiteSpace(req.Code)))
            return BadRequest(new { ok = false, error = "Ürün bilgisi eksik." });

        var prod = !string.IsNullOrWhiteSpace(req.ProductKey)
            ? await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.ProductKey == req.ProductKey && !p.IsDeleted)
            : await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => !p.IsDeleted && (p.ProductNumber == req.Code || p.ProductKey == req.Code));
        if (prod == null) return NotFound(new { ok = false, error = "Ürün veritabanında bulunamadı." });

        var existing = await _context.Oemnumbers.Where(o => o.ProductKey == prod.ProductKey).ToListAsync();
        var wanted = req.Oems
            .Where(x => !string.IsNullOrWhiteSpace(x.O))
            .Select(x => (Brand: (x.B ?? "").Trim(), Oem: x.O.Trim().ToUpperInvariant(), Clean: CleanCode(x.O)))
            .GroupBy(x => x.Brand.ToLowerInvariant() + "|" + x.Clean)
            .Select(g => g.First())
            .ToList();

        var wantedKeys = new HashSet<string>(wanted.Select(w => w.Brand.ToLowerInvariant() + "|" + w.Clean));
        foreach (var ex in existing)
        {
            var ek = (ex.Manufacturer ?? "").Trim().ToLowerInvariant() + "|" + CleanCode(ex.OemNumber);
            if (!wantedKeys.Contains(ek))
                _context.Oemnumbers.Remove(ex);
        }

        var existingKeys = new HashSet<string>(existing.Select(ex => (ex.Manufacturer ?? "").Trim().ToLowerInvariant() + "|" + CleanCode(ex.OemNumber)));
        foreach (var w in wanted)
        {
            var wk = w.Brand.ToLowerInvariant() + "|" + w.Clean;
            if (!existingKeys.Contains(wk))
            {
                _context.Oemnumbers.Add(new Oemnumber
                {
                    ProductKey = prod.ProductKey,
                    Manufacturer = w.Brand,
                    OemNumber = w.Oem,
                    CleanedOemNumber = w.Clean,
                    ReferenceType = "OEM"
                });
            }
        }

        await _context.SaveChangesAsync();
        return Ok(new { ok = true, count = wanted.Count });
    }

    [HttpGet("api/products/relations")]
    public async Task<IActionResult> GetProductRelations([FromQuery] string? productKey, [FromQuery] string? code)
    {
        var pk = (productKey ?? "").Trim();
        if (string.IsNullOrEmpty(pk) && !string.IsNullOrWhiteSpace(code))
        {
            var c = code.Trim();
            pk = await _context.Products.AsNoTracking()
                .Where(p => !p.IsDeleted && (p.ProductKey == c || p.ProductNumber == c))
                .Select(p => p.ProductKey!)
                .FirstOrDefaultAsync() ?? "";
        }
        if (string.IsNullOrEmpty(pk))
            return Ok(new { supersessions = Array.Empty<object>(), components = Array.Empty<object>(), accessories = Array.Empty<object>() });

        var sups = await _context.ProductSupersessions.AsNoTracking()
            .Where(s => s.OldProductKey == pk || s.NewProductKey == pk)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
        var comps = await _context.ProductComponents.AsNoTracking()
            .Where(c => c.ParentProductKey == pk)
            .OrderBy(c => c.SeqNo)
            .ToListAsync();
        var accs = await _context.ProductAccessories.AsNoTracking()
            .Where(a => a.ProductKey == pk)
            .OrderBy(a => a.SeqNo)
            .ToListAsync();

        return Ok(new { supersessions = sups, components = comps, accessories = accs });
    }

    public class ProductRelationRequest
    {
        public string Type { get; set; } = ""; // "component", "accessory", "supersession"
        public string Action { get; set; } = "add"; // "add", "remove"
        public string ProductKey { get; set; } = "";
        public string TargetCode { get; set; } = "";
        public int Quantity { get; set; } = 1;
        public string? Note { get; set; }
        public int? Id { get; set; }
    }

    [HttpPost("api/products/relations")]
    public async Task<IActionResult> SaveProductRelation([FromBody] ProductRelationRequest req)
    {
        if (req == null || string.IsNullOrWhiteSpace(req.Type))
            return BadRequest(new { ok = false, error = "İlişki türü gerekli." });

        var type = req.Type.Trim().ToLowerInvariant();
        if (req.Action == "remove" && req.Id.HasValue)
        {
            if (type == "component")
            {
                var row = await _context.ProductComponents.FindAsync(req.Id.Value);
                if (row != null) _context.ProductComponents.Remove(row);
            }
            else if (type == "accessory")
            {
                var row = await _context.ProductAccessories.FindAsync(req.Id.Value);
                if (row != null) _context.ProductAccessories.Remove(row);
            }
            else if (type == "supersession")
            {
                var row = await _context.ProductSupersessions.FindAsync(req.Id.Value);
                if (row != null) _context.ProductSupersessions.Remove(row);
            }
            await _context.SaveChangesAsync();
            return Ok(new { ok = true });
        }

        if (string.IsNullOrWhiteSpace(req.ProductKey) || string.IsNullOrWhiteSpace(req.TargetCode))
            return BadRequest(new { ok = false, error = "Kaynak ürün ve hedef ürün kodu zorunludur." });

        var tCode = req.TargetCode.Trim();
        var tClean = CleanCode(tCode);
        var target = await _context.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => !p.IsDeleted && (p.ProductKey == tCode || p.ProductNumber == tCode || p.CleanedProductNumber == tClean));
        if (target == null)
            return NotFound(new { ok = false, error = "Hedef ürün veritabanında bulunamadı: " + tCode });

        if (type == "component")
        {
            _context.ProductComponents.Add(new ProductComponent
            {
                ParentProductKey = req.ProductKey.Trim(),
                ComponentProductKey = target.ProductKey!,
                Quantity = Math.Max(1, req.Quantity),
                Note = req.Note?.Trim(),
                CreatedAt = DateTime.UtcNow
            });
        }
        else if (type == "accessory")
        {
            _context.ProductAccessories.Add(new ProductAccessory
            {
                ProductKey = req.ProductKey.Trim(),
                AccessoryProductKey = target.ProductKey!,
                Note = req.Note?.Trim(),
                CreatedAt = DateTime.UtcNow
            });
        }
        else if (type == "supersession")
        {
            var src = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.ProductKey == req.ProductKey.Trim());
            _context.ProductSupersessions.Add(new ProductSupersession
            {
                OldProductKey = req.ProductKey.Trim(),
                OldProductNumber = src?.ProductNumber ?? req.ProductKey.Trim(),
                CleanedOldNumber = CleanCode(src?.ProductNumber ?? req.ProductKey.Trim()),
                NewProductKey = target.ProductKey!,
                NewProductNumber = target.ProductNumber ?? target.ProductKey,
                Reason = req.Note?.Trim(),
                CreatedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();
        return Ok(new { ok = true, targetProductKey = target.ProductKey, targetCode = target.ProductNumber });
    }
}
