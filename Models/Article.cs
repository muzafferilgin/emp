using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Article
{
    public int ArticleId { get; set; }

    public string? ProductKey { get; set; }

    public int? GenericArticleId { get; set; }

    public string? ArticleNumber { get; set; }

    public string? ProductTitle { get; set; }

    public string? ProductSubTitle { get; set; }

    public int? InStock { get; set; }

    public int? ImageCount { get; set; }

    public int? SpecificationsCount { get; set; }

    public int? SupplierId { get; set; }

    public virtual Product? Product { get; set; }

    public virtual AllSupplier? Supplier { get; set; }
}
