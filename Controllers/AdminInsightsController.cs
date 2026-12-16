using System.Globalization;
using System.Text;
using EMP.Data;
using EMP.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EMP.Controllers;

/// <summary>
/// Yönetim paneli (ciro / kâr / marj / stok maliyeti), En çok satanlar (ABC sınıflı) ve OEM top liste.
/// Yalnızca okuma yapar; mevcut tabloları ve AdminController'ı değiştirmez.
/// </summary>
[Authorize(Roles = "SuperAdmin,Admin")]
[Route("Admin/Raporlar")]
public class AdminInsightsController : Controller
{
    private readonly ApplicationDbContext _context;

    public AdminInsightsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // ------------------------------------------------------------------
    // Ortak yardımcılar
    // ------------------------------------------------------------------

    private sealed class SaleLine
    {
        public int OrderId { get; set; }
        public DateTime Date { get; set; }
        public int? UserId { get; set; }
        public string Key { get; set; } = "";
        public int Qty { get; set; }
        public decimal Net { get; set; } // KDV hariç, TL
    }

    private sealed class CostInfo
    {
        public decimal Avg { get; set; }
        public decimal Last { get; set; }
    }

    private static DateTime? PeriodStart(string period)
    {
        var today = DateTime.Today;
        switch (period)
        {
            case "7": return today.AddDays(-6);
            case "30": return today.AddDays(-29);
            case "90": return today.AddDays(-89);
            case "yil": return new DateTime(today.Year, 1, 1);
            case "tum": return null;
            default: return today.AddDays(-29);
        }
    }

    private static string PeriodLabel(string period)
    {
        switch (period)
        {
            case "7": return "Son 7 gün";
            case "30": return "Son 30 gün";
            case "90": return "Son 90 gün";
            case "yil": return "Bu yıl";
            case "tum": return "Tüm zamanlar";
            default: return "Son 30 gün";
        }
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

    private async Task<Dictionary<string, decimal>> LoadRatesAsync()
    {
        var list = await _context.ExchangeRates
            .Select(r => new { r.CurrencyCode, r.RateValue, r.RateDate })
            .ToListAsync();
        return list
            .GroupBy(r => r.CurrencyCode.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.RateDate).First().RateValue);
    }

    /// <summary>Ürün başına ortalama ve son alış maliyeti (TL) — ürün kartındaki hesapla aynı mantık.</summary>
    private async Task<Dictionary<string, CostInfo>> LoadCostsAsync(Dictionary<string, decimal> rates)
    {
        var moves = await _context.StockMovements
            .Where(m => m.ProductKey != null
                        && (m.MovementType == "Giriş" || m.MovementType == "SatınAlma" || m.MovementType == "Devir")
                        && (m.UnitCost ?? 0) > 0
                        && (m.Quantity ?? 0) > 0)
            .Select(m => new { m.ProductKey, m.Quantity, m.UnitCost, m.Currency, m.ExchangeRate, m.MovementDate })
            .ToListAsync();

        var result = new Dictionary<string, CostInfo>();
        foreach (var g in moves.GroupBy(m => m.ProductKey!))
        {
            decimal totalCost = 0;
            int totalQty = 0;
            foreach (var m in g)
            {
                var qty = m.Quantity ?? 0;
                totalCost += qty * ToTry(m.UnitCost ?? 0, m.Currency, m.ExchangeRate, rates);
                totalQty += qty;
            }
            var last = g.OrderByDescending(m => m.MovementDate).First();
            result[g.Key] = new CostInfo
            {
                Avg = totalQty > 0 ? totalCost / totalQty : 0,
                Last = ToTry(last.UnitCost ?? 0, last.Currency, last.ExchangeRate, rates)
            };
        }
        return result;
    }

    private static decimal UnitCost(Dictionary<string, CostInfo> costs, string key, string basis)
    {
        if (!costs.TryGetValue(key, out var c)) return 0;
        if (basis == "last") return c.Last > 0 ? c.Last : c.Avg;
        return c.Avg > 0 ? c.Avg : c.Last;
    }

