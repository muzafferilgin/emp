using System.Collections.Generic;

namespace EMP.Models;

public class ImportLocalProductsRequest
{
    public string? TargetTenantId { get; set; }
    public bool UpdateIfExists { get; set; } = true;
    public int? DefaultWarehouseId { get; set; }
    public string? DefaultBrandName { get; set; }
    public List<ImportLocalProductItemDto> Products { get; set; } = new();
}

public class ImportLocalProductItemDto
{
    public string? ProductNumber { get; set; }
    public string? ProductName { get; set; }
    public string? BrandName { get; set; }
    public decimal? BasePrice { get; set; }
    public string? BaseCurrency { get; set; }
    public decimal? TaxRatePercent { get; set; }
    public int? QuantityInStock { get; set; }
    public string? WarehouseName { get; set; }
    public string? ShelfName { get; set; }
    public string? CategoryName { get; set; }
    public string? OenNumber { get; set; }
    public string? EanNumber { get; set; }
    public string? Description { get; set; }
    public string? CloneProductKey { get; set; }
}
