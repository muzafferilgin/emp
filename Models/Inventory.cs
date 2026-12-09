using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Inventory
{
    public int InventoryId { get; set; }

    public string? ProductKey { get; set; }

    public int? SupplierId { get; set; }

    public int? StockQuantity { get; set; }

    public int? ReorderLevel { get; set; }

    public string? Location { get; set; }

    public decimal? CostPrice { get; set; }

    public string? CostCurrency { get; set; }

    public int? ManufacturerId { get; set; }

    public int? WarehouseId { get; set; }

    public int? ShelfId { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_item_code")]
    public string? ErpItemCode { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_last_synced_at")]
    public DateTime? ErpLastSyncedAt { get; set; }

    public virtual Manufacturer? Manufacturer { get; set; }

    public virtual Product? Product { get; set; }

    public virtual Supplier? Supplier { get; set; }

    public virtual SupplierWarehouse? Warehouse { get; set; }

    public virtual SupplierWarehouseShelf? Shelf { get; set; }
}
