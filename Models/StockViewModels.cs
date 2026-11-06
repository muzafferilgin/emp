using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public class CreateStockMovementViewModel
{
    [Required]
    public string? ProductKey { get; set; }

    [Required]
    public string MovementType { get; set; } = "Giriş"; // Giriş, Çıkış, İade

    [Required]
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Required]
    public decimal UnitCost { get; set; }

    public string Currency { get; set; } = "TRY";

    public int? SupplierId { get; set; }
    public int? CustomerId { get; set; }

    [Required]
    public string PaymentMethod { get; set; } = "Cari"; // Cari, Nakit

    public int? CashDeskId { get; set; } // Eğer Nakit ise hangi kasa?

    public int? WarehouseId { get; set; }
    public int? ShelfId { get; set; }

    public string? Notes { get; set; }

    // Lookups
    public List<Product>? Products { get; set; }
    public List<Supplier>? Suppliers { get; set; }
    public List<Customer>? Customers { get; set; }
    public List<CashDesk>? CashDesks { get; set; }
    public List<SupplierWarehouse>? Warehouses { get; set; }
    public List<SupplierWarehouseShelf>? Shelves { get; set; }
}
