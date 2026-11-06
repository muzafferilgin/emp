namespace EMP.Models;

public class DashboardViewModel
{
    public int TotalProducts { get; set; }
    public int TotalManufacturers { get; set; }
    public int TotalCustomers { get; set; }
    public int TotalOrders { get; set; }
    public int PendingOrders { get; set; }
    public decimal TotalSales { get; set; }
    
    // Financial Insights
    public decimal TodaySales { get; set; }
    public decimal ThisMonthSales { get; set; }
    public decimal TotalCashBalance { get; set; }
    public int LowStockAlerts { get; set; }
    
    // User profile info for display
    public string? AdminName { get; set; }
}
