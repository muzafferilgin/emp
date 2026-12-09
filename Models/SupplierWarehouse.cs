using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("SupplierWarehouses", Schema = "dbo")]
public partial class SupplierWarehouse
{
    [Key]
    [Column("warehouseid")]
    public int WarehouseId { get; set; }

    [Required]
    [StringLength(150)]
    [Column("warehousename")]
    public string WarehouseName { get; set; } = null!;

    [Column("priority")]
    public int? Priority { get; set; }

    [Column("isactive")]
    public bool IsActive { get; set; } = true;

    [StringLength(100)]
    [Column("accountingcode")]
    public string? AccountingCode { get; set; }

    [Column("supplierid")]
    public int? SupplierId { get; set; }

    [Column("customerid")]
    public int? CustomerId { get; set; }

    [Column("createdat")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [StringLength(50)]
    [Column("erp_warehouse_code")]
    public string? ErpWarehouseCode { get; set; }

    [ForeignKey("SupplierId")]
    public virtual Supplier? Supplier { get; set; }

    [ForeignKey("CustomerId")]
    public virtual Customer? Customer { get; set; }

    public virtual ICollection<SupplierWarehouseShelf> Shelves { get; set; } = new List<SupplierWarehouseShelf>();
}
