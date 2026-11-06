using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class AuthUserLogin
{
    public string LoginProvider { get; set; } = null!;

    public string ProviderKey { get; set; } = null!;

    public string? ProviderDisplayName { get; set; }

    public int UserId { get; set; }

    public virtual AuthUser User { get; set; } = null!;
}
