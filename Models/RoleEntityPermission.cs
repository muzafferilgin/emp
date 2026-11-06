using System;

namespace EMP.Models;

public enum PermissionAction
{
    Create,
    Read,
    Update,
    Delete
}

public class RoleEntityPermission
{
    public int Id { get; set; }
    
    public int RoleId { get; set; }
    
    public string EntityName { get; set; } = null!;
    
    public bool CanCreate { get; set; }
    
    public bool CanRead { get; set; }
    
    public bool CanUpdate { get; set; }
    
    public bool CanDelete { get; set; }
    
    public virtual AuthRole Role { get; set; } = null!;
}
