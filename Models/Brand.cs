using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Brand
{
    public int BrandId { get; set; }

    public int? BrandOldId { get; set; }

    public string BrandName { get; set; } = null!;

    public string? BrandLogoUrl { get; set; }

    public string? GroupLabel { get; set; }

    public bool IsPopular { get; set; }


    public virtual ICollection<AllImage> AllImages { get; set; } = new List<AllImage>();

    public virtual ICollection<DiscountBrand> DiscountBrands { get; set; } = new List<DiscountBrand>();

    public virtual ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();

    public virtual ICollection<Engine> Engines { get; set; } = new List<Engine>();


    public virtual ICollection<ProductVehicleCompat> ProductVehicleCompats { get; set; } = new List<ProductVehicleCompat>();

    public virtual ICollection<VehicleModel> VehicleModels { get; set; } = new List<VehicleModel>();
}
