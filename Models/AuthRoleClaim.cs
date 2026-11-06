using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class AuthRoleClaim
{
    public int Id { get; set; }

    public int RoleId { get; set; }

    public string? ClaimType { get; set; }

    public string? ClaimValue { get; set; }

    public virtual AuthRole Role { get; set; } = null!;
}
