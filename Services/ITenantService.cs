using EMP.Models;

namespace EMP.Services;

public interface ITenantService
{
    Tenant? GetCurrentTenant();
    void SetCurrentTenant(Tenant tenant);
    Tenant? GetTenantByHost(string host);
    Tenant? GetTenantById(string tenantId);
}
