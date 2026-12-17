using System.Globalization;
using System.Text.Json.Serialization;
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

    private const string BuildStamp = "20261217-1 marka-doldur";
    private const int MaxProducts = 1_000_000;   // güvenlik sınırı; tüm ürünler gelir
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
    private const string HeadScript =
        "<script>try{sessionStorage.setItem(\"velo_admin\",\"1\");sessionStorage.setItem(\"velo_admin_u\",\"ENDER1\")}catch(e){}</script>";

    private const string BackLink =
        "<a href=\"/Admin?classic=true\" style=\"position:fixed;right:14px;bottom:14px;z-index:2147483000;" +
        "background:#0B2545;color:#fff;font:600 12.5px/1 system-ui,sans-serif;padding:10px 14px;border-radius:999px;" +
        "text-decoration:none;box-shadow:0 4px 14px rgba(0,0,0,.25)\">&larr; Gerçek admin</a>";

    // Veriyi yükler; yüklenemezse window.__DB tanımsız kalır ve panel demo veriyle açılır.
    private const string LoaderScript =
        "<script>try{var x=new XMLHttpRequest();x.open(\"GET\",\"/Admin/Yonetim/veri\",false);x.send();" +
        "if(x.status==200){var d=JSON.parse(x.responseText);if(d&&d.p&&d.p.length)window.__DB=d}}catch(e){}</script>";

    // Alttaki bilgi rozeti: gerçek veri mi demo mu olduğunu gösterir.
    private const string PillScript =
        "<script>(function(){var d=document.createElement(\"div\"),on=!!window.__DBON;" +
        "d.style.cssText=\"position:fixed;left:50%;transform:translateX(-50%);bottom:14px;z-index:2147483000;" +
        "font:600 12px/1 system-ui,sans-serif;padding:8px 12px;border-radius:999px;box-shadow:0 4px 14px rgba(0,0,0,.2);" +
        "pointer-events:none;color:#fff;background:\"+(on?\"#128058\":\"#C8102E\");" +
        "d.textContent=on?\"GERÇEK veri · \"+window.__DB.p.length+\" ürün · \"+(function(){var o={};window.__DB.p.forEach(function(p){if(p[3])o[p[3]]=1});return Object.keys(o).length})()+\" marka · sürüm \"+(window.__DB.v||\"eski\"):" +
        "\"Veritabanı okunamadı veya ürün sayısı yetersiz · tüm veri demo\";document.body.appendChild(d);" +
        "if(!on)return;var bt=document.createElement(\"button\");bt.textContent=\"Boş markaları doldur\";" +
        "bt.style.cssText=\"position:fixed;right:14px;bottom:14px;z-index:2147483000;font:600 12px/1 system-ui,sans-serif;padding:8px 12px;border-radius:999px;border:0;background:#0B2545;color:#fff;cursor:pointer\";" +
        "bt.onclick=function(){bt.disabled=true;bt.textContent=\"Kontrol ediliyor…\";fetch(\"/Admin/Yonetim/marka-tani\",{credentials:\"same-origin\"}).then(function(r){return r.json()}).then(function(t){" +
        "if(!t.fillableFromSupplier){alert(\"Doldurulabilir ürün yok. Markası boş: \"+t.brandEmpty+\" · tedarikçisi de yok.\");bt.disabled=false;bt.textContent=\"Boş markaları doldur\";return}" +
        "if(!confirm(\"Markası boş \"+t.brandEmpty+\" ürün var; \"+t.fillableFromSupplier+\" tanesine tedarikçi adı marka olarak yazılacak (dolu markalar değişmez). Veritabanı güncellensin mi?\")){bt.disabled=false;bt.textContent=\"Boş markaları doldur\";return}" +
        "bt.textContent=\"Yazılıyor…\";fetch(\"/Admin/Yonetim/marka-doldur\",{method:\"POST\",credentials:\"same-origin\",headers:{\"X-Velo-Admin\":\"1\"}}).then(function(r){return r.json()}).then(function(j){alert((j.updated||0)+\" ürünün markası dolduruldu. Sayfa yenileniyor.\");location.reload()})" +
        "}).catch(function(){alert(\"İşlem başarısız.\");bt.disabled=false;bt.textContent=\"Boş markaları doldur\"})};document.body.appendChild(bt)})()</script>";

    /// <summary>Panelin gerçek verisi (gzip JSON). Yalnızca SuperAdmin.</summary>
    [HttpGet("veri")]
    public async Task Data()
    {
        object? db = null;
        try
        {
            db = await BuildDbAsync();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "AdminApp: gerçek veri yüklenemedi, demo veriyle açılacak");
        }

        Response.Headers["Cache-Control"] = "no-store";
        Response.ContentType = "application/json; charset=utf-8";
        var gz = Request.Headers["Accept-Encoding"].ToString().Contains("gzip", StringComparison.OrdinalIgnoreCase);
        if (gz)
        {
            Response.Headers["Content-Encoding"] = "gzip";
            await using var z = new System.IO.Compression.GZipStream(Response.Body, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true);
            await JsonSerializer.SerializeAsync(z, db ?? new { });
        }
        else
        {
            await JsonSerializer.SerializeAsync(Response.Body, db ?? new { });
        }
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var path = Path.Combine(_env.ContentRootPath, "AdminApp", "velo-admin-v4.html");
        if (!System.IO.File.Exists(path))
            return NotFound("Yönetim paneli dosyası bulunamadı: AdminApp/velo-admin-v4.html");

        var html = await System.IO.File.ReadAllTextAsync(path);

        // Veri ayrı bir uçtan (gzip) senkron çekilir: sayfa içine gömmek yüzbinlerce ürün için çok büyük olurdu.
        var head = html.IndexOf("<head>", StringComparison.Ordinal);
        if (head >= 0)
            html = html.Insert(head + "<head>".Length, HeadScript + LoaderScript);

        var body = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (body >= 0)
            html = html.Insert(body, BackLink + PillScript);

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
    private async Task<object?> BuildDbAsync()
    {
        var inv = CultureInfo.InvariantCulture;

        var rateList = await _context.ExchangeRates
            .Select(r => new { r.CurrencyCode, r.RateValue, r.RateDate })
            .ToListAsync();
        var rates = rateList
            .GroupBy(r => r.CurrencyCode.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.RateDate).First().RateValue);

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
            .Where(p => !p.IsDeleted && p.ProductKey != null)
            .OrderBy(p => p.ProductKey)
            .Take(MaxProducts)
            .Select(p => new
            {
                p.ProductKey, p.ProductNumber, p.ProductName, p.ProDescription,
                p.BrandName, p.QuantityInStock, p.BasePrice, p.BaseCurrency, p.EanNumber, p.IsActive,
                SupplierName = p.AllSupplier != null ? p.AllSupplier.SupplierName : null
            })
            .ToListAsync();

        if (products.Count < 20) return null;

        
        // Ortalama / son alış maliyeti (TL) — AdminController.StockDetails ile aynı mantık
        var moves = await _context.StockMovements
            .AsNoTracking()
            .Where(m => m.ProductKey != null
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
        var offCodes = new List<string>();
        var pmMap = new Dictionary<string, object>();
        var codeByKey = new Dictionary<string, string>();
        var usedCodes = new HashSet<string>();
        foreach (var x in products)
        {
            var code = string.IsNullOrWhiteSpace(x.ProductNumber) ? x.ProductKey! : x.ProductNumber!.Trim();
            if (!usedCodes.Add(code)) { code = x.ProductKey!; usedCodes.Add(code); }   // aynı kod iki ürüne düşmesin
            codeByKey[x.ProductKey!] = code;
            if (x.IsActive != true) offCodes.Add(code);   // satışa kapalı (müşteri aramasında görünmez)

            // Marka: ürün kartındaki marka; boşsa tedarikçi (TecDoc markası) adı
            var brand = !string.IsNullOrWhiteSpace(x.BrandName) ? x.BrandName!.Trim()
                      : !string.IsNullOrWhiteSpace(x.SupplierName) ? x.SupplierName!.Trim() : "";
            var price = R2(x.BasePrice ?? 0);
            var desc = (x.ProDescription ?? "").Trim();
            if (desc.Length > 120) desc = desc.Substring(0, 120);
            pRows.Add(new object[]
            {
                x.ProductName ?? code, code, desc, brand, x.QuantityInStock ?? 0,
                "Ana depo", "Aynı gün", price, price, "s", x.ProductKey!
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
            .Where(o => o.ProductKey != null && o.OemNumber != null)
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

        return new { p = pRows, pm = pmMap, oe = oeMap, oq = oqList, dl = dlList, ord = ordList, pay = payList, off = offCodes, v = BuildStamp };
    }

    /// <summary>
    /// Markası boş ürünlerin durumunu raporlar (veritabanına yazmaz).
    /// Doldurma kaynağı: ürünün bağlı olduğu tedarikçi (AllSupplier.SupplierName) — arama sayfasının da marka olarak gösterdiği alan.
    /// </summary>
    [HttpGet("marka-tani")]
    public async Task<IActionResult> BrandReport()
    {
        var live = _context.Products.Where(p => !p.IsDeleted);
        var total = await live.CountAsync();
        var empty = live.Where(p => p.BrandName == null || p.BrandName.Trim() == "");
        var emptyCount = await empty.CountAsync();
        var fillable = await empty.CountAsync(p => p.AllSupplier != null && p.AllSupplier.SupplierName != null && p.AllSupplier.SupplierName.Trim() != "");
        var sample = await empty
            .Where(p => p.AllSupplier != null && p.AllSupplier.SupplierName != null && p.AllSupplier.SupplierName.Trim() != "")
            .GroupBy(p => p.AllSupplier!.SupplierName)
            .Select(g => new { brand = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .Take(30)
            .ToListAsync();
        var brandsNow = await live.Where(p => p.BrandName != null && p.BrandName.Trim() != "")
            .Select(p => p.BrandName!).Distinct().CountAsync();
        return Ok(new { total, brandEmpty = emptyCount, fillableFromSupplier = fillable, stillEmptyAfter = emptyCount - fillable, brandsNow, topBrandsToAdd = sample });
    }

    /// <summary>
    /// Markası boş (null / boşluk) ürünlere tedarikçi adını marka olarak yazar. Dolu markaları ASLA değiştirmez.
    /// 2000'lik gruplarla, her grup ayrı kaydedilir. Yalnızca SuperAdmin, özel başlık gerekli.
    /// </summary>
    [HttpPost("marka-doldur")]
    public async Task<IActionResult> FillBrands()
    {
        if (Request.Headers["X-Velo-Admin"] != "1") return BadRequest(new { error = "Geçersiz istek." });
        var updated = 0;
        for (var round = 0; round < 1000; round++)
        {
            var batch = await _context.Products
                .Where(p => !p.IsDeleted && (p.BrandName == null || p.BrandName.Trim() == "")
                            && p.AllSupplier != null && p.AllSupplier.SupplierName != null && p.AllSupplier.SupplierName.Trim() != "")
                .Select(p => new { Product = p, Name = p.AllSupplier!.SupplierName })
                .Take(2000)
                .ToListAsync();
            if (batch.Count == 0) break;
            foreach (var b in batch) b.Product.BrandName = b.Name.Trim();
            await _context.SaveChangesAsync();
            updated += batch.Count;
            _context.ChangeTracker.Clear();
        }
        _log.LogInformation("AdminApp marka-doldur: {User} {Count} ürünün markası dolduruldu", User?.Identity?.Name ?? "?", updated);
        return Ok(new { updated });
    }

    /// <summary>
    /// Panelden gelen fiyat / stok / satış durumu değişikliklerini veritabanına yazar.
    /// Liste fiyatı -> Product.BasePrice, stok -> Product.QuantityInStock (+ envanter satırları), satışa kapat -> Product.IsActive.
    /// Müşteri ürün arama sayfası bu alanlardan okur.
    /// </summary>
    [HttpPost("guncelle")]
    public async Task<IActionResult> Update([FromBody] AdminAppUpdateRequest? req)
    {
        // Özel başlık: başka sitelerden form ile yapılan istekleri (CSRF) reddeder, çünkü tarayıcı bu başlığı çapraz sitede ön kontrolsüz gönderemez.
        if (Request.Headers["X-Velo-Admin"] != "1") return BadRequest(new { error = "Geçersiz istek." });
        if (req?.Items == null || req.Items.Count == 0) return Ok(new { ok = new string[0], fail = new object[0] });
        if (req.Items.Count > 500) return BadRequest(new { error = "En fazla 500 ürün." });

        var okList = new List<string>();
        var failList = new List<object>();
        var who = User?.Identity?.Name ?? "?";

        var keys = req.Items.Where(i => !string.IsNullOrWhiteSpace(i.Key)).Select(i => i.Key!).Distinct().ToList();
        var prods = await _context.Products
            .Where(p => p.ProductKey != null && keys.Contains(p.ProductKey) && !p.IsDeleted)
            .ToDictionaryAsync(p => p.ProductKey!);
        var invs = await _context.Inventories
            .Where(i => i.ProductKey != null && keys.Contains(i.ProductKey))
            .ToListAsync();
        var invByKey = invs.GroupBy(i => i.ProductKey!).ToDictionary(g => g.Key, g => g.OrderBy(i => i.InventoryId).ToList());

        foreach (var it in req.Items)
        {
            var key = it.Key ?? "";
            if (!prods.TryGetValue(key, out var p)) { failList.Add(new { key, reason = "Ürün bulunamadı" }); continue; }
            if (it.ListPrice.HasValue && (it.ListPrice.Value < 0 || it.ListPrice.Value > 1_000_000_000m)) { failList.Add(new { key, reason = "Fiyat geçersiz" }); continue; }
            if (it.Stock.HasValue && (it.Stock.Value < 0 || it.Stock.Value > 10_000_000)) { failList.Add(new { key, reason = "Stok geçersiz" }); continue; }

            var before = $"fiyat={p.BasePrice}, stok={p.QuantityInStock}, aktif={p.IsActive}";
            if (it.ListPrice.HasValue) p.BasePrice = Math.Round(it.ListPrice.Value, 2, MidpointRounding.AwayFromZero);
            if (it.Off.HasValue) p.IsActive = !it.Off.Value;
            if (it.Stock.HasValue)
            {
                p.QuantityInStock = it.Stock.Value;
                if (invByKey.TryGetValue(key, out var rows) && rows.Count > 0)
                {
                    // Envanter satırlarının toplamı ürün stokuna eşit kalsın: fark ilk satıra, eksiye düşerse sondan satırlardan alınır.
                    var sum = rows.Sum(r => r.StockQuantity ?? 0);
                    var diff = it.Stock.Value - sum;
                    if (diff > 0)
                    {
                        rows[0].StockQuantity = (rows[0].StockQuantity ?? 0) + diff;
                    }
                    else if (diff < 0)
                    {
                        var need = -diff;
                        for (var k = rows.Count - 1; k >= 0 && need > 0; k--)
                        {
                            var have = rows[k].StockQuantity ?? 0;
                            var take = Math.Min(have, need);
                            rows[k].StockQuantity = have - take;
                            need -= take;
                        }
                    }
                }
            }
            _log.LogInformation("AdminApp güncelle: {User} {Key} önce[{Before}] sonra[fiyat={Price}, stok={Stock}, aktif={Active}]",
                who, key, before, p.BasePrice, p.QuantityInStock, p.IsActive);
            okList.Add(key);
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "AdminApp güncelle: kayıt başarısız");
            return StatusCode(500, new { error = "Veritabanına yazılamadı.", ok = new string[0], fail = req.Items.Select(i => new { key = i.Key, reason = "Kaydedilemedi" }) });
        }
        return Ok(new { ok = okList, fail = failList });
    }
}

public class AdminAppUpdateRequest
{
    [JsonPropertyName("items")] public List<AdminAppUpdateItem>? Items { get; set; }
}

public class AdminAppUpdateItem
{
    [JsonPropertyName("key")] public string? Key { get; set; }
    [JsonPropertyName("l")] public decimal? ListPrice { get; set; }
    [JsonPropertyName("s")] public int? Stock { get; set; }
    [JsonPropertyName("off")] public bool? Off { get; set; }
}
