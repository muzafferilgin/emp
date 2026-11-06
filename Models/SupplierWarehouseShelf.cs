using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("SupplierWarehouseShelves", Schema = "dbo")]
public partial class SupplierWarehouseShelf
{
    [Key]
    [Column("shelfid")]
    public int ShelfId { get; set; }

    [Required]
    [StringLength(150)]
    [Column("shelfname")]
    public string ShelfName { get; set; } = null!;

    [Column("warehouseid")]
    public int WarehouseId { get; set; }

    [Column("priority1")]
    public int Priority1 { get; set; } = 1;

    [Column("priority2")]
    public int Priority2 { get; set; } = 1;

    [Column("isclosedtoreservation")]
    public bool IsClosedToReservation { get; set; } = false;

    [Column("isactive")]
    public bool IsActive { get; set; } = true;

    [Column("createdat")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [ForeignKey("WarehouseId")]
    public virtual SupplierWarehouse Warehouse { get; set; } = null!;
}
