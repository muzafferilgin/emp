using System.Collections.Generic;

namespace EMP.Models;

public class VehicleCompatibilityViewModel
{
    public string? ProductKey { get; set; }
    public string? ProductName { get; set; }
    public string? ProductNumber { get; set; }

    // Seçimler
    public int SelectedManufacturerId { get; set; }
    public List<int>? SelectedModelIds { get; set; }
    public List<int>? SelectedEngineIds { get; set; }

    // Mevcut Uyumluluklar
    public List<CompatibilityItemDTO> CurrentCompatibilities { get; set; } = new();

    // Seçenek Listeleri
    public List<Manufacturer>? Manufacturers { get; set; }
}

public class CompatibilityItemDTO
{
    public int CompatId { get; set; }
    public string BrandName { get; set; } = "";
    public string ModelName { get; set; } = "";
    public string EngineName { get; set; } = "";
}
