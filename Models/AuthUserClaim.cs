using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class AuthUserClaim
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public string? ClaimType { get; set; }

    public string? ClaimValue { get; set; }

    public virtual AuthUser User { get; set; } = null!;
}