    private async Task<List<SaleLine>> LoadSalesAsync(DateTime? fromDate, DateTime? toDate, Dictionary<string, decimal> rates)
    {
        var q = from i in _context.OrderItems
                join o in _context.Orders on i.OrderId equals o.OrderId
                where !o.IsDeleted && o.Status != "Cancelled" && i.ProductKey != null && o.OrderDate != null
                select new { o.OrderId, o.OrderDate, o.UserId, i.ProductKey, i.Quantity, i.UnitPrice, i.Currency, i.ExchangeRate };

        if (fromDate.HasValue) q = q.Where(x => x.OrderDate >= fromDate.Value);
        if (toDate.HasValue) q = q.Where(x => x.OrderDate < toDate.Value);

        var raw = await q.ToListAsync();
        return raw.Select(x => new SaleLine
        {
            OrderId = x.OrderId,
            Date = x.OrderDate!.Value,
            UserId = x.UserId,
            Key = x.ProductKey!,
            Qty = x.Quantity ?? 0,
            Net = ToTry((x.UnitPrice ?? 0) * (x.Quantity ?? 0), x.Currency, x.ExchangeRate, rates)
        }).ToList();
    }

    private static string Pct(decimal v) => v.ToString("0.0", CultureInfo.GetCultureInfo("tr-TR")) + "%";

    // ------------------------------------------------------------------
    // 1) Yönetim paneli
    // ------------------------------------------------------------------

