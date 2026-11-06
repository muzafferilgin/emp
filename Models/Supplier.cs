using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("Suppliers", Schema = "dbo")]
public partial class Supplier
{
    [Key]
    [Column("supplierid")]
    public int SupplierId { get; set; }

    [Column("userid")]
    public int? UserId { get; set; }

    [Column("suppliername")]
    public string SupplierName { get; set; } = null!;

    [Column("contact_email")]
    public string? ContactEmail { get; set; }

    [Column("phone")]
    public string? Phone { get; set; }

    [Column("tax_number")]
    public string? TaxNumber { get; set; }

    [Column("supplier_logo_url")]
    public string? SupplierLogoUrl { get; set; }

    [Column("preferred_currency")]
    public string? PreferredCurrency { get; set; }

    public virtual ICollection<Inventory> Inventories { get; set; } = new List<Inventory>();

    public virtual ICollection<PurchaseOrder> PurchaseOrders { get; set; } = new List<PurchaseOrder>();

    public virtual ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    public virtual ICollection<SupplierManufacturer> SupplierManufacturers { get; set; } = new List<SupplierManufacturer>();

    public virtual User? User { get; set; }
}
