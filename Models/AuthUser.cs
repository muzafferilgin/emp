using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class AuthUser
{
    public int Id { get; set; }

    public string? UserName { get; set; }

    public string? NormalizedUserName { get; set; }

    public string? Email { get; set; }

    public string? NormalizedEmail { get; set; }

    public bool EmailConfirmed { get; set; }

    public string? PasswordHash { get; set; }

    public string? SecurityStamp { get; set; }

    public string? ConcurrencyStamp { get; set; }

    public string? PhoneNumber { get; set; }

    public bool PhoneNumberConfirmed { get; set; }

    public bool TwoFactorEnabled { get; set; }

    public DateTimeOffset? LockoutEnd { get; set; }

    public bool LockoutEnabled { get; set; }

    public int AccessFailedCount { get; set; }

    public virtual ICollection<AuthUserClaim> AuthUserClaims { get; set; } = new List<AuthUserClaim>();

    public virtual ICollection<AuthUserLogin> AuthUserLogins { get; set; } = new List<AuthUserLogin>();

    public virtual ICollection<AuthUserToken> AuthUserTokens { get; set; } = new List<AuthUserToken>();

    public virtual ICollection<User> Users { get; set; } = new List<User>();

    public virtual ICollection<AuthRole> Roles { get; set; } = new List<AuthRole>();
}
