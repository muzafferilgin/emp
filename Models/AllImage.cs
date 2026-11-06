using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class AllImage
{
    public int ImageId { get; set; }

    public string? ProductKey { get; set; }

    public int? AllSupplierId { get; set; }

    public int? UserId { get; set; }

    public string ImageUrl { get; set; } = null!;

    public bool? IsPrimary { get; set; }

    public int? DisplayOrder { get; set; }
    
    public string? S3Url { get; set; }
    
    public string? MediaType { get; set; } // Örn: JPEG, WEBP

    public virtual AllSupplier? AllSupplier { get; set; }

    public virtual Product? Product { get; set; }

    public virtual User? User { get; set; }
}
