using System.Security.Claims;
using System.Threading.Tasks;
using EMP.Models;

namespace EMP.Services;

public interface IPermissionService
{
    Task<bool> HasPermissionAsync(ClaimsPrincipal user, string entityName, PermissionAction action);
}
