using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("StockMovements", Schema = "dbo")]
public partial class StockMovement
{
    [Key]
    [Column("movementid")]
    public int MovementId { get; set; }

    [Column("product_key")]
    public string? ProductKey { get; set; }

    [Column("supplierid")]
    public int? SupplierId { get; set; }

    [Column("customerid")]
    public int? CustomerId { get; set; }

    [Column("paymentmethod")]
    public string? PaymentMethod { get; set; } // "Cari", "Nakit"

    [Column("movement_type")]
    public string? MovementType { get; set; }

    [Column("quantity")]
    public int? Quantity { get; set; }

    [Column("unit_cost")]
    public decimal? UnitCost { get; set; }

    [Column("currency")]
    public string? Currency { get; set; }

    [Column("exchange_rate")]
    public decimal? ExchangeRate { get; set; }

    [Column("previous_stock")]
    public int? PreviousStock { get; set; }

    [Column("new_stock")]
    public int? NewStock { get; set; }

    [Column("movement_date")]
    public DateTime? MovementDate { get; set; }

    [Column("related_orderid")]
    public int? RelatedOrderId { get; set; }

    [Column("notes")]
    public string? Notes { get; set; }

    [Column("warehouseid")]
    public int? WarehouseId { get; set; }

    [Column("shelfid")]
    public int? ShelfId { get; set; }

    public virtual Product? Product { get; set; }

    public virtual Order? RelatedOrder { get; set; }

    public virtual Supplier? Supplier { get; set; }

    [ForeignKey("WarehouseId")]
    public virtual SupplierWarehouse? Warehouse { get; set; }

    [ForeignKey("ShelfId")]
    public virtual SupplierWarehouseShelf? Shelf { get; set; }
}
