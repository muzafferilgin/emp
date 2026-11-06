using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("GlobalCloneMappings", Schema = "dbo")]
public class GlobalCloneMapping
{
    [Key]
    public int MappingId { get; set; }

    [Required]
    [MaxLength(100)]
    public string LocalBrand { get; set; } = null!;

    [Required]
    [MaxLength(100)]
    public string LocalPartNumber { get; set; } = null!;

    [Required]
    [MaxLength(150)]
    public string MasterProductKey { get; set; } = null!;

    public DateTime MappedAt { get; set; } = DateTime.UtcNow;
}
