using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ProductReview
{
    public int ReviewId { get; set; }

    public string? ProductKey { get; set; }

    public int? UserId { get; set; }

    public int? OrderId { get; set; }

    public byte? Rating { get; set; }

    public string? Title { get; set; }

    public string? Comment { get; set; }

    public DateTime? ReviewDate { get; set; }

    public bool? IsApproved { get; set; }

    public int? HelpfulCount { get; set; }

    public virtual Order? Order { get; set; }

    public virtual Product? Product { get; set; }

    public virtual User? User { get; set; }
}