    [HttpGet("Panel")]
    public async Task<IActionResult> Dashboard(string period = "30", string basis = "avg")
    {
        if (period != "7" && period != "30" && period != "90" && period != "yil") period = "30";
        if (basis != "last") basis = "avg";

        var start = PeriodStart(period)!.Value;
        var end = DateTime.Today.AddDays(1);
        var span = (end - start).Days;
        var prevStart = start.AddDays(-span);
        var hasPrev = period != "yil";

        var rates = await LoadRatesAsync();
        var costs = await LoadCostsAsync(rates);
        var sales = await LoadSalesAsync(hasPrev ? prevStart : start, end, rates);
        var cur = sales.Where(s => s.Date >= start).ToList();
        var prev = hasPrev ? sales.Where(s => s.Date < start).ToList() : new List<SaleLine>();

        decimal Revenue(List<SaleLine> l) => l.Sum(s => s.Net);
        void Profit(List<SaleLine> l, out decimal cost, out decimal costedRev)
        {
            decimal c = 0, r = 0;
            foreach (var s in l)
            {
                var uc = UnitCost(costs, s.Key, basis);
                if (uc <= 0) continue;
                c += uc * s.Qty;
                r += s.Net;
            }
            cost = c;
            costedRev = r;
        }

        Profit(cur, out var curCost, out var curCostedRev);
        Profit(prev, out var prevCost, out var prevCostedRev);

        var vm = new InsightsDashboardViewModel
        {
            Period = period,
            PeriodLabel = PeriodLabel(period),
            CostBasis = basis,
            Revenue = Revenue(cur),
            Cost = curCost,
            Profit = curCostedRev - curCost,
            Margin = curCostedRev > 0 ? (curCostedRev - curCost) / curCostedRev * 100 : 0,
            HasPrev = hasPrev && prev.Count > 0,
            PrevRevenue = Revenue(prev),
            PrevProfit = prevCostedRev - prevCost,
            PrevMargin = prevCostedRev > 0 ? (prevCostedRev - prevCost) / prevCostedRev * 100 : 0,
            OrderCount = cur.Select(s => s.OrderId).Distinct().Count(),
            UncostedLines = cur.Count(s => UnitCost(costs, s.Key, basis) <= 0)
        };

        // Sipariş durumları ve tahsilat
        var orders = await _context.Orders
            .Where(o => !o.IsDeleted && o.OrderDate != null && o.OrderDate >= start && o.OrderDate < end)
            .Select(o => new { o.Status, o.SubtotalAmount, o.PaidAmount })
            .ToListAsync();
        vm.StatusCounts = orders.GroupBy(o => o.Status ?? "Pending").ToDictionary(g => g.Key, g => g.Count());
        vm.PendingOrders = orders.Count(o => o.Status == "Pending");
        vm.PendingOrderAmount = orders.Where(o => o.Status == "Pending").Sum(o => o.SubtotalAmount);
        vm.CancelledOrders = orders.Count(o => o.Status == "Cancelled");
        vm.Collected = orders.Where(o => o.Status != "Cancelled").Sum(o => o.PaidAmount ?? 0);

        // Alacak: cari bakiyesi eksi olan müşterilerin bize borcu
        var accounts = await _context.CustomerAccounts
            .Select(a => new { a.CustomerId, a.CurrentBalance })
            .ToListAsync();
        vm.Receivable = accounts.Where(a => (a.CurrentBalance ?? 0) < 0).Sum(a => -(a.CurrentBalance ?? 0));
        var balanceByCustomer = accounts
            .Where(a => a.CustomerId.HasValue)
            .GroupBy(a => a.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(a => a.CurrentBalance ?? 0));

        // Stok maliyeti
        var stockProducts = await _context.Products
            .Where(p => !p.IsDeleted && p.ProductKey != null && (p.QuantityInStock ?? 0) > 0)
            .Select(p => new { p.ProductKey, p.QuantityInStock, p.BasePrice, p.BrandName, p.ProductName, p.ProductNumber })
            .ToListAsync();
        var soldKeys = new HashSet<string>((await LoadSalesAsync(DateTime.Today.AddDays(-89), end, rates)).Select(s => s.Key));
        foreach (var p in stockProducts)
        {
            var q = p.QuantityInStock ?? 0;
            var uc = UnitCost(costs, p.ProductKey!, basis);
            costs.TryGetValue(p.ProductKey!, out var ci);
            vm.StockQty += q;
            vm.StockCostValue += q * uc;
            vm.StockAvgValue += q * (ci?.Avg ?? 0);
            vm.StockLastValue += q * (ci?.Last ?? 0);
            vm.StockSaleValue += q * (p.BasePrice ?? 0);
            if (uc <= 0) vm.MissingCostProducts++;
            if (!soldKeys.Contains(p.ProductKey!)) { vm.DeadStockProducts++; vm.DeadStockCost += q * uc; }
        }
        vm.StockProducts = stockProducts.Count;
        vm.OutOfStock = await _context.Products.CountAsync(p => !p.IsDeleted && (p.QuantityInStock ?? 0) <= 0 && p.Inventories.Any());
        vm.LowStock = await _context.Products
            .Where(p => !p.IsDeleted && p.Inventories.Any(i => p.QuantityInStock <= i.ReorderLevel))
            .CountAsync();

        // Trend (günlük; 90 gün / yıl için haftalık-aylık)
        var buckets = new List<(DateTime Start, DateTime End, string Label)>();
        if (period == "yil")
        {
            for (var m = 1; m <= DateTime.Today.Month; m++)
            {
                var a = new DateTime(DateTime.Today.Year, m, 1);
                buckets.Add((a, a.AddMonths(1), a.ToString("MMM", CultureInfo.GetCultureInfo("tr-TR"))));
            }
        }
        else if (period == "90")
        {
            for (var d = start; d < end; d = d.AddDays(7))
                buckets.Add((d, d.AddDays(7), d.ToString("dd.MM")));
        }
        else
        {
            for (var d = start; d < end; d = d.AddDays(1))
                buckets.Add((d, d.AddDays(1), d.ToString("dd.MM")));
        }
        foreach (var b in buckets)
        {
            var part = cur.Where(s => s.Date >= b.Start && s.Date < b.End).ToList();
            Profit(part, out var pc, out var pr);
            vm.TrendLabels.Add(b.Label);
            vm.TrendRevenue.Add(Math.Round(Revenue(part), 2));
            vm.TrendProfit.Add(Math.Round(pr - pc, 2));
        }

        // Ürün / marka / müşteri kırılımı
        var keys = cur.Select(s => s.Key).Distinct().ToList();
        var prodInfo = await _context.Products
            .Where(p => p.ProductKey != null && keys.Contains(p.ProductKey))
            .Select(p => new { p.ProductKey, p.ProductNumber, p.ProductName, p.BrandName, p.QuantityInStock })
            .ToListAsync();
        var prodMap = prodInfo.GroupBy(p => p.ProductKey!).ToDictionary(g => g.Key, g => g.First());

        var perProduct = new List<InsightProductRow>();
        foreach (var g in cur.GroupBy(s => s.Key))
        {
            var uc = UnitCost(costs, g.Key, basis);
            prodMap.TryGetValue(g.Key, out var pi);
            var rev = g.Sum(s => s.Net);
            var qty = g.Sum(s => s.Qty);
            var row = new InsightProductRow
            {
                Key = g.Key,
                Code = pi?.ProductNumber ?? g.Key,
                Name = pi?.ProductName ?? "",
                Brand = pi?.BrandName ?? "—",
                Qty = qty,
                Revenue = rev,
                Stock = pi?.QuantityInStock ?? 0
            };
            if (uc > 0)
            {
                row.Cost = uc * qty;
                row.CostedRevenue = rev;
                row.Profit = rev - row.Cost;
                row.Margin = rev > 0 ? row.Profit / rev * 100 : 0;
            }
            perProduct.Add(row);
        }

        vm.TopProducts = perProduct.Where(p => p.Margin.HasValue).OrderByDescending(p => p.Profit).Take(5).ToList();
        vm.LowMarginProducts = perProduct.Where(p => p.Margin.HasValue && p.Revenue > 0).OrderBy(p => p.Margin).Take(5).ToList();

        vm.Brands = perProduct
            .GroupBy(p => p.Brand)
            .Select(g =>
            {
                var rev = g.Sum(p => p.CostedRevenue);
                var cost = g.Sum(p => p.Cost);
                return new InsightBrandRow
                {
                    Name = g.Key,
                    Qty = g.Sum(p => p.Qty),
                    Revenue = rev,
                    Cost = cost,
                    Profit = rev - cost,
                    Margin = rev > 0 ? (rev - cost) / rev * 100 : 0
                };
            })
            .Where(b => b.Revenue > 0)
            .OrderByDescending(b => b.Profit)
            .Take(8)
            .ToList();

        var userCustomer = await _context.Users
            .Where(u => u.CustomerId != null)
            .Select(u => new { u.UserId, u.CustomerId })
            .ToListAsync();
        var userToCustomer = userCustomer.ToDictionary(u => u.UserId, u => u.CustomerId!.Value);
        var custNames = await _context.Customers
            .Select(c => new { c.CustomerId, c.CompanyName })
            .ToListAsync();
        var nameMap = custNames.ToDictionary(c => c.CustomerId, c => c.CompanyName);

        var perCustomer = new Dictionary<int, InsightCustomerRow>();
        var custOrders = new Dictionary<int, HashSet<int>>();
        var custCostedRev = new Dictionary<int, decimal>();
        foreach (var s in cur)
        {
            if (s.UserId == null || !userToCustomer.TryGetValue(s.UserId.Value, out var cid)) continue;
            if (!perCustomer.TryGetValue(cid, out var row))
            {
                row = new InsightCustomerRow
                {
                    CustomerId = cid,
                    Name = nameMap.TryGetValue(cid, out var n) ? n : ("Müşteri #" + cid),
                    Balance = balanceByCustomer.TryGetValue(cid, out var bal) ? bal : 0
                };
                perCustomer[cid] = row;
                custOrders[cid] = new HashSet<int>();
                custCostedRev[cid] = 0;
            }
            row.Revenue += s.Net;
            custOrders[cid].Add(s.OrderId);
            var uc = UnitCost(costs, s.Key, basis);
            if (uc > 0)
            {
                row.Profit += s.Net - uc * s.Qty;
                custCostedRev[cid] += s.Net;
            }
        }
        foreach (var kv in perCustomer)
        {
            kv.Value.Orders = custOrders[kv.Key].Count;
            kv.Value.Margin = custCostedRev[kv.Key] > 0 ? kv.Value.Profit / custCostedRev[kv.Key] * 100 : (decimal?)null;
        }
        vm.Customers = perCustomer.Values.OrderByDescending(c => c.Revenue).Take(8).ToList();

        return View("Dashboard", vm);
    }

