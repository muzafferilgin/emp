using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class AuthUserToken
{
    public int UserId { get; set; }

    public string LoginProvider { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Value { get; set; }

    public virtual AuthUser User { get; set; } = null!;
}
