using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class FastSalesViewModel
{
    public int? CustomerId { get; set; }
    public string PaymentMethod { get; set; } = "Nakit"; // Nakit, Cari, KrediKartı
    public int? CashDeskId { get; set; }
    public string? Notes { get; set; }
    
    public List<FastSalesItem> Items { get; set; } = new();

    // Lookups
    public List<Customer>? Customers { get; set; }
    public List<CashDesk>? CashDesks { get; set; }
}

public class FastSalesItem
{
    public string? ProductKey { get; set; }
    public string ProductNumber { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxRate { get; set; }
}
