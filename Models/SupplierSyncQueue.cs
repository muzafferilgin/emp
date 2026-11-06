using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("SupplierSyncQueue")]
public class SupplierSyncQueue
{
    [Key]
    public int QueueId { get; set; }

    [Required]
    [StringLength(255)]
    public string BrandName { get; set; } = null!;

    [Required]
    [StringLength(255)]
    public string PartNumber { get; set; } = null!;

    public bool IsSynced { get; set; } = false;

    public DateTime? SyncedAt { get; set; }

    public string? ErrorMessage { get; set; }
}
