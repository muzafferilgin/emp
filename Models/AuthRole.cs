using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class AuthRole
{
    public int Id { get; set; }

    public string? RoleName { get; set; }

    public string? NormalizedRoleName { get; set; }

    public string? ConcurrencyStamp { get; set; }

    public virtual ICollection<AuthRoleClaim> AuthRoleClaims { get; set; } = new List<AuthRoleClaim>();

    public virtual ICollection<AuthUser> Users { get; set; } = new List<AuthUser>();
}
