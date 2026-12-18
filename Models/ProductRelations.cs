using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

/// <summary>
/// Üretimden kalkan / revize edilen ürün -> yerine geçen güncel ürün zinciri (TecDoc SUPERSEDED_ARTICLES karşılığı)
/// </summary>
[Table("ProductSupersessions", Schema = "dbo")]
public class ProductSupersession
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("old_product_key")]
    [MaxLength(200)]
    public string OldProductKey { get; set; } = string.Empty;

    [Column("old_product_number")]
    [MaxLength(100)]
    public string? OldProductNumber { get; set; }

    [Column("cleaned_old_number")]
    [MaxLength(100)]
    public string? CleanedOldNumber { get; set; }

    [Column("new_product_key")]
    [MaxLength(200)]
    public string NewProductKey { get; set; } = string.Empty;

    [Column("new_product_number")]
    [MaxLength(100)]
    public string? NewProductNumber { get; set; }

    [Column("reason")]
    [MaxLength(250)]
    public string? Reason { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Set / Kit içeriği — bir üst parçanın (debriyaj seti, triger seti vb.) içindeki alt parçalar (TecDoc ARTICLES_PART_LIST karşılığı)
/// </summary>
[Table("ProductComponents", Schema = "dbo")]
public class ProductComponent
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("parent_product_key")]
    [MaxLength(200)]
    public string ParentProductKey { get; set; } = string.Empty;

    [Column("component_product_key")]
    [MaxLength(200)]
    public string ComponentProductKey { get; set; } = string.Empty;

    [Column("quantity")]
    public int Quantity { get; set; } = 1;

    [Column("seq_no")]
    public int SeqNo { get; set; } = 1;

    [Column("note")]
    [MaxLength(250)]
    public string? Note { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Tamamlayıcı / Aksesuar önerisi (TecDoc ART_ACCS_LIST karşılığı — örn. disk -> balata/sensör)
/// </summary>
[Table("ProductAccessories", Schema = "dbo")]
public class ProductAccessory
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("product_key")]
    [MaxLength(200)]
    public string ProductKey { get; set; } = string.Empty;

    [Column("accessory_product_key")]
    [MaxLength(200)]
    public string AccessoryProductKey { get; set; } = string.Empty;

    [Column("note")]
    [MaxLength(250)]
    public string? Note { get; set; }

    [Column("seq_no")]
    public int SeqNo { get; set; } = 1;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
