using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("OemSearchHistory", Schema = "dbo")]
public class OemSearchHistory
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string OemNumber { get; set; } = null!;

    public string? Query { get; set; }

    public int ResultCount { get; set; }

    public bool IsFound { get; set; }

    public DateTime SearchDate { get; set; } = DateTime.UtcNow;

    public int? UserId { get; set; }
    
    [ForeignKey("UserId")]
    public virtual User? User { get; set; }

    [MaxLength(100)]
    public string? TenantId { get; set; }
}
