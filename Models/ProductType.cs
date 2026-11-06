using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace EMP.Models;

public partial class ProductType
{
    [Key]
    public int ProTypeId { get; set; }

    [Required]
    [StringLength(255)]
    public string ProTypeName { get; set; } = null!;

    [StringLength(50)]
    public string? VehicleTypes { get; set; }

    public string? CategoryIds { get; set; }

    public int? ExternalTypeId { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; } = 0;

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
