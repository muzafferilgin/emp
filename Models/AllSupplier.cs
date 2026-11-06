using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("AllSuppliers")]
public class AllSupplier
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int SupplierId { get; set; }

    [Required]
    [StringLength(255)]
    public string SupplierName { get; set; } = null!;

    [StringLength(255)]
    public string? SupplierMatchCode { get; set; }

    [StringLength(255)]
    public string? SupplierLogoName { get; set; }

    [StringLength(500)]
    public string? S3Image { get; set; }

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    public bool IsPopular { get; set; } = false;

    [Column("IsInTdc")]
    public bool IsInTdc { get; set; } = true;
    
    [Column("CreatedAt")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [StringLength(500)]
    public string? Street { get; set; }

    [StringLength(150)]
    public string? City { get; set; }

    [StringLength(50)]
    public string? PostalCode { get; set; }

    [StringLength(100)]
    public string? Phone { get; set; }

    [StringLength(150)]
    public string? Email { get; set; }

    [StringLength(255)]
    public string? Website { get; set; }

}
