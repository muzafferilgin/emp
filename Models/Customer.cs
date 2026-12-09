using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Customer
{
    public int CustomerId { get; set; }

    public string CompanyName { get; set; } = null!;

    public int? GroupId { get; set; }

    public string? TaxNumber { get; set; }

    public string? TaxOffice { get; set; }

    public decimal? CurrentBalance { get; set; }

    public decimal? CreditLimit { get; set; }

    public string? AccountCurrency { get; set; }

    public string? PreferredCurrency { get; set; }

    public bool? IsActive { get; set; }

    public bool IsDeleted { get; set; } = false;

    public DateTime? CreatedAt { get; set; }

    public string? CustomerNo { get; set; }

    public string? City { get; set; }

    public string? AccountingNo { get; set; }

    public string? AdvisorName { get; set; }

    public string? Phone { get; set; }
    public string? Fax { get; set; }
    public string? Address { get; set; }
    public string? Description { get; set; }
    public string? Email { get; set; }
    public int? CountryId { get; set; }
    public int? CityId { get; set; }
    public int? DistrictId { get; set; }
    public int? StockGormeYetkisi { get; set; }
    public int? DanismanId { get; set; }
    public string? IhracatCalismaSartlari { get; set; }
    public bool? GeriyeDonukBorcKontrol { get; set; }
    public bool? SevkIrsaliyesiGonderilsinMi { get; set; }
    public int? OdemeTuruId { get; set; }

    // Unified Cari Kart properties
    public string CariType { get; set; } = "Customer"; // "Customer", "Vendor", "Both"
    public decimal? ProfitMargin { get; set; } = 1.0m;
    public string? Phone2 { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.Column("Country")]
    public string? VendorCountry { get; set; }
    public string? TargetWarehouse { get; set; }
    public bool? OutOfStockAdminSale { get; set; } = false;
    public bool? OutOfStockWebSale { get; set; } = false;
    public string? SalePriceCalculationType { get; set; } = "PurchasePrice";
    public bool? ShowOutOfStockActivePartsAsInStock { get; set; } = false;

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_customer_code")]
    public string? ErpCustomerCode { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_ref_id")]
    public string? ErpRefId { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_sync_status")]
    public string? ErpSyncStatus { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("erp_last_synced_at")]
    public DateTime? ErpLastSyncedAt { get; set; }

    public virtual Country? Country { get; set; }
    public virtual City? CityNavigation { get; set; }
    public virtual District? District { get; set; }

    public virtual ICollection<Address> Addresses { get; set; } = new List<Address>();

    public virtual ICollection<CustomerTarget> CustomerTargets { get; set; } = new List<CustomerTarget>();

    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();

    public virtual ICollection<CustomerAccount> CustomerAccounts { get; set; } = new List<CustomerAccount>();

    public virtual ICollection<User> Users { get; set; } = new List<User>();

    public virtual ICollection<SupplierWarehouse> SupplierWarehouses { get; set; } = new List<SupplierWarehouse>();

    public virtual CustomerGroup? Group { get; set; }
}
