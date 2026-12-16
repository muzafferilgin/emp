namespace EMP.Models;

// Yönetim paneli / En çok satanlar / OEM top liste ekranları için görünüm modelleri.
// Yalnızca okuma amaçlıdır; veritabanı şemasına dokunmaz.

public class InsightBrandRow
{
    public string Name { get; set; } = "";
    public int Qty { get; set; }
    public decimal Revenue { get; set; }
    public decimal Cost { get; set; }
    public decimal Profit { get; set; }
    public decimal Margin { get; set; }
}

public class InsightProductRow
{
    public string Key { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Brand { get; set; } = "";
    public int Qty { get; set; }
    public int OrderCount { get; set; }
    public int CustomerCount { get; set; }
    public decimal Revenue { get; set; }
    public decimal Cost { get; set; }
    public decimal CostedRevenue { get; set; }
    public decimal Profit { get; set; }
    public decimal? Margin { get; set; }
    public int Stock { get; set; }
    public string AbcClass { get; set; } = "C";
    public string OemNumbers { get; set; } = "";
}

public class InsightCustomerRow
{
    public int CustomerId { get; set; }
    public string Name { get; set; } = "";
    public int Orders { get; set; }
    public decimal Revenue { get; set; }
    public decimal Profit { get; set; }
    public decimal? Margin { get; set; }
    public decimal Balance { get; set; }
}

public class InsightsDashboardViewModel
{
    public string Period { get; set; } = "30";
    public string PeriodLabel { get; set; } = "Son 30 gün";
    public string CostBasis { get; set; } = "avg";

    public decimal Revenue { get; set; }
    public decimal Cost { get; set; }
    public decimal Profit { get; set; }
    public decimal Margin { get; set; }
    public bool HasPrev { get; set; }
    public decimal PrevRevenue { get; set; }
    public decimal PrevProfit { get; set; }
    public decimal PrevMargin { get; set; }
    public int OrderCount { get; set; }
    public int UncostedLines { get; set; }

    public decimal Collected { get; set; }
    public decimal Receivable { get; set; }

    public decimal StockCostValue { get; set; }
    public decimal StockAvgValue { get; set; }
    public decimal StockLastValue { get; set; }
    public decimal StockSaleValue { get; set; }
    public int StockQty { get; set; }
    public int StockProducts { get; set; }
    public int LowStock { get; set; }
    public int OutOfStock { get; set; }
    public int MissingCostProducts { get; set; }
    public decimal DeadStockCost { get; set; }
    public int DeadStockProducts { get; set; }

    public int PendingOrders { get; set; }
    public decimal PendingOrderAmount { get; set; }
    public int CancelledOrders { get; set; }
    public Dictionary<string, int> StatusCounts { get; set; } = new();

    public List<string> TrendLabels { get; set; } = new();
    public List<decimal> TrendRevenue { get; set; } = new();
    public List<decimal> TrendProfit { get; set; } = new();

    public List<InsightBrandRow> Brands { get; set; } = new();
    public List<InsightProductRow> TopProducts { get; set; } = new();
    public List<InsightProductRow> LowMarginProducts { get; set; } = new();
    public List<InsightCustomerRow> Customers { get; set; } = new();
}

public class TopSellersViewModel
{
    public string Period { get; set; } = "90";
    public string Metric { get; set; } = "qty";   // qty | revenue | profit
    public string Direction { get; set; } = "desc"; // desc | asc
    public string AbcFilter { get; set; } = "";   // "" | A+ | A | B | C
    public string? Query { get; set; }
    public int Limit { get; set; } = 25;

    public int TotalQty { get; set; }
    public decimal TotalRevenue { get; set; }
    public int SoldProducts { get; set; }
    public int UnsoldProducts { get; set; }
    public int OrderCount { get; set; }

    public Dictionary<string, int> ClassCounts { get; set; } = new();
    public Dictionary<string, decimal> ClassShares { get; set; } = new();

    public int FilteredCount { get; set; }
    public List<InsightProductRow> Rows { get; set; } = new();
}

public class InsightOemRow
{
    public string Oem { get; set; } = "";
    public int SearchCount { get; set; }
    public int CompanyCount { get; set; }
    public string TopCompany { get; set; } = "";
    public int TopCompanyCount { get; set; }
    public DateTime LastSearch { get; set; }
    public bool IsFound { get; set; }
    public int ResultCount { get; set; }
}

public class InsightCompanyRow
{
    public string Name { get; set; } = "";
    public int SearchCount { get; set; }
    public int OemCount { get; set; }
}

public class OemTopViewModel
{
    public string Period { get; set; } = "tum";
    public string Status { get; set; } = "";       // "" | var | yok
    public string Direction { get; set; } = "desc";
    public string? Query { get; set; }
    public int Limit { get; set; } = 25;

    public int TotalSearches { get; set; }
    public int DistinctOems { get; set; }
    public int FoundOems { get; set; }
    public int MissingOems { get; set; }
    public int CompanyCount { get; set; }

    public int FilteredCount { get; set; }
    public List<InsightOemRow> Rows { get; set; } = new();
    public List<InsightCompanyRow> Companies { get; set; } = new();
}