    // ------------------------------------------------------------------
    // 2) En çok satanlar (A+ / A / B / C)
    // ------------------------------------------------------------------

    private async Task<TopSellersViewModel> BuildTopSellersAsync(string period, string metric, string dir, string abc, string? q, int limit, bool withOem)
    {
        if (period != "7" && period != "30" && period != "90" && period != "yil" && period != "tum") period = "90";
        if (metric != "revenue" && metric != "profit") metric = "qty";
        if (dir != "asc") dir = "desc";
        if (abc != "A+" && abc != "A" && abc != "B" && abc != "C") abc = "";
        if (limit < 25) limit = 25;
        if (limit > 5000) limit = 5000;

        var start = PeriodStart(period);
        var rates = await LoadRatesAsync();
        var costs = await LoadCostsAsync(rates);
        var sales = await LoadSalesAsync(start, DateTime.Today.AddDays(1), rates);

        var userCustomer = await _context.Users
            .Where(u => u.CustomerId != null)
            .Select(u => new { u.UserId, u.CustomerId })
            .ToListAsync();
        var userToCustomer = userCustomer.ToDictionary(u => u.UserId, u => u.CustomerId!.Value);

        var keys = sales.Select(s => s.Key).Distinct().ToList();
        var info = await _context.Products
            .Where(p => p.ProductKey != null && keys.Contains(p.ProductKey))
            .Select(p => new { p.ProductKey, p.ProductNumber, p.ProductName, p.BrandName, p.QuantityInStock })
            .ToListAsync();
        var infoMap = info.GroupBy(p => p.ProductKey!).ToDictionary(g => g.Key, g => g.First());

        var all = new List<InsightProductRow>();
        foreach (var g in sales.GroupBy(s => s.Key))
        {
            infoMap.TryGetValue(g.Key, out var pi);
            var uc = UnitCost(costs, g.Key, "avg");
            var qty = g.Sum(s => s.Qty);
            var rev = g.Sum(s => s.Net);
            var row = new InsightProductRow
            {
                Key = g.Key,
                Code = pi?.ProductNumber ?? g.Key,
                Name = pi?.ProductName ?? "",
                Brand = pi?.BrandName ?? "—",
                Qty = qty,
                OrderCount = g.Select(s => s.OrderId).Distinct().Count(),
                CustomerCount = g.Where(s => s.UserId != null && userToCustomer.ContainsKey(s.UserId.Value))
                                 .Select(s => userToCustomer[s.UserId!.Value]).Distinct().Count(),
                Revenue = rev,
                Stock = pi?.QuantityInStock ?? 0
            };
            if (uc > 0)
            {
                row.Cost = uc * qty;
                row.CostedRevenue = rev;
                row.Profit = rev - row.Cost;
                row.Margin = rev > 0 ? row.Profit / rev * 100 : 0;
            }
            all.Add(row);
        }

        Func<InsightProductRow, decimal> metricOf = r => metric == "revenue" ? r.Revenue : metric == "profit" ? r.Profit : r.Qty;

        // ABC sınıfı: seçili ölçütün birikimli payı (A+ ilk %50, A %50-75, B %75-90, C kalanı)
        var ranked = all.OrderByDescending(r => metricOf(r)).ThenByDescending(r => r.Qty).ToList();
        var total = ranked.Sum(r => Math.Max(0, metricOf(r)));
        decimal cum = 0;
        var counts = new Dictionary<string, int> { ["A+"] = 0, ["A"] = 0, ["B"] = 0, ["C"] = 0 };
        var shares = new Dictionary<string, decimal> { ["A+"] = 0, ["A"] = 0, ["B"] = 0, ["C"] = 0 };
        foreach (var r in ranked)
        {
            var before = total > 0 ? cum / total : 1m;
            var cls = before < 0.5m ? "A+" : before < 0.75m ? "A" : before < 0.9m ? "B" : "C";
            r.AbcClass = cls;
            counts[cls]++;
            shares[cls] += Math.Max(0, metricOf(r));
            cum += Math.Max(0, metricOf(r));
        }
        foreach (var k in shares.Keys.ToList())
            shares[k] = total > 0 ? Math.Round(shares[k] / total * 100, 0) : 0;

        IEnumerable<InsightProductRow> view = ranked;
        if (abc != "") view = view.Where(r => r.AbcClass == abc);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim().ToLowerInvariant();
            var tc = t.Replace(" ", "").Replace("-", "");
            view = view.Where(r => r.Name.ToLowerInvariant().Contains(t)
                                   || r.Brand.ToLowerInvariant().Contains(t)
                                   || r.Code.ToLowerInvariant().Replace(" ", "").Replace("-", "").Contains(tc));
        }
        var list = dir == "asc"
            ? view.OrderBy(r => metricOf(r)).ThenBy(r => r.Qty).ToList()
            : view.ToList();

