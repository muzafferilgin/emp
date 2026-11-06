using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;

namespace EMP.Services;

public class PermissionService : IPermissionService
{
    private readonly ApplicationDbContext _context;

    public PermissionService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> HasPermissionAsync(ClaimsPrincipal user, string entityName, PermissionAction action)
    {
        if (user == null || user.Identity == null || !user.Identity.IsAuthenticated)
        {
            return false;
        }

        // SuperAdmin has full bypass for all CRUD actions
        if (user.IsInRole("SuperAdmin"))
        {
            return true;
        }

        // Extract the user's role names from claims
        var roles = user.Claims
            .Where(c => c.Type == ClaimTypes.Role)
            .Select(c => c.Value)
            .ToList();

        if (!roles.Any())
        {
            return false;
        }

        // Fetch dynamic CRUD permissions assigned to the user's roles
        var permissions = await _context.RoleEntityPermissions
            .Include(p => p.Role)
            .Where(p => p.EntityName == entityName && roles.Contains(p.Role.RoleName))
            .ToListAsync();

        if (!permissions.Any())
        {
            return false;
        }

        // If any of the user's roles has permission, grant access (OR gate)
        foreach (var perm in permissions)
        {
            bool hasIt = action switch
            {
                PermissionAction.Create => perm.CanCreate,
                PermissionAction.Read => perm.CanRead,
                PermissionAction.Update => perm.CanUpdate,
                PermissionAction.Delete => perm.CanDelete,
                _ => false
            };

            if (hasIt)
            {
                return true;
            }
        }

        return false;
    }
}
