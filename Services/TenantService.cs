using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Npgsql;
using EMP.Models;

namespace EMP.Services;

public class TenantService : ITenantService
{
    private readonly List<Tenant> _tenants = new();
    private Tenant? _currentTenant;

    public TenantService(IConfiguration configuration)
    {
        var connStr = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrEmpty(connStr))
        {
            try
            {
                using var conn = new NpgsqlConnection(connStr);
                conn.Open();
                using var cmd = new NpgsqlCommand("SELECT \"TenantId\", \"Name\", \"Host\", \"ConnectionString\", \"SchemaName\", \"IsActive\", \"CreatedAt\" FROM dbo.\"OurCustomers\" WHERE \"IsActive\" = true", conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    _tenants.Add(new Tenant
                    {
                        TenantId = reader.GetString(0),
                        Name = reader.GetString(1),
                        Host = reader.GetString(2),
                        ConnectionString = reader.IsDBNull(3) ? null : reader.GetString(3),
                        SchemaName = reader.IsDBNull(4) ? null : reader.GetString(4),
                        IsActive = reader.GetBoolean(5),
                        CreatedAt = reader.GetDateTime(6)
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading tenants from DB: {ex.Message}");
            }
        }

        // Fallback default tenant if none configured
        if (_tenants.Count == 0)
        {
            _tenants.Add(new Tenant
            {
                TenantId = "master",
                Name = "Master / Default",
                Host = "*",
                SchemaName = "dbo",
                IsActive = true
            });
        }
    }

    public Tenant? GetCurrentTenant()
    {
        return _currentTenant;
    }

    public void SetCurrentTenant(Tenant tenant)
    {
        _currentTenant = tenant;
    }

    public Tenant? GetTenantByHost(string host)
    {
        if (string.IsNullOrEmpty(host)) return null;

        var cleanHost = host.Split(':')[0].ToLower().Trim();

        // 1. Exact domain match (ignoring port)
        var tenant = _tenants.FirstOrDefault(t => t.IsActive && t.Host.Split(':')[0].ToLower().Trim() == cleanHost);
        if (tenant != null) return tenant;

        // 2. Wildcard match/fallback
        tenant = _tenants.FirstOrDefault(t => t.IsActive && (t.Host == "*" || string.IsNullOrEmpty(t.Host)));
        return tenant;
    }

    public Tenant? GetTenantById(string tenantId)
    {
        if (string.IsNullOrEmpty(tenantId)) return null;
        var cleanId = tenantId.Trim().ToLower();
        return _tenants.FirstOrDefault(t => t.IsActive && t.TenantId.ToLower() == cleanId);
    }
}
