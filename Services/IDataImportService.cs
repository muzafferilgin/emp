using System.Collections.Generic;
using System.Threading.Tasks;

namespace EMP.Services;

public interface IDataImportService
{
    Task<ImportResult> ImportCategoriesAsync();
    Task<ImportResult> ImportBrandsAsync();
    Task<ImportResult> ImportVehiclesAsync();
    Task<ImportResult> ImportSuppliersAsync();
    Task<ImportResult> DownloadManufacturerLogosAsync();
    Task<ImportResult> DownloadSupplierLogosAsync(string supplierUrl);
    Task<ImportResult> ImportProductsAsync();
}

public class ImportResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int ProcessedCount { get; set; }
    public int InsertedCount { get; set; }
    public int UpdatedCount { get; set; }
}
