using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EMP.Models;

[Table("ErpProductMappings")]
public class ErpProductMapping
{
    [Key]
    [Column("mapping_id")]
    public long MappingId { get; set; }

    [Required]
    [StringLength(200)]
    [Column("product_key")]
    public string ProductKey { get; set; } = null!;

    [Required]
    [StringLength(100)]
    [Column("erp_item_code")]
    public string ErpItemCode { get; set; } = null!;

    [StringLength(100)]
    [Column("erp_barcode")]
    public string? ErpBarcode { get; set; }

    [StringLength(100)]
    [Column("erp_brand_code")]
    public string? ErpBrandCode { get; set; }

    [StringLength(30)]
    [Column("erp_unit_code")]
    public string? ErpUnitCode { get; set; } = "ADET";

    [Column("erp_vat_rate")]
    public decimal? ErpVatRate { get; set; }

    [StringLength(30)]
    [Column("erp_vat_code")]
    public string? ErpVatCode { get; set; }

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [Column("last_synced_at")]
    public DateTime? LastSyncedAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

[Table("ErpSyncLogs")]
public class ErpSyncLog
{
    [Key]
    [Column("sync_id")]
    public long SyncId { get; set; }

    [StringLength(150)]
    [Column("idempotency_key")]
    public string? IdempotencyKey { get; set; }

    [Required]
    [StringLength(10)]
    [Column("direction")]
    public string Direction { get; set; } = "IN";

    [Required]
    [StringLength(50)]
    [Column("entity_type")]
    public string EntityType { get; set; } = null!;

    [StringLength(120)]
    [Column("entity_id")]
    public string? EntityId { get; set; }

    [StringLength(120)]
    [Column("erp_ref_id")]
    public string? ErpRefId { get; set; }

    [Required]
    [StringLength(30)]
    [Column("status")]
    public string Status { get; set; } = "Pending";

    [Column("retry_count")]
    public int RetryCount { get; set; } = 0;

    [StringLength(64)]
    [Column("payload_hash")]
    public string? PayloadHash { get; set; }

    [Column("error_message")]
    public string? ErrorMessage { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [Column("processed_at")]
    public DateTime? ProcessedAt { get; set; }
}

[Table("ErpIntegrationConfigs")]
public class ErpIntegrationConfig
{
    [Key]
    [Column("config_id")]
    public int ConfigId { get; set; }

    [Required]
    [StringLength(50)]
    [Column("erp_type")]
    public string ErpType { get; set; } = "Custom";

    [StringLength(128)]
    [Column("api_key_hash")]
    public string? ApiKeyHash { get; set; }

    [StringLength(256)]
    [Column("hmac_secret_enc")]
    public string? HmacSecretEnc { get; set; }

    [Column("allowed_ips")]
    public string? AllowedIps { get; set; }

    [StringLength(500)]
    [Column("webhook_url")]
    public string? WebhookUrl { get; set; }

    [Required]
    [StringLength(20)]
    [Column("source_of_truth_price")]
    public string SourceOfTruthPrice { get; set; } = "ERP";

    [Required]
    [StringLength(20)]
    [Column("source_of_truth_stock")]
    public string SourceOfTruthStock { get; set; } = "ERP";

    [Required]
    [StringLength(20)]
    [Column("vat_rounding_mode")]
    public string VatRoundingMode { get; set; } = "PerLine";

    [Required]
    [StringLength(50)]
    [Column("backorder_erp_status")]
    public string BackorderErpStatus { get; set; } = "PENDING_APPROVAL";

    [Column("is_active")]
    public bool IsActive { get; set; } = false;

    [Column("last_heartbeat_at")]
    public DateTime? LastHeartbeatAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
