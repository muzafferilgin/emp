using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("ProductCardMeta", Schema = "dbo")]
public class ProductCardMeta
{
    [Key]
    [Column("product_key")]
    [MaxLength(200)]
    public string ProductKey { get; set; } = string.Empty;

    [Column("meta_json", TypeName = "jsonb")]
    public string MetaJson { get; set; } = "{}";

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_by")]
    [MaxLength(120)]
    public string? UpdatedBy { get; set; }
}
