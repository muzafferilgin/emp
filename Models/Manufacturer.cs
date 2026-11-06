using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Manufacturer
{
    public int ManufacturerId { get; set; }

    public int? ManufacturerOldId { get; set; }

    public string CompanyName { get; set; } = null!;

    public string? LogoPath { get; set; }

    public bool IsPopular { get; set; } = false;

    public string? ShortName { get; set; }

    public string? VehicleTypeIds { get; set; }

    public string? TaxNumber { get; set; }

    public string? TaxOffice { get; set; }

    public string? Website { get; set; }

    public string? Email { get; set; }

    public string? Telephone { get; set; }

    public string? Fax { get; set; }

    public string? Country { get; set; }

    public string? City { get; set; }

    public string? District { get; set; }

    public string? Street { get; set; }

    public string? Address { get; set; }

    public string? PostalCode { get; set; }

    public bool? IsApproved { get; set; }

    public DateTime? ApprovalDate { get; set; }

    public bool? IsActive { get; set; }

    public bool IsDeleted { get; set; } = false;

    public bool? ModelsSynced { get; set; }

    public bool IsInTdc { get; set; } = true;

    public DateTime? CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual ICollection<Inventory> Inventories { get; set; } = new List<Inventory>();

    public virtual ICollection<ManufacturerCategory> ManufacturerCategories { get; set; } = new List<ManufacturerCategory>();

    public virtual ICollection<ManufacturerContact> ManufacturerContacts { get; set; } = new List<ManufacturerContact>();

    public virtual ICollection<ManufacturerDocument> ManufacturerDocuments { get; set; } = new List<ManufacturerDocument>();

    public virtual ICollection<ManufacturerRating> ManufacturerRatings { get; set; } = new List<ManufacturerRating>();

    public virtual ICollection<ManufacturerStat> ManufacturerStats { get; set; } = new List<ManufacturerStat>();

    public virtual ICollection<Oemnumber> Oemnumbers { get; set; } = new List<Oemnumber>();

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();

    public virtual ICollection<SupplierManufacturer> SupplierManufacturers { get; set; } = new List<SupplierManufacturer>();
    
    public virtual ICollection<VehicleModel> VehicleModels { get; set; } = new List<VehicleModel>();
    
    public virtual ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();
    
    public virtual ICollection<Engine> Engines { get; set; } = new List<Engine>();
    
    public virtual ICollection<ProductVehicleCompat> ProductVehicleCompats { get; set; } = new List<ProductVehicleCompat>();
}