        var unsold = await _context.Products.CountAsync(p => !p.IsDeleted && p.ProductKey != null && !keys.Contains(p.ProductKey) && (p.QuantityInStock ?? 0) > 0);

        var vm = new TopSellersViewModel
        {
            Period = period,
            Metric = metric,
            Direction = dir,
            AbcFilter = abc,
            Query = q,
            Limit = limit,
            TotalQty = all.Sum(r => r.Qty),
            TotalRevenue = all.Sum(r => r.Revenue),
            SoldProducts = all.Count,
            UnsoldProducts = unsold,
            OrderCount = sales.Select(s => s.OrderId).Distinct().Count(),
            ClassCounts = counts,
            ClassShares = shares,
            FilteredCount = list.Count,
            Rows = withOem ? list : list.Take(limit).ToList()
        };

        if (withOem && vm.Rows.Count > 0)
        {
            var rowKeys = vm.Rows.Select(r => r.Key).ToList();
            var oems = await _context.Oemnumbers
                .Where(o => o.ProductKey != null && o.OemNumber != null && rowKeys.Contains(o.ProductKey))
                .Select(o => new { o.ProductKey, o.OemNumber })
                .ToListAsync();
            var oemMap = oems.GroupBy(o => o.ProductKey!)
                .ToDictionary(g => g.Key, g => string.Join("; ", g.Select(x => x.OemNumber!.Trim()).Where(x => x != "").Distinct().Take(12)));
            foreach (var r in vm.Rows)
                r.OemNumbers = oemMap.TryGetValue(r.Key, out var s) ? s : "";
        }
        return vm;
    }

    [HttpGet("EnCokSatanlar")]
    public async Task<IActionResult> TopSellers(string period = "90", string metric = "qty", string dir = "desc", string abc = "", string? q = null, int limit = 25)
    {
        var vm = await BuildTopSellersAsync(period, metric, dir, abc, q, limit, false);
        return View("TopSellers", vm);
    }

    private static string Csv(string? v)
    {
        v ??= "";
        if (v.Contains(';') || v.Contains('"') || v.Contains('\n') || v.Contains('\r'))
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        return v;
    }

    private FileContentResult CsvFile(string fileName, IEnumerable<string[]> rows)
    {
        var sb = new StringBuilder();
        foreach (var r in rows) sb.AppendLine(string.Join(";", r.Select(Csv)));
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    /// <summary>share=true: fiyat, maliyet, kâr ve müşteri bilgisi OLMADAN; sıra, sınıf, marka, ürün kodu, OEM numaraları.</summary>
    [HttpGet("EnCokSatanlar/Disa")]
    public async Task<IActionResult> TopSellersExport(string period = "90", string metric = "qty", string dir = "desc", string abc = "", string? q = null, bool share = false)
    {
        var vm = await BuildTopSellersAsync(period, metric, share ? "desc" : dir, abc, q, 5000, true);
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        var rows = new List<string[]>();
        if (share)
        {
            rows.Add(new[] { "Sıra", "Sınıf", "Marka", "Ürün kodu", "OEM numaraları", "Ürün açıklaması" });
            var i = 1;
            foreach (var r in vm.Rows)
                rows.Add(new[] { (i++).ToString(), r.AbcClass, r.Brand, r.Code, r.OemNumbers, r.Name });
            return CsvFile("en-cok-satan-oem-listesi.csv", rows);
        }
        rows.Add(new[] { "Sıra", "Sınıf", "Marka", "Ürün kodu", "Ürün açıklaması", "Satılan adet", "Sipariş", "Müşteri", "Ciro (KDV hariç, TL)", "Brüt kâr (TL)", "Brüt kâr marjı (%)", "Stok" });
        var n = 1;
        foreach (var r in vm.Rows)
            rows.Add(new[]
            {
                (n++).ToString(), r.AbcClass, r.Brand, r.Code, r.Name, r.Qty.ToString(), r.OrderCount.ToString(), r.CustomerCount.ToString(),
                r.Revenue.ToString("0.00", tr), r.Margin.HasValue ? r.Profit.ToString("0.00", tr) : "",
                r.Margin.HasValue ? r.Margin.Value.ToString("0.0", tr) : "", r.Stock.ToString()
            });
        return CsvFile("en-cok-satanlar.csv", rows);
    }

    // ------------------------------------------------------------------
    // 3) OEM top liste (firmaların en çok aradığı OEM numaraları)
    // ------------------------------------------------------------------

    private static string NormOem(string? s) =>
        (s ?? "").Replace(" ", "").Replace("-", "").ToUpperInvariant();

    private async Task<OemTopViewModel> BuildOemTopAsync(string period, string status, string dir, string? q, int limit)
    {
        if (period != "7" && period != "30" && period != "90" && period != "tum") period = "tum";
        if (status != "var" && status != "yok") status = "";
        if (dir != "asc") dir = "desc";
        if (limit < 25) limit = 25;
        if (limit > 5000) limit = 5000;

        var query = _context.OemSearchHistories.AsQueryable();
        var start = PeriodStart(period);
        if (start.HasValue)
        {
            var startUtc = DateTime.SpecifyKind(start.Value, DateTimeKind.Utc);
            query = query.Where(h => h.SearchDate >= startUtc);
        }

        var raw = await query
            .Select(h => new
            {
                h.OemNumber,
                h.IsFound,
                h.ResultCount,
                h.SearchDate,
                h.UserId,
                Company = h.User != null && h.User.Customer != null ? h.User.Customer.CompanyName : null
            })
            .ToListAsync();

        var groups = new List<InsightOemRow>();
        foreach (var g in raw.GroupBy(h => NormOem(h.OemNumber)).Where(g => g.Key != ""))
        {
            var latest = g.OrderByDescending(h => h.SearchDate).First();
            var byCompany = g.GroupBy(h => h.Company ?? (h.UserId.HasValue ? "Kullanıcı #" + h.UserId : "Giriş yapmamış"))
                             .Select(x => new { Name = x.Key, Count = x.Count() })
                             .OrderByDescending(x => x.Count)
                             .ToList();
            groups.Add(new InsightOemRow
            {
                Oem = latest.OemNumber,
                SearchCount = g.Count(),
                CompanyCount = byCompany.Count,
                TopCompany = byCompany[0].Name,
                TopCompanyCount = byCompany[0].Count,
                LastSearch = latest.SearchDate,
                IsFound = latest.IsFound,
                ResultCount = latest.ResultCount
            });
        }

        var companies = raw
            .GroupBy(h => h.Company ?? (h.UserId.HasValue ? "Kullanıcı #" + h.UserId : "Giriş yapmamış"))
            .Select(g => new InsightCompanyRow
            {
                Name = g.Key,
                SearchCount = g.Count(),
                OemCount = g.Select(h => NormOem(h.OemNumber)).Distinct().Count()
            })
            .OrderByDescending(c => c.SearchCount)
            .ToList();

        IEnumerable<InsightOemRow> view = groups;
        if (status == "var") view = view.Where(r => r.IsFound);
        if (status == "yok") view = view.Where(r => !r.IsFound);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = NormOem(q);
            view = view.Where(r => NormOem(r.Oem).Contains(t));
        }
        var list = dir == "asc"
            ? view.OrderBy(r => r.SearchCount).ThenBy(r => r.LastSearch).ToList()
            : view.OrderByDescending(r => r.SearchCount).ThenByDescending(r => r.LastSearch).ToList();

        return new OemTopViewModel
        {
            Period = period,
            Status = status,
            Direction = dir,
            Query = q,
            Limit = limit,
            TotalSearches = raw.Count,
            DistinctOems = groups.Count,
            FoundOems = groups.Count(r => r.IsFound),
            MissingOems = groups.Count(r => !r.IsFound),
            CompanyCount = companies.Count,
            FilteredCount = list.Count,
            Rows = list.Take(limit).ToList(),
            Companies = companies.Take(8).ToList()
        };
    }

    [HttpGet("OemTopListe")]
    public async Task<IActionResult> OemTop(string period = "tum", string status = "", string dir = "desc", string? q = null, int limit = 25)
    {
        var vm = await BuildOemTopAsync(period, status, dir, q, limit);
        return View("OemTop", vm);
    }

    [HttpGet("OemTopListe/Disa")]
    public async Task<IActionResult> OemTopExport(string period = "tum", string status = "", string dir = "desc", string? q = null)
    {
        var vm = await BuildOemTopAsync(period, status, dir, q, 5000);
        var rows = new List<string[]>
        {
            new[] { "Sıra", "OEM numarası", "Arama sayısı", "Arayan firma sayısı", "En çok arayan firma", "Firma arama sayısı", "Son arama", "Katalog durumu" }
        };
        var i = 1;
        foreach (var r in vm.Rows)
            rows.Add(new[]
            {
                (i++).ToString(), r.Oem, r.SearchCount.ToString(), r.CompanyCount.ToString(), r.TopCompany, r.TopCompanyCount.ToString(),
                r.LastSearch.ToLocalTime().ToString("dd.MM.yyyy HH:mm"), r.IsFound ? "Katalogda var (" + r.ResultCount + " ürün)" : "Katalogda yok"
            });
        return CsvFile("oem-top-liste.csv", rows);
    }
}
