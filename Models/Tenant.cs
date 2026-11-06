using System;

namespace EMP.Models;

public class Tenant
{
    public string TenantId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Host { get; set; } = null!; // matching domain/host (e.g. "firma-a.b2bsistemi.com")
    public string? ConnectionString { get; set; } // for remote/independent DB hosting
    public string? SchemaName { get; set; } // for multi-schema hosting in the same DB (e.g. "tenant_firma_a")
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
