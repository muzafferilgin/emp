using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using EMP.Models;
using EMP.Services;

namespace EMP.Data;

public partial class ApplicationDbContext : DbContext
{
    private readonly ITenantService? _tenantService;
    private readonly IConfiguration? _configuration;

    /// <summary>
    /// Aktif kiracının PostgreSQL şema adı (ör. global_velo_parts, deneme_velo_parts).
    /// TenantModelCacheKeyFactory tarafından EF Core model önbellek anahtarı olarak kullanılır.
    /// </summary>
    public string CurrentTenantSchema =>
        !string.IsNullOrWhiteSpace(_tenantService?.GetCurrentTenant()?.SchemaName)
            ? _tenantService!.GetCurrentTenant()!.SchemaName!.Trim()
            : "dbo";

    public ApplicationDbContext()
    {
    }

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        ITenantService? tenantService = null,
        IConfiguration? configuration = null)
        : base(options)
    {
        _tenantService = tenantService;
        _configuration = configuration;
    }

    public virtual DbSet<AccountTransaction> AccountTransactions { get; set; }

    public virtual DbSet<AllSupplier> AllSuppliers { get; set; }

    public virtual DbSet<Address> Addresses { get; set; }

    public virtual DbSet<AllImage> AllImages { get; set; }

    public virtual DbSet<Article> Articles { get; set; }

    public virtual DbSet<AuthRole> AuthRoles { get; set; }

    public virtual DbSet<AuthRoleClaim> AuthRoleClaims { get; set; }

    public virtual DbSet<AuthUser> AuthUsers { get; set; }

    public virtual DbSet<AuthUserClaim> AuthUserClaims { get; set; }

    public virtual DbSet<AuthUserLogin> AuthUserLogins { get; set; }

    public virtual DbSet<AuthUserToken> AuthUserTokens { get; set; }


    public virtual DbSet<CashDesk> CashDesks { get; set; }
    public virtual DbSet<CashTransaction> CashTransactions { get; set; }

    public virtual DbSet<Cart> Carts { get; set; }

    public virtual DbSet<CartItem> CartItems { get; set; }

    public virtual DbSet<Category> Categories { get; set; }

    public virtual DbSet<Customer> Customers { get; set; }

    public virtual DbSet<CustomerAccount> CustomerAccounts { get; set; }

    public virtual DbSet<CustomerGroup> CustomerGroups { get; set; }

    public virtual DbSet<CustomerTarget> CustomerTargets { get; set; }

    public virtual DbSet<Country> Countries { get; set; }
    public virtual DbSet<City> Cities { get; set; }
    public virtual DbSet<District> Districts { get; set; }

    public virtual DbSet<CustomerGroupPricing> CustomerGroupPricings { get; set; }

    public virtual DbSet<Discount> Discounts { get; set; }

    public virtual DbSet<DiscountApplication> DiscountApplications { get; set; }

    public virtual DbSet<DiscountBrand> DiscountBrands { get; set; }

    public virtual DbSet<DiscountCategory> DiscountCategories { get; set; }

    public virtual DbSet<DiscountCombinationRule> DiscountCombinationRules { get; set; }

    public virtual DbSet<DiscountCustomerGroup> DiscountCustomerGroups { get; set; }

    public virtual DbSet<Employee> Employees { get; set; }

    public virtual DbSet<Engine> Engines { get; set; }
    public virtual DbSet<Vehicle> Vehicles { get; set; }

    public virtual DbSet<ErpProductMapping> ErpProductMappings { get; set; }
    public virtual DbSet<ErpSyncLog> ErpSyncLogs { get; set; }
    public virtual DbSet<ErpIntegrationConfig> ErpIntegrationConfigs { get; set; }


    public virtual DbSet<ExchangeRate> ExchangeRates { get; set; }

    public virtual DbSet<Inventory> Inventories { get; set; }

    public virtual DbSet<Invoice> Invoices { get; set; }

    public virtual DbSet<Manufacturer> Manufacturers { get; set; }

    public virtual DbSet<ManufacturerCategory> ManufacturerCategories { get; set; }

    public virtual DbSet<ManufacturerContact> ManufacturerContacts { get; set; }

    public virtual DbSet<ManufacturerDocument> ManufacturerDocuments { get; set; }

    public virtual DbSet<ManufacturerRating> ManufacturerRatings { get; set; }

    public virtual DbSet<ManufacturerStat> ManufacturerStats { get; set; }

    public virtual DbSet<Oemnumber> Oemnumbers { get; set; }

    public virtual DbSet<Order> Orders { get; set; }

    public virtual DbSet<OrderItem> OrderItems { get; set; }

    public virtual DbSet<Payment> Payments { get; set; }

    public virtual DbSet<PriceHistory> PriceHistories { get; set; }

    public virtual DbSet<Product> Products { get; set; }
    public virtual DbSet<ProductCardMeta> ProductCardMetas { get; set; }
    public virtual DbSet<ProductSupersession> ProductSupersessions { get; set; }
    public virtual DbSet<ProductComponent> ProductComponents { get; set; }
    public virtual DbSet<ProductAccessory> ProductAccessories { get; set; }

    public virtual DbSet<ProductCriteriaType> ProductCriteriaTypes { get; set; }

    public virtual DbSet<ProductCriteriaValue> ProductCriteriaValues { get; set; }

    public virtual DbSet<ProductGroup> ProductGroups { get; set; }

    public virtual DbSet<ProductReview> ProductReviews { get; set; }

    public virtual DbSet<ProductVehicleCompat> ProductVehicleCompats { get; set; }
    
    public virtual DbSet<ProductAnalogue> ProductAnalogues { get; set; }

    public virtual DbSet<RoleEntityPermission> RoleEntityPermissions { get; set; }

    public virtual DbSet<PurchaseOrder> PurchaseOrders { get; set; }

    public virtual DbSet<PurchaseOrderItem> PurchaseOrderItems { get; set; }

    public virtual DbSet<Shipment> Shipments { get; set; }

    public virtual DbSet<StockMovement> StockMovements { get; set; }

    public virtual DbSet<Supplier> Suppliers { get; set; }

    public virtual DbSet<SupplierManufacturer> SupplierManufacturers { get; set; }

    public virtual DbSet<SupplierSyncQueue> SupplierSyncQueues { get; set; }

    public virtual DbSet<SupplierWarehouse> SupplierWarehouses { get; set; }
    
    public virtual DbSet<SupplierWarehouseShelf> SupplierWarehouseShelves { get; set; }

    public virtual DbSet<TaxRate> TaxRates { get; set; }

    public virtual DbSet<GlobalCloneMapping> GlobalCloneMappings { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<Tenant> OurCustomers { get; set; }

    public virtual DbSet<OemSearchHistory> OemSearchHistories { get; set; }

    public virtual DbSet<VehicleModel> VehicleModels { get; set; }

    public virtual DbSet<VehicleType> VehicleTypes { get; set; }

    public virtual DbSet<ProductType> ProductTypes { get; set; }

    public virtual DbSet<VwUreticiDetay> VwUreticiDetays { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (_tenantService != null && _configuration != null)
        {
            var tenant = _tenantService.GetCurrentTenant();
            if (tenant != null)
            {
                string? connStr = tenant.ConnectionString;

                if (string.IsNullOrEmpty(connStr))
                {
                    var defaultConnStr = _configuration.GetConnectionString("DefaultConnection") 
                                         ?? Environment.GetEnvironmentVariable("EMP_DEFAULT_CONNECTION")
                                         ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

                    if (!string.IsNullOrEmpty(tenant.SchemaName))
                    {
                        var parts = defaultConnStr.Split(';').ToList();
                        bool found = false;
                        for (int i = 0; i < parts.Count; i++)
                        {
                            var partTrim = parts[i].Trim();
                            if (partTrim.StartsWith("SearchPath=", StringComparison.OrdinalIgnoreCase) ||
                                partTrim.StartsWith("Search Path=", StringComparison.OrdinalIgnoreCase))
                            {
                                parts[i] = $"SearchPath={tenant.SchemaName},dbo,public";
                                found = true;
                                break;
                            }
                        }
                        if (!found)
                        {
                            parts.Add($"SearchPath={tenant.SchemaName},dbo,public");
                        }
                        connStr = string.Join(";", parts);
                    }
                    else
                    {
                        connStr = defaultConnStr;
                    }
                }

                optionsBuilder.UseNpgsql(connStr)
                    .ReplaceService<IModelCacheKeyFactory, TenantModelCacheKeyFactory>();
                return;
            }
        }

        if (!optionsBuilder.IsConfigured)
        {
            var fallbackConn = Environment.GetEnvironmentVariable("EMP_DEFAULT_CONNECTION");
            if (!string.IsNullOrWhiteSpace(fallbackConn))
            {
                optionsBuilder.UseNpgsql(fallbackConn)
                    .ReplaceService<IModelCacheKeyFactory, TenantModelCacheKeyFactory>();
            }
        }
        else
        {
            optionsBuilder.ReplaceService<IModelCacheKeyFactory, TenantModelCacheKeyFactory>();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("dbo");

        modelBuilder.Entity<AccountTransaction>(entity =>
        {
            entity.HasKey(e => e.TransactionId).HasName("PK__AccountT__9B57CF7280B70568");

            entity.Property(e => e.TransactionId).HasColumnName("transactionId");
            entity.Property(e => e.AccountId).HasColumnName("accountId");
            entity.Property(e => e.Amount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("amount");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.InvoiceId).HasColumnName("invoiceId");
            entity.Property(e => e.PaymentId).HasColumnName("paymentId");
            entity.Property(e => e.TransactionDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("transaction_date");
            entity.Property(e => e.TransactionType)
                .HasMaxLength(10)
                .HasColumnName("transaction_type");

            entity.HasOne(d => d.Account).WithMany(p => p.AccountTransactions)
                .HasForeignKey(d => d.AccountId)
                .HasConstraintName("FK__AccountTr__accou__1A9EF37A");

            entity.HasOne(d => d.Invoice).WithMany(p => p.AccountTransactions)
                .HasForeignKey(d => d.InvoiceId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK__AccountTr__invoi__1B9317B3");

            entity.HasOne(d => d.Payment).WithMany(p => p.AccountTransactions)
                .HasForeignKey(d => d.PaymentId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK__AccountTr__payme__1C873BEC");
        });

        modelBuilder.Entity<AllSupplier>(entity =>
        {
            entity.HasKey(e => e.SupplierId).HasName("PK_AllSuppliers");

            entity.ToTable("AllSuppliers");

            entity.Property(e => e.SupplierId).HasColumnName("SupplierId");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("CreatedAt");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.IsInTdc)
                .HasDefaultValue(true)
                .HasColumnName("IsInTdc");
            entity.Property(e => e.SupplierLogoName)
                .HasMaxLength(255);
            entity.Property(e => e.SupplierMatchCode)
                .HasMaxLength(255);
            entity.Property(e => e.SupplierName)
                .HasMaxLength(255);
            entity.Property(e => e.S3Image)
                .HasMaxLength(500);
        });

        modelBuilder.Entity<Address>(entity =>
        {
            entity.HasKey(e => e.AddressId).HasName("PK__Addresse__26A111AD87CDD2C4");

            entity.Property(e => e.AddressId).HasColumnName("addressId");
            entity.Property(e => e.AddressLine1)
                .HasMaxLength(255)
                .HasColumnName("address_line1");
            entity.Property(e => e.AddressLine2)
                .HasMaxLength(255)
                .HasColumnName("address_line2");
            entity.Property(e => e.AddressName)
                .HasMaxLength(50)
                .HasColumnName("address_Name");
            entity.Property(e => e.AddressType)
                .HasMaxLength(20)
                .HasDefaultValue("both")
                .HasColumnName("address_type");
            entity.Property(e => e.CellPhone).HasMaxLength(24);
            entity.Property(e => e.City)
                .HasMaxLength(50)
                .HasColumnName("city");
            entity.Property(e => e.CustomerId).HasColumnName("customerId");
            entity.Property(e => e.District)
                .HasMaxLength(50)
                .HasColumnName("district");
            entity.Property(e => e.Extension).HasMaxLength(4);
            entity.Property(e => e.FaxNumber).HasMaxLength(20);
            entity.Property(e => e.FullName)
                .HasMaxLength(500)
                .HasColumnName("fullName");
            entity.Property(e => e.HomePhone).HasMaxLength(24);
            entity.Property(e => e.IsDefault)
                .HasDefaultValue(false)
                .HasColumnName("is_default");
            entity.Property(e => e.IsDeleted)
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");
            entity.Property(e => e.PostalCode)
                .HasMaxLength(10)
                .HasColumnName("postal_code");

            entity.HasOne(d => d.Customer).WithMany(p => p.Addresses)
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK__Addresses__custo__70DDC3D8");
        });

        modelBuilder.Entity<AllImage>(entity =>
        {
            entity.HasKey(e => e.ImageId).HasName("PK__AllImage__336E9B5556E6043E");

            entity.Property(e => e.ImageId).HasColumnName("imageId");
            entity.Property(e => e.DisplayOrder)
                .HasDefaultValue(0)
                .HasColumnName("display_order");
            entity.Property(e => e.ImageUrl)
                .HasMaxLength(255)
                .HasColumnName("image_url");
            entity.Property(e => e.IsPrimary)
                .HasDefaultValue(false)
                .HasColumnName("is_primary");
            entity.Property(e => e.AllSupplierId).HasColumnName("allSupplierId");
            entity.Property(e => e.ProductKey).HasColumnName("product_key");
            entity.Property(e => e.UserId).HasColumnName("userId");
            entity.Property(e => e.S3Url).HasMaxLength(500);
            entity.Property(e => e.MediaType).HasMaxLength(50);

            entity.HasOne(d => d.AllSupplier).WithMany()
                .HasForeignKey(d => d.AllSupplierId)
                .HasConstraintName("FK_AllImages_AllSuppliers");

            entity.HasOne(d => d.Product).WithMany(p => p.AllImages)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK_AllImages_Products_Key");

            entity.HasOne(d => d.User).WithMany(p => p.AllImages)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__AllImages__userI__4959E263");
        });

        modelBuilder.Entity<Article>(entity =>
        {
            entity.HasKey(e => e.ArticleId).HasName("PK__Articles__9C6270E8B8D9371D");

            entity.Property(e => e.ArticleNumber).HasMaxLength(50);
            entity.Property(e => e.GenericArticleId).HasColumnName("GenericArticleID");
            entity.Property(e => e.ImageCount).HasColumnName("imageCount");
            entity.Property(e => e.ProductKey).HasColumnName("ProductKey");
            entity.Property(e => e.ProductSubTitle)
                .HasMaxLength(200)
                .HasColumnName("productSubTitle");
            entity.Property(e => e.ProductTitle)
                .HasMaxLength(200)
                .HasColumnName("productTitle");

            entity.HasOne(d => d.Product).WithMany(p => p.Articles)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_Articles_Products_Key");
        });

        modelBuilder.Entity<AuthRole>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__AuthRole__3214EC07BA243C9D");

            entity.HasIndex(e => e.NormalizedRoleName, "IX_AuthRoles_NormalizedRoleName");

            entity.HasIndex(e => e.RoleName, "IX_AuthRoles_RoleName");

            entity.Property(e => e.ConcurrencyStamp).HasMaxLength(256);
            entity.Property(e => e.NormalizedRoleName).HasMaxLength(256);
            entity.Property(e => e.RoleName).HasMaxLength(256);
        });

        modelBuilder.Entity<AuthRoleClaim>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__AuthRole__3214EC07FDB8AB4E");

            entity.HasIndex(e => e.RoleId, "IX_AuthRoleClaims_RoleId");

            entity.HasOne(d => d.Role).WithMany(p => p.AuthRoleClaims)
                .HasForeignKey(d => d.RoleId)
                .HasConstraintName("FK__AuthRoleC__RoleI__49C3F6B7");
        });

        modelBuilder.Entity<AuthUser>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__AuthUser__3214EC07830919CA");

            entity.HasIndex(e => e.Email, "IX_AuthUsers_Email");

            entity.HasIndex(e => e.NormalizedEmail, "IX_AuthUsers_NormalizedEmail");

            entity.HasIndex(e => e.NormalizedUserName, "IX_AuthUsers_NormalizedUserName");

            entity.Property(e => e.ConcurrencyStamp).HasMaxLength(256);
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.LockoutEnabled).HasDefaultValue(true);
            entity.Property(e => e.NormalizedEmail).HasMaxLength(256);
            entity.Property(e => e.NormalizedUserName).HasMaxLength(256);
            entity.Property(e => e.PasswordHash).HasMaxLength(256);
            entity.Property(e => e.PhoneNumber).HasMaxLength(20);
            entity.Property(e => e.SecurityStamp).HasMaxLength(256);
            entity.Property(e => e.UserName).HasMaxLength(256);

            entity.HasMany(d => d.Roles).WithMany(p => p.Users)
                .UsingEntity<Dictionary<string, object>>(
                    "AuthUserRole",
                    r => r.HasOne<AuthRole>().WithMany()
                        .HasForeignKey("RoleId")
                        .HasConstraintName("FK__AuthUserR__RoleI__412EB0B6"),
                    l => l.HasOne<AuthUser>().WithMany()
                        .HasForeignKey("UserId")
                        .HasConstraintName("FK__AuthUserR__UserI__403A8C7D"),
                    j =>
                    {
                        j.HasKey("UserId", "RoleId").HasName("PK__AuthUser__AF2760AD8C548302");
                        j.ToTable("AuthUserRoles");
                        j.HasIndex(new[] { "RoleId" }, "IX_AuthUserRoles_RoleId");
                        j.HasIndex(new[] { "UserId" }, "IX_AuthUserRoles_UserId");
                    });
        });

        modelBuilder.Entity<AuthUserClaim>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__AuthUser__3214EC073388EC50");

            entity.HasIndex(e => e.UserId, "IX_AuthUserClaims_UserId");

            entity.HasOne(d => d.User).WithMany(p => p.AuthUserClaims)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__AuthUserC__UserI__46E78A0C");
        });

        modelBuilder.Entity<AuthUserLogin>(entity =>
        {
            entity.HasKey(e => new { e.LoginProvider, e.ProviderKey }).HasName("PK__AuthUser__2B2C5B52D9C1C5BD");

            entity.HasIndex(e => e.UserId, "IX_AuthUserLogins_UserId");

            entity.Property(e => e.LoginProvider).HasMaxLength(128);
            entity.Property(e => e.ProviderKey).HasMaxLength(128);

            entity.HasOne(d => d.User).WithMany(p => p.AuthUserLogins)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__AuthUserL__UserI__440B1D61");
        });

        modelBuilder.Entity<AuthUserToken>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.LoginProvider, e.Name }).HasName("PK__AuthUser__8CC49841FEB0193A");

            entity.Property(e => e.LoginProvider).HasMaxLength(128);
            entity.Property(e => e.Name).HasMaxLength(128);

            entity.HasOne(d => d.User).WithMany(p => p.AuthUserTokens)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__AuthUserT__UserI__4CA06362");
        });

        modelBuilder.Entity<CashDesk>(entity =>
        {
            entity.HasKey(e => e.CashDeskId).HasName("PK_CashDesks");
            entity.Property(e => e.CashDeskId).HasColumnName("cashDeskId");
            entity.Property(e => e.CashDeskName).HasMaxLength(100).HasColumnName("cashDeskName");
            entity.Property(e => e.Currency).HasMaxLength(3).HasColumnName("currency");
            entity.Property(e => e.CurrentBalance).HasColumnType("decimal(18, 4)").HasColumnName("current_balance");
            entity.Property(e => e.OpeningBalance).HasColumnType("decimal(18, 4)").HasColumnName("opening_balance");
            entity.Property(e => e.IsDefault).HasColumnName("is_default");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
        });

        modelBuilder.Entity<Cart>(entity =>
        {
            entity.HasKey(e => e.CartId).HasName("PK__Carts__415B03B861B85594");

            entity.Property(e => e.CartId).HasColumnName("cart_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("updated_at");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.Carts)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__Carts__userId__32767D0B");
        });

        modelBuilder.Entity<CartItem>(entity =>
        {
            entity.HasKey(e => e.CartItemId).HasName("PK__CartItem__C926F9289D5376EB");

            entity.HasIndex(e => new { e.CartId, e.ProductKey }, "idx_cartitems_cart_product");

            entity.Property(e => e.CartItemId).HasColumnName("cart_item_id");
            entity.Property(e => e.AddedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("added_at");
            entity.Property(e => e.CartId).HasColumnName("cart_id");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.ExchangeRate)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("exchange_rate");
            entity.Property(e => e.ProductKey).HasColumnName("product_key");
            entity.Property(e => e.Quantity)
                .HasDefaultValue(1)
                .HasColumnName("quantity");
            entity.Property(e => e.TaxRate)
                .HasColumnType("decimal(5, 2)")
                .HasColumnName("tax_rate");
            entity.Property(e => e.UnitPrice)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("unit_price");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.Cart).WithMany(p => p.CartItems)
                .HasForeignKey(d => d.CartId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__CartItems__cartI__3A179ED3");

            entity.HasOne(d => d.Product).WithMany(p => p.CartItems)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK_CartItems_Products_Key");
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(e => e.CategoryId).HasName("PK__Categori__23CAF1D8A0D92F46");

            entity.Property(e => e.CategoryId).HasColumnName("categoryId");
            entity.Property(e => e.CategoryImageUrl)
                .HasMaxLength(100)
                .HasColumnName("category_image_url");
            entity.Property(e => e.CategoryNameEng)
                .HasMaxLength(100)
                .HasColumnName("categoryNameEng");
            entity.Property(e => e.CategoryNameTr)
                .HasMaxLength(100)
                .HasColumnName("categoryNameTR");
            entity.Property(e => e.DefaultTaxRateId).HasColumnName("default_tax_rateId");
            entity.Property(e => e.ParentCategoryId).HasColumnName("parent_categoryId");
            entity.Property(e => e.Level).HasColumnName("level").HasDefaultValue(1);
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.Property(e => e.Slug).HasMaxLength(255).HasColumnName("slug");
            entity.Property(e => e.Description).HasColumnName("description");

            entity.HasOne(d => d.DefaultTaxRate).WithMany(p => p.Categories)
                .HasForeignKey(d => d.DefaultTaxRateId)
                .HasConstraintName("FK__Categorie__defau__571DF1D5");
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.CustomerId).HasName("PK__Customer__B611CB7D92AC8B69");

            entity.Property(e => e.CustomerId).HasColumnName("customerId");
            entity.Property(e => e.AccountCurrency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("account_currency");
            entity.Property(e => e.CompanyName)
                .HasMaxLength(200)
                .HasColumnName("companyName");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.CreditLimit)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("credit_limit");
            entity.Property(e => e.CurrentBalance)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("current_balance");
            entity.Property(e => e.GroupId).HasColumnName("groupId");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.IsDeleted)
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");
            entity.Property(e => e.PreferredCurrency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("preferred_currency");
            entity.Property(e => e.TaxNumber)
                .HasMaxLength(50)
                .HasColumnName("tax_number");
            entity.Property(e => e.TaxOffice)
                .HasMaxLength(100)
                .HasColumnName("tax_office");

            entity.Property(e => e.CustomerNo)
                .HasMaxLength(50)
                .HasColumnName("customer_no");
            entity.Property(e => e.City)
                .HasMaxLength(100)
                .HasColumnName("city");
            entity.Property(e => e.AccountingNo)
                .HasMaxLength(100)
                .HasColumnName("accounting_no");
            entity.Property(e => e.AdvisorName)
                .HasMaxLength(100)
                .HasColumnName("advisor_name");

            entity.Property(e => e.Phone)
                .HasMaxLength(50)
                .HasColumnName("phone");
            entity.Property(e => e.Fax)
                .HasMaxLength(50)
                .HasColumnName("fax");
            entity.Property(e => e.Address)
                .HasMaxLength(500)
                .HasColumnName("address");
            entity.Property(e => e.Description)
                .HasColumnName("description");
            entity.Property(e => e.Email)
                .HasMaxLength(100)
                .HasColumnName("email");
            entity.Property(e => e.CountryId).HasColumnName("countryId");
            entity.Property(e => e.CityId).HasColumnName("cityId");
            entity.Property(e => e.DistrictId).HasColumnName("districtId");
            entity.Property(e => e.StockGormeYetkisi).HasColumnName("stockGormeYetkisi");
            entity.Property(e => e.DanismanId).HasColumnName("danismanId");
            entity.Property(e => e.IhracatCalismaSartlari)
                .HasMaxLength(100)
                .HasColumnName("ihracatCalismaSartlari");
            entity.Property(e => e.GeriyeDonukBorcKontrol).HasColumnName("geriyeDonukBorcKontrol");
            entity.Property(e => e.SevkIrsaliyesiGonderilsinMi).HasColumnName("sevkIrsaliyesiGonderilsinMi");
            entity.Property(e => e.OdemeTuruId).HasColumnName("odemeTuruId");

            entity.HasOne(d => d.Country).WithMany()
                .HasForeignKey(d => d.CountryId)
                .HasConstraintName("fk_customer_country");

            entity.HasOne(d => d.CityNavigation).WithMany()
                .HasForeignKey(d => d.CityId)
                .HasConstraintName("fk_customer_city");

            entity.HasOne(d => d.District).WithMany()
                .HasForeignKey(d => d.DistrictId)
                .HasConstraintName("fk_customer_district");

            entity.HasOne(d => d.Group).WithMany(p => p.Customers)
                .HasForeignKey(d => d.GroupId)
                .HasConstraintName("FK__Customers__group__6B24EA82");
        });

        modelBuilder.Entity<CustomerAccount>(entity =>
        {
            entity.HasKey(e => e.AccountId).HasName("PK__Customer__F267251EB069D4DC");

            entity.Property(e => e.AccountId).HasColumnName("accountId");
            entity.Property(e => e.CreditLimit)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("credit_limit");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.CurrentBalance)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("current_balance");
            entity.Property(e => e.LastUpdated)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("last_updated");
            entity.Property(e => e.CustomerId).HasColumnName("customerId");

            entity.HasOne(d => d.Customer).WithMany(p => p.CustomerAccounts)
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK_CustomerAccount_Customer");
        });

        modelBuilder.Entity<CustomerGroup>(entity =>
        {
            entity.HasKey(e => e.GroupId).HasName("PK__Customer__88C1034DB43061F7");

            entity.Property(e => e.GroupId).HasColumnName("groupId");
            entity.Property(e => e.Description)
                .HasMaxLength(255)
                .HasColumnName("description");
            entity.Property(e => e.DiscountRate)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(5, 2)")
                .HasColumnName("discount_rate");
            entity.Property(e => e.GroupName)
                .HasMaxLength(100)
                .HasColumnName("groupName");
        });

        modelBuilder.Entity<CustomerGroupPricing>(entity =>
        {
            entity.HasKey(e => e.GroupPricingId).HasName("PK__Customer__B597F1865E757BF1");

            entity.ToTable("CustomerGroupPricing");

            entity.Property(e => e.GroupPricingId).HasColumnName("group_pricingId");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.GroupId).HasColumnName("groupId");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.MinQuantity)
                .HasDefaultValue(1)
                .HasColumnName("min_quantity");
            entity.Property(e => e.Price)
                .HasDefaultValue(100m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("price");
            entity.Property(e => e.ProductKey).HasColumnName("product_key");
            entity.Property(e => e.ValidFrom)
                .HasColumnType("datetime")
                .HasColumnName("valid_from");
            entity.Property(e => e.ValidTo)
                .HasColumnType("datetime")
                .HasColumnName("valid_to");

            entity.HasOne(d => d.Group).WithMany(p => p.CustomerGroupPricings)
                .HasForeignKey(d => d.GroupId)
                .HasConstraintName("FK__CustomerG__group__282DF8C2");

            entity.HasOne(d => d.Product).WithMany(p => p.CustomerGroupPricings)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK__CustomerG__produ__2739D489");
        });

        modelBuilder.Entity<Discount>(entity =>
        {
            entity.HasKey(e => e.DiscountId).HasName("PK__Discount__D2130A663123B685");

            entity.HasIndex(e => e.DiscountCode, "UQ__Discount__75C1F0064D196511").IsUnique();

            entity.Property(e => e.DiscountId).HasColumnName("discountId");
            entity.Property(e => e.ApplicableCategories).HasColumnName("applicable_categories");
            entity.Property(e => e.ApplicableProducts).HasColumnName("applicable_products");
            entity.Property(e => e.CampaignName).HasMaxLength(150).HasColumnName("campaign_name");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.ApplicableProductGroups).HasColumnName("applicable_product_groups");
            entity.Property(e => e.ApplicableBrands).HasColumnName("applicable_brands");
            entity.Property(e => e.SecondaryDiscountValue).HasColumnType("decimal(18, 4)").HasColumnName("secondary_discount_value");
            entity.Property(e => e.MinQuantity).HasDefaultValue(1).HasColumnName("min_quantity");
            entity.Property(e => e.BuyQuantity).HasColumnName("buy_quantity");
            entity.Property(e => e.PayQuantity).HasColumnName("pay_quantity");
            entity.Property(e => e.IsAutoApply).HasDefaultValue(true).HasColumnName("is_auto_apply");
            entity.Property(e => e.CanCombine).HasDefaultValue(false).HasColumnName("can_combine");
            entity.Property(e => e.BadgeText).HasMaxLength(50).HasColumnName("badge_text");
            entity.Property(e => e.BadgeColor).HasMaxLength(30).HasDefaultValue("purple").HasColumnName("badge_color");
            entity.Property(e => e.BannerImageUrl).HasMaxLength(500).HasColumnName("banner_image_url");
            entity.Property(e => e.ShowOnBanner).HasDefaultValue(false).HasColumnName("show_on_banner");
            entity.Property(e => e.BannerTargetUrl).HasMaxLength(500).HasColumnName("banner_target_url");
            entity.Property(e => e.ProductQuotasJson).HasColumnName("product_quotas_json");
            entity.Property(e => e.AutoEndOnStockOut).HasDefaultValue(true).HasColumnName("auto_end_on_stock_out");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
            entity.Property(e => e.CustomerTypeRestriction)
                .HasMaxLength(20)
                .HasColumnName("customer_type_restriction");
            entity.Property(e => e.DiscountCode)
                .HasMaxLength(50)
                .HasColumnName("discount_code");
            entity.Property(e => e.DiscountPriority)
                .HasDefaultValue(1)
                .HasColumnName("discount_priority");
            entity.Property(e => e.DiscountScope)
                .HasMaxLength(20)
                .HasDefaultValue("global")
                .HasColumnName("discount_scope");
            entity.Property(e => e.DiscountType)
                .HasMaxLength(20)
                .HasColumnName("discount_type");
            entity.Property(e => e.DiscountValue)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("discount_value");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.MaxDiscountAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("max_discount_amount");
            entity.Property(e => e.MaxUsagePerCustomer).HasColumnName("max_usage_per_customer");
            entity.Property(e => e.MinOrderAmount)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("min_order_amount");
            entity.Property(e => e.UsageLimit).HasColumnName("usage_limit");
            entity.Property(e => e.UsedCount)
                .HasDefaultValue(0)
                .HasColumnName("used_count");
            entity.Property(e => e.ValidFrom)
                .HasColumnType("datetime")
                .HasColumnName("valid_from");
            entity.Property(e => e.ValidTo)
                .HasColumnType("datetime")
                .HasColumnName("valid_to");
        });

        modelBuilder.Entity<DiscountApplication>(entity =>
        {
            entity.HasKey(e => e.ApplicationId).HasName("PK__Discount__79FDB1CFF7832146");

            entity.Property(e => e.ApplicationId).HasColumnName("applicationId");
            entity.Property(e => e.ApplicationDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("application_date");
            entity.Property(e => e.AppliedValue)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("applied_value");
            entity.Property(e => e.DiscountId).HasColumnName("discountId");
            entity.Property(e => e.OrderId).HasColumnName("orderId");
            entity.Property(e => e.OrderItemId).HasColumnName("order_itemId");

            entity.HasOne(d => d.Discount).WithMany(p => p.DiscountApplications)
                .HasForeignKey(d => d.DiscountId)
                .HasConstraintName("FK__DiscountA__disco__6CD828CA");

            entity.HasOne(d => d.Order).WithMany(p => p.DiscountApplications)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__DiscountA__order__6DCC4D03");

            entity.HasOne(d => d.OrderItem).WithMany(p => p.DiscountApplications)
                .HasForeignKey(d => d.OrderItemId)
                .HasConstraintName("FK__DiscountA__order__6EC0713C");
        });

        modelBuilder.Entity<DiscountBrand>(entity =>
        {
            entity.HasKey(e => e.DiscountBrandId).HasName("PK__Discount__2DF0558325C30BF5");

            entity.Property(e => e.DiscountBrandId).HasColumnName("discount_brandId");
            entity.Property(e => e.ManufacturerId).HasColumnName("brandId");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.DiscountId).HasColumnName("discountId");

            entity.HasOne(d => d.Manufacturer).WithMany()
                .HasForeignKey(d => d.ManufacturerId)
                .HasConstraintName("FK_DiscountBrands_Manufacturers");

            entity.HasOne(d => d.Discount).WithMany(p => p.DiscountBrands)
                .HasForeignKey(d => d.DiscountId)
                .HasConstraintName("FK__DiscountB__disco__4E53A1AA");
        });

        modelBuilder.Entity<DiscountCategory>(entity =>
        {
            entity.HasKey(e => e.DiscountCategoryId).HasName("PK__Discount__B67EDA0E670F3AAC");

            entity.Property(e => e.DiscountCategoryId).HasColumnName("discount_categoryId");
            entity.Property(e => e.CategoryId).HasColumnName("categoryId");
            entity.Property(e => e.DiscountId).HasColumnName("discountId");

            entity.HasOne(d => d.Category).WithMany(p => p.DiscountCategories)
                .HasForeignKey(d => d.CategoryId)
                .HasConstraintName("FK__DiscountC__categ__4B7734FF");

            entity.HasOne(d => d.Discount).WithMany(p => p.DiscountCategories)
                .HasForeignKey(d => d.DiscountId)
                .HasConstraintName("FK__DiscountC__disco__4A8310C6");
        });

        modelBuilder.Entity<DiscountCombinationRule>(entity =>
        {
            entity.HasKey(e => e.RuleId).HasName("PK__Discount__121C0661C764FE0B");

            entity.Property(e => e.RuleId).HasColumnName("ruleId");
            entity.Property(e => e.Description)
                .HasMaxLength(255)
                .HasColumnName("description");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.RuleName)
                .HasMaxLength(100)
                .HasColumnName("ruleName");
        });

        modelBuilder.Entity<DiscountCustomerGroup>(entity =>
        {
            entity.HasKey(e => e.DiscountGroupId).HasName("PK__Discount__62FE06813F4D5B71");

            entity.Property(e => e.DiscountGroupId).HasColumnName("discount_groupId");
            entity.Property(e => e.DiscountId).HasColumnName("discountId");
            entity.Property(e => e.GroupId).HasColumnName("groupId");

            entity.HasOne(d => d.Discount).WithMany(p => p.DiscountCustomerGroups)
                .HasForeignKey(d => d.DiscountId)
                .HasConstraintName("FK__DiscountC__disco__5224328E");

            entity.HasOne(d => d.Group).WithMany(p => p.DiscountCustomerGroups)
                .HasForeignKey(d => d.GroupId)
                .HasConstraintName("FK__DiscountC__group__531856C7");
        });

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.HasKey(e => e.EmployeeId).HasName("PK__Employee__7AD04F11B2B11EB6");

            entity.Property(e => e.AddressId).HasColumnName("addressId");
            entity.Property(e => e.CustomerId).HasColumnName("customerId");
            entity.Property(e => e.Department).HasMaxLength(100);
            entity.Property(e => e.GroupId).HasColumnName("groupId");
            entity.Property(e => e.Notes).HasMaxLength(100);
            entity.Property(e => e.Salary)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)");
            entity.Property(e => e.Title).HasMaxLength(30);
            entity.Property(e => e.UserId).HasColumnName("userId");

            entity.HasOne(d => d.Address).WithMany(p => p.Employees)
                .HasForeignKey(d => d.AddressId)
                .HasConstraintName("FK__Employees__addre__778AC167");

            entity.HasOne(d => d.Customer).WithMany(p => p.Employees)
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK__Employees__custo__75A278F5");

            entity.HasOne(d => d.Group).WithMany(p => p.Employees)
                .HasForeignKey(d => d.GroupId)
                .HasConstraintName("FK__Employees__group__74AE54BC");

            entity.HasOne(d => d.User).WithMany(p => p.Employees)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__Employees__userI__76969D2E");

            entity.Property(e => e.ManagerId).HasColumnName("managerId");

            entity.HasOne(d => d.Manager).WithMany(p => p.DirectReports)
                .HasForeignKey(d => d.ManagerId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Employees_Employees_ManagerId");
        });

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.HasKey(e => e.VehicleId).HasName("PK_Vehicles");

            entity.ToTable("Vehicles");

            entity.Property(e => e.VehicleId).HasColumnName("vehicleId");
            entity.Property(e => e.EngineId).HasColumnName("engineId");
            entity.Property(e => e.ManufacturerId).HasColumnName("ManufacturerId");
            entity.Property(e => e.ManufacturerOldId).HasColumnName("ManufacturerOldId");
            entity.Property(e => e.EShortName)
                .HasMaxLength(200)
                .HasColumnName("eShortName");
            entity.Property(e => e.VehicleOldId).HasColumnName("vehicle_oldId");
            entity.Property(e => e.EngineType)
                .HasMaxLength(100)
                .HasColumnName("engine_type");
            entity.Property(e => e.FuelType)
                .HasMaxLength(50)
                .HasColumnName("fuel_type");
            entity.Property(e => e.GroupLabel)
                .HasMaxLength(100)
                .HasColumnName("GroupLabel");
            entity.Property(e => e.KWPower).HasMaxLength(50).HasColumnName("power_kw");
            entity.Property(e => e.Hpower).HasMaxLength(50).HasColumnName("power_ps");
            entity.Ignore(e => e.PowerKw);
            entity.Ignore(e => e.PowerPs);
            entity.Property(e => e.CapacityTax).HasMaxLength(50).HasColumnName("capacity_tax");
            entity.Property(e => e.ConstructionIntervalStart).HasMaxLength(50).HasColumnName("construction_interval_start");
            entity.Property(e => e.ConstructionIntervalEnd).HasMaxLength(50).HasColumnName("construction_interval_end");
            entity.Property(e => e.ModelId).HasColumnName("modelId");
            entity.Property(e => e.ModelOldId).HasColumnName("model_oldId");
            entity.Property(e => e.ProductionPeriod).HasMaxLength(100).HasColumnName("production_period");
            entity.Property(e => e.BodyType).HasMaxLength(100).HasColumnName("body_type");
            entity.Property(e => e.BrakeSystem).HasMaxLength(100).HasColumnName("brake_system");
            entity.Property(e => e.CapacityTech).HasMaxLength(100).HasColumnName("capacity_tech");
            entity.Property(e => e.CatalysatorType).HasMaxLength(100).HasColumnName("catalysator_type");
            entity.Property(e => e.DriveType).HasMaxLength(100).HasColumnName("drive_type");
            entity.Property(e => e.EngineDesc).HasMaxLength(500).HasColumnName("engine_desc");
            entity.Property(e => e.NumberOfCylinders).HasColumnName("number_of_cylinders");
            entity.Property(e => e.NumberOfValves).HasColumnName("number_of_valves");
            entity.Property(e => e.Vin).HasMaxLength(50).HasColumnName("vin");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");


            entity.HasOne(d => d.Manufacturer).WithMany(p => p.Vehicles)
                .HasForeignKey(d => d.ManufacturerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Vehicles_Manufacturers");

            entity.HasOne(d => d.Model).WithMany(p => p.Vehicles)
                .HasForeignKey(d => d.ModelId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Vehicles_Models");

            entity.HasOne(d => d.Engine).WithMany(p => p.Vehicles)
                .HasForeignKey(d => d.EngineId)
                .HasConstraintName("FK_Vehicles_Engines");
        });

        modelBuilder.Entity<Engine>(entity =>
        {
            entity.HasKey(e => e.EngineId).HasName("PK_Engines");

            entity.ToTable("Engines");

            entity.Property(e => e.EngineId).HasColumnName("engineId");
            entity.Property(e => e.ManufacturerId).HasColumnName("ManufacturerId");
            entity.Property(e => e.ManufacturerOldId).HasColumnName("ManufacturerOldId");
            entity.Property(e => e.EngineOldId).HasColumnName("engine_old_id");
            entity.Property(e => e.EngineCode).HasMaxLength(100).HasColumnName("engineCode");
            
            entity.Property(e => e.EngPowerKwStart).HasMaxLength(50).HasColumnName("engPowerKwStart");
            entity.Property(e => e.EngPowerKwUpto).HasMaxLength(50).HasColumnName("engPowerKwUpto");
            entity.Property(e => e.EngPowerPsStart).HasMaxLength(50).HasColumnName("engPowerPsStart");
            entity.Property(e => e.EngPowerPsUpto).HasMaxLength(50).HasColumnName("engPowerPsUpto");
            
            entity.Property(e => e.EngCapacityCcmStart).HasMaxLength(50).HasColumnName("engCapacityCcmStart");
            entity.Property(e => e.EngCapacityCcmUpto).HasMaxLength(50).HasColumnName("engCapacityCcmUpto");
            entity.Property(e => e.EngBore).HasMaxLength(50).HasColumnName("engBore");
            entity.Property(e => e.EngStroke).HasMaxLength(50).HasColumnName("engStroke");
            
            entity.Property(e => e.EngNumberOfCylinders).HasColumnName("engNumberOfCylinders");
            entity.Property(e => e.EngNumberOfValves).HasColumnName("engNumberOfValves");
            
            entity.Property(e => e.EngineConstruction).HasMaxLength(100).HasColumnName("engineConstruction");
            entity.Property(e => e.FuelType).HasMaxLength(100).HasColumnName("fuelType");
            entity.Property(e => e.FuelMixture).HasMaxLength(100).HasColumnName("fuelMixture");
            entity.Property(e => e.ChargeType).HasMaxLength(100).HasColumnName("chargeType");
            entity.Property(e => e.EmissionNorm).HasMaxLength(100).HasColumnName("emissionNorm");
            entity.Property(e => e.CylinderConstruction).HasMaxLength(100).HasColumnName("cylinderConstruction");
            entity.Property(e => e.EngineManagement).HasMaxLength(100).HasColumnName("engineManagement");

            entity.Property(e => e.ProductionPeriod).HasMaxLength(100).HasColumnName("productionPeriod");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.Engines)
                .HasForeignKey(d => d.ManufacturerId)
                .HasConstraintName("FK_Engines_Manufacturers");
        });



        modelBuilder.Entity<ExchangeRate>(entity =>
        {
            entity.HasKey(e => e.RateId).HasName("PK__Exchange__5705EA1442985DAD");

            entity.Property(e => e.RateId).HasColumnName("rateId");
            entity.Property(e => e.CurrencyCode)
                .HasMaxLength(3)
                .HasColumnName("currency_code");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.RateDate)
                .HasColumnType("datetime")
                .HasColumnName("rate_date");
            entity.Property(e => e.RateValue)
                .HasDefaultValue(1m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("rate_value");
        });

        modelBuilder.Entity<Inventory>(entity =>
        {
            entity.HasKey(e => e.InventoryId).HasName("PK__Inventor__C4B7BC0274FE2A5F");

            entity.ToTable("Inventory");

            entity.HasIndex(e => e.ProductKey, "idx_inventory_product");

            entity.Property(e => e.InventoryId).HasColumnName("inventoryId");
            entity.Property(e => e.CostCurrency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("cost_currency");
            entity.Property(e => e.CostPrice)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("cost_price");
            entity.Property(e => e.Location)
                .HasMaxLength(100)
                .HasColumnName("location");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.ProductKey).HasColumnName("product_key");
            entity.Property(e => e.ReorderLevel)
                .HasDefaultValue(10)
                .HasColumnName("reorder_level");
            entity.Property(e => e.StockQuantity)
                .HasDefaultValue(0)
                .HasColumnName("stock_quantity");
            entity.Property(e => e.SupplierId).HasColumnName("supplierId");
            entity.Property(e => e.WarehouseId).HasColumnName("WarehouseId");
            entity.Property(e => e.ShelfId).HasColumnName("ShelfId");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.Inventories)
                .HasForeignKey(d => d.ManufacturerId)
                .HasConstraintName("FK_Inventory_Manufacturers");

            entity.HasOne(d => d.Product).WithMany(p => p.Inventories)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK__Inventory__produ__37703C52");

            entity.HasOne(d => d.Supplier).WithMany(p => p.Inventories)
                .HasForeignKey(d => d.SupplierId)
                .HasConstraintName("FK__Inventory__suppl__3864608B");

            entity.HasOne(d => d.Warehouse).WithMany()
                .HasForeignKey(d => d.WarehouseId)
                .HasConstraintName("FK_Inventory_SupplierWarehouses");

            entity.HasOne(d => d.Shelf).WithMany()
                .HasForeignKey(d => d.ShelfId)
                .HasConstraintName("FK_Inventory_SupplierWarehouseShelves");
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(e => e.InvoiceId).HasName("PK__Invoices__1252416CE89A67DA");

            entity.HasIndex(e => e.InvoiceNumber, "UQ__Invoices__8081A63AF54416AD").IsUnique();

            entity.Property(e => e.InvoiceId).HasColumnName("invoiceId");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.DueDate).HasColumnName("due_date");
            entity.Property(e => e.ExchangeRate)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("exchange_rate");
            entity.Property(e => e.InvoiceNumber)
                .HasMaxLength(50)
                .HasColumnName("invoice_number");
            entity.Property(e => e.IssueDate).HasColumnName("issue_date");
            entity.Property(e => e.OrderId).HasColumnName("orderId");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("odenmedi")
                .HasColumnName("status");
            entity.Property(e => e.SubtotalAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("subtotal_amount");
            entity.Property(e => e.TaxAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("tax_amount");
            entity.Property(e => e.TotalAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("total_amount");
            entity.Property(e => e.UserId).HasColumnName("userId");

            entity.HasOne(d => d.Order).WithMany(p => p.Invoices)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__Invoices__orderI__13F1F5EB");

            entity.HasOne(d => d.User).WithMany(p => p.Invoices)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__Invoices__userId__14E61A24");
        });

        modelBuilder.Entity<Manufacturer>(entity =>
        {
            entity.HasKey(e => e.ManufacturerId).HasName("PK__Manufact__02B553891FD5F4C0");

            entity.HasIndex(e => e.CompanyName, "IX_Manufacturers_CompanyName");

            entity.HasIndex(e => e.Country, "IX_Manufacturers_Country");

            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.Address)
                .HasMaxLength(500)
                .HasColumnName("address");
            entity.Property(e => e.ApprovalDate)
                .HasColumnType("datetime")
                .HasColumnName("approval_date");
            entity.Property(e => e.City)
                .HasMaxLength(50)
                .HasColumnName("city");
            entity.Property(e => e.CompanyName).HasMaxLength(200);
            entity.Property(e => e.Country)
                .HasMaxLength(50)
                .HasDefaultValue("Türkiye")
                .HasColumnName("country");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.District)
                .HasMaxLength(50)
                .HasColumnName("district");
            entity.Property(e => e.Email)
                .HasMaxLength(100)
                .HasColumnName("email");
            entity.Property(e => e.Fax)
                .HasMaxLength(20)
                .HasColumnName("fax");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.IsPopular)
                .HasDefaultValue(false)
                .HasColumnName("is_popular");
            entity.Property(e => e.IsDeleted)
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");
            entity.Property(e => e.IsApproved)
                .HasDefaultValue(false)
                .HasColumnName("is_approved");
            entity.Property(e => e.ManufacturerOldId).HasColumnName("manufacturerOldId");
            entity.Property(e => e.ModelsSynced)
                .HasColumnName("ModelsSynced");
            entity.Property(e => e.IsInTdc)
                .HasDefaultValue(true)
                .HasColumnName("IsInTdc");
            entity.Property(e => e.PostalCode).HasMaxLength(10);
            entity.Property(e => e.ShortName)
                .HasMaxLength(50)
                .HasColumnName("shortName");
            entity.Property(e => e.Street).HasMaxLength(200);
            entity.Property(e => e.TaxNumber)
                .HasMaxLength(20)
                .HasColumnName("tax_number");
            entity.Property(e => e.TaxOffice)
                .HasMaxLength(100)
                .HasColumnName("tax_office");
            entity.Property(e => e.Telephone).HasMaxLength(20);
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("updated_at");
            entity.Property(e => e.Website)
                .HasMaxLength(200)
                .HasColumnName("website");
        });

        modelBuilder.Entity<ManufacturerCategory>(entity =>
        {
            entity.HasKey(e => e.ManufacturerCategoryId).HasName("PK__Manufact__FB3A6077CCA73815");

            entity.HasIndex(e => new { e.ManufacturerId, e.CategoryId }, "UQ__Manufact__9089FC953F83E735").IsUnique();

            entity.Property(e => e.ManufacturerCategoryId).HasColumnName("manufacturer_categoryId");
            entity.Property(e => e.CategoryId).HasColumnName("categoryId");
            entity.Property(e => e.IsSpecialized)
                .HasDefaultValue(false)
                .HasColumnName("is_specialized");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.Notes)
                .HasMaxLength(255)
                .HasColumnName("notes");
            entity.Property(e => e.Tecdoc).HasMaxLength(50);

            entity.HasOne(d => d.Category).WithMany(p => p.ManufacturerCategories)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Manufactu__categ__6225902D");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.ManufacturerCategories)
                .HasForeignKey(d => d.ManufacturerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Manufactu__manuf__61316BF4");
        });

        modelBuilder.Entity<ManufacturerContact>(entity =>
        {
            entity.HasKey(e => e.ContactId).HasName("PK__Manufact__7121FD35F98E9BF4");

            entity.Property(e => e.ContactId).HasColumnName("contactId");
            entity.Property(e => e.Email)
                .HasMaxLength(100)
                .HasColumnName("email");
            entity.Property(e => e.FullName)
                .HasMaxLength(100)
                .HasColumnName("fullName");
            entity.Property(e => e.IsPrimary)
                .HasDefaultValue(false)
                .HasColumnName("is_primary");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.Mobile)
                .HasMaxLength(20)
                .HasColumnName("mobile");
            entity.Property(e => e.Notes)
                .HasMaxLength(255)
                .HasColumnName("notes");
            entity.Property(e => e.Phone)
                .HasMaxLength(20)
                .HasColumnName("phone");
            entity.Property(e => e.Position)
                .HasMaxLength(100)
                .HasColumnName("position");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.ManufacturerContacts)
                .HasForeignKey(d => d.ManufacturerId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__Manufactu__manuf__4D2A7347");
        });

        modelBuilder.Entity<ManufacturerDocument>(entity =>
        {
            entity.HasKey(e => e.DocumentId).HasName("PK__Manufact__EFAAAD850DB16A92");

            entity.Property(e => e.DocumentId).HasColumnName("documentId");
            entity.Property(e => e.DocumentName)
                .HasMaxLength(200)
                .HasColumnName("documentName");
            entity.Property(e => e.DocumentPath)
                .HasMaxLength(500)
                .HasColumnName("document_path");
            entity.Property(e => e.DocumentType)
                .HasMaxLength(50)
                .HasColumnName("document_type");
            entity.Property(e => e.IsApproved)
                .HasDefaultValue(false)
                .HasColumnName("is_approved");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.Notes)
                .HasMaxLength(255)
                .HasColumnName("notes");
            entity.Property(e => e.Tecdoc).HasMaxLength(50);
            entity.Property(e => e.UploadDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("upload_date");
            entity.Property(e => e.ValidUntil).HasColumnName("valid_until");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.ManufacturerDocuments)
                .HasForeignKey(d => d.ManufacturerId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__Manufactu__manuf__52E34C9D");
        });

        modelBuilder.Entity<ManufacturerRating>(entity =>
        {
            entity.HasKey(e => e.RatingId).HasName("PK__Manufact__2D290CA9FD8B418E");

            entity.Property(e => e.RatingId).HasColumnName("ratingId");
            entity.Property(e => e.Comments).HasColumnName("comments");
            entity.Property(e => e.IsApproved)
                .HasDefaultValue(false)
                .HasColumnName("is_approved");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.Rating).HasColumnName("rating");
            entity.Property(e => e.RatingDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("rating_date");
            entity.Property(e => e.RatingType)
                .HasMaxLength(20)
                .HasColumnName("rating_type");
            entity.Property(e => e.UserId).HasColumnName("userId");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.ManufacturerRatings)
                .HasForeignKey(d => d.ManufacturerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Manufactu__manuf__68D28DBC");

            entity.HasOne(d => d.User).WithMany(p => p.ManufacturerRatings)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Manufactu__userI__69C6B1F5");
        });

        modelBuilder.Entity<ManufacturerStat>(entity =>
        {
            entity.HasKey(e => e.StatId).HasName("PK__Manufact__A869F5EBD41518A5");

            entity.Property(e => e.StatId).HasColumnName("statId");
            entity.Property(e => e.ActiveProducts)
                .HasDefaultValue(0)
                .HasColumnName("active_products");
            entity.Property(e => e.AvgRating)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(3, 2)")
                .HasColumnName("avg_rating");
            entity.Property(e => e.LastUpdated)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("last_updated");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.TotalProducts)
                .HasDefaultValue(0)
                .HasColumnName("total_products");
            entity.Property(e => e.TotalRatings)
                .HasDefaultValue(0)
                .HasColumnName("total_ratings");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.ManufacturerStats)
                .HasForeignKey(d => d.ManufacturerId)
                .HasConstraintName("FK__Manufactu__manuf__7167D3BD");
        });

        modelBuilder.Entity<Oemnumber>(entity =>
        {
            entity.HasKey(e => e.OemId).HasName("PK__OEMNumbe__8F40CDF5CE641FD8");

            entity.ToTable("OEMNumbers").ToView("OEMNumbers_View");

            entity.HasIndex(e => e.ProductKey, "IX_OEMNumbers_ProductID");

            entity.HasIndex(e => new { e.ProductKey, e.OemNumber }, "UQ_OENumbers_Product_OEMNumber").IsUnique();

            entity.HasIndex(e => e.OemNumber, "idx_oem_number").IsUnique();

            entity.Property(e => e.OemId).HasColumnName("oemId");
            entity.Property(e => e.Barkod).HasMaxLength(100);
            entity.Property(e => e.Ecenorm)
                .HasMaxLength(100)
                .HasColumnName("ECENorm");
            entity.Property(e => e.Manufacturer)
                .HasMaxLength(200)
                .HasColumnName("manufacturer");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.OemNumber)
                .HasMaxLength(50)
                .HasColumnName("oem_number");
            entity.Property(e => e.ProductKey).HasColumnName("product_key");
            entity.Property(e => e.ReferenceInfo).HasMaxLength(200);
            entity.Property(e => e.Tecdoc).HasMaxLength(50);
            entity.Property(e => e.Vinto)
                .HasMaxLength(50)
                .HasColumnName("VINTo");
            entity.Property(e => e.Wvanumber).HasColumnName("WVANumber");
            entity.Property(e => e.SearchLevel).HasMaxLength(100);
            entity.Property(e => e.ReferenceType).HasMaxLength(50);
            entity.Property(e => e.CleanedOemNumber)
                .HasColumnName("CleanedOemNumber")
                .ValueGeneratedOnAddOrUpdate();

            entity.HasOne(d => d.ManufacturerNavigation).WithMany(p => p.Oemnumbers)
                .HasForeignKey(d => d.ManufacturerId)
                .HasConstraintName("FK_OEMNumbers_Manufacturers");

            entity.HasOne(d => d.Product).WithMany(p => p.Oemnumbers)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK_OEMNumbers_Products_Key");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.OrderId).HasName("PK__Orders__0809335D39BBC114");

            entity.ToTable(tb => tb.HasTrigger("trg_SiparisIndirimleriniHesapla"));

            entity.HasIndex(e => new { e.UserId, e.OrderDate }, "idx_orders_user_date");

            entity.Property(e => e.OrderId).HasColumnName("orderId");
            entity.Property(e => e.BillingAddressId).HasColumnName("billing_addressId");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.ExchangeRate)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("exchange_rate");
            entity.Property(e => e.InvoiceId).HasColumnName("invoiceId");
            entity.Property(e => e.IsDeleted)
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.OrderDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("order_date");
            entity.Property(e => e.PaidAmount)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("paid_amount");
            entity.Property(e => e.ShippingAddressId).HasColumnName("shipping_addressId");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("Pending")
                .HasColumnName("status");
            entity.Property(e => e.SubtotalAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("subtotal_amount");
            entity.Property(e => e.TaxAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("tax_amount");
            entity.Property(e => e.TotalAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("total_amount");
            entity.Property(e => e.TotalDiscount)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("total_discount");
            entity.Property(e => e.UserId).HasColumnName("userId");

            entity.HasOne(d => d.BillingAddress).WithMany(p => p.OrderBillingAddresses)
                .HasForeignKey(d => d.BillingAddressId)
                .HasConstraintName("FK__Orders__billing___6166761E");

            entity.HasOne(d => d.ShippingAddress).WithMany(p => p.OrderShippingAddresses)
                .HasForeignKey(d => d.ShippingAddressId)
                .HasConstraintName("FK__Orders__shipping__625A9A57");

            entity.HasOne(d => d.User).WithMany(p => p.Orders)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__Orders__userId__607251E5");
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(e => e.OrderItemId).HasName("PK__OrderIte__1395FB938ED5AE61");

            entity.HasIndex(e => new { e.OrderId, e.ProductKey }, "idx_orderitems_order_product");

            entity.Property(e => e.OrderItemId).HasColumnName("order_itemId");
            entity.Property(e => e.AppliedDiscounts).HasColumnName("applied_discounts");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.DiscountAmount)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("discount_amount");
            entity.Property(e => e.ExchangeRate)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("exchange_rate");
            entity.Property(e => e.OrderId).HasColumnName("orderId");
            entity.Property(e => e.ProductKey).HasColumnName("product_key");
            entity.Property(e => e.Quantity).HasColumnName("quantity");
            entity.Property(e => e.TaxAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("tax_amount");
            entity.Property(e => e.TaxRate)
                .HasColumnType("decimal(5, 2)")
                .HasColumnName("tax_rate");
            entity.Property(e => e.TotalPrice)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("total_price");
            entity.Property(e => e.UnitPrice)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("unit_price");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderItems)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__OrderItem__order__681373AD");

            entity.HasOne(d => d.Product).WithMany(p => p.OrderItems)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK_OrderItems_Products_Key");
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.PaymentId).HasName("PK__Payments__A0D9EFC67D6FE630");

            entity.Property(e => e.PaymentId).HasColumnName("paymentId");
            entity.Property(e => e.Amount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("amount");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.ExchangeRate)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("exchange_rate");
            entity.Property(e => e.Notes)
                .HasMaxLength(255)
                .HasColumnName("notes");
            entity.Property(e => e.OrderId).HasColumnName("orderId");
            entity.Property(e => e.PaymentDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("payment_date");
            entity.Property(e => e.PaymentMethod)
                .HasMaxLength(20)
                .HasColumnName("payment_method");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("bekliyor")
                .HasColumnName("status");
            entity.Property(e => e.TransactionId)
                .HasMaxLength(100)
                .HasColumnName("transactionId");

            entity.HasOne(d => d.Order).WithMany(p => p.Payments)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Payments__orderI__0C50D423");
        });

        modelBuilder.Entity<PriceHistory>(entity =>
        {
            entity.HasKey(e => e.PriceHistoryId).HasName("PK__PriceHis__194E931DF2CE6DA2");

            entity.ToTable("PriceHistory");

            entity.Property(e => e.PriceHistoryId).HasColumnName("price_historyId");
            entity.Property(e => e.ChangeDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("change_date");
            entity.Property(e => e.ChangedBy).HasColumnName("changed_by");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.NewPrice)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("new_price");
            entity.Property(e => e.OldPrice)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("old_price");
            entity.Property(e => e.ProductKey).HasColumnName("product_key");
            entity.Property(e => e.Reason)
                .HasMaxLength(255)
                .HasColumnName("reason");

            entity.HasOne(d => d.ChangedByNavigation).WithMany(p => p.PriceHistories)
                .HasForeignKey(d => d.ChangedBy)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK__PriceHist__chang__3E1D39E1");

            entity.HasOne(d => d.Product).WithMany(p => p.PriceHistories)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK__PriceHist__produ__3D2915A8");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.ProductId).HasName("PK__Products__2D10D16A2FAE32AF");

            entity.ToTable(tb => tb.HasTrigger("trg_UrunDegisimi_UreticiIstatistikGuncelle"));

            entity.HasIndex(e => e.BrandName, "IX_Products_BrandName");

            entity.HasIndex(e => e.GroupId, "IX_Products_GroupID");

            entity.HasIndex(e => e.ManufacturerId, "IX_Products_ManufacturerID");

            entity.HasIndex(e => e.ProductNumber, "IX_Products_ProductNumber");

            entity.HasIndex(e => e.Status, "IX_Products_Status");

            entity.HasIndex(e => e.IsInTdc, "IX_Products_IsInTdc");

            entity.Property(e => e.ProductId).HasColumnName("productId");
            entity.Property(e => e.IsInTdc)
                .HasDefaultValue(true)
                .HasColumnName("IsInTdc");
            entity.Property(e => e.AvgRating)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(3, 2)")
                .HasColumnName("avg_rating");
            entity.Property(e => e.BaseCurrency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("base_currency");
            entity.Property(e => e.BasePrice)
                .HasDefaultValue(100m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("base_price");
            entity.Property(e => e.BrandName)
                .HasMaxLength(100)
                .HasColumnName("brandName");
            entity.Property(e => e.CategoryIds).HasColumnName("CategoryIds");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.GroupId).HasColumnName("GroupID");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.IsDeleted).HasColumnName("is_deleted");
            entity.Property(e => e.ManufacturerId).HasColumnName("ManufacturerID");
            entity.Property(e => e.PackagingUnit).HasColumnName("PackagingUnit");
            entity.Property(e => e.ProDescription).HasColumnName("proDescription");
            entity.Property(e => e.ProTypeId).HasColumnName("ProTypeId");
            entity.Property(e => e.ProductGroup)
                .HasMaxLength(255)
                .HasColumnName("ProductGroup");
            entity.Property(e => e.ProductKey)
                .HasMaxLength(200)
                .HasColumnName("product_key");
            entity.Property(e => e.EanNumber).HasMaxLength(50).HasColumnName("ean_number");
            entity.Property(e => e.IsAccessory).HasDefaultValue(false).HasColumnName("is_accessory");
            entity.Ignore(e => e.CustomerGroupPricing);
            entity.HasIndex(e => e.ProductKey, "UQ_Product_ProductKey").IsUnique();
            entity.Property(e => e.ProductGroupDescription).HasColumnName("ProductGroupDescription");
            entity.Property(e => e.ProductName)
                .HasMaxLength(200)
                .HasColumnName("productName");
            entity.Property(e => e.ProductNumber)
                .HasMaxLength(100)
                .HasColumnName("ProductNumber");
            entity.Property(e => e.QuantityInStock).HasColumnName("quantityInStock");
            entity.Property(e => e.QuantityPerPackagingUnit).HasColumnName("QuantityPerPackagingUnit");
            entity.Property(e => e.QuantityUnit)
                .HasMaxLength(50)
                .HasColumnName("QuantityUnit");
            entity.Property(e => e.RatingCounts).HasColumnName("ratingCounts");
            entity.Property(e => e.RatingStars)
                .HasDefaultValue(0)
                .HasColumnName("ratingStars");
            entity.Property(e => e.Status)
                .HasMaxLength(50)
                .HasColumnName("Status");
            entity.Property(e => e.TaxRateId).HasColumnName("tax_rateId");
            entity.Property(e => e.TotalRatings)
                .HasDefaultValue(0)
                .HasColumnName("total_ratings");
            entity.Property(e => e.CleanedProductNumber)
                .HasColumnName("CleanedProductNumber")
                .ValueGeneratedOnAddOrUpdate();

            entity.HasOne(d => d.Group).WithMany(p => p.Products)
                .HasForeignKey(d => d.GroupId)
                .HasConstraintName("FK_Products_ProductGroups");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.Products)
                .HasForeignKey(d => d.ManufacturerId)
                .HasConstraintName("FK_Products_Manufacturers");

            entity.HasOne(d => d.ProductType).WithMany(p => p.Products)
                .HasForeignKey(d => d.ProTypeId)
                .HasConstraintName("FK_Products_ProductTypes");

            entity.HasOne(d => d.TaxRate).WithMany(p => p.Products)
                .HasForeignKey(d => d.TaxRateId)
                .HasConstraintName("FK__Products__tax_ra__59FA5E80");
        });

        modelBuilder.Entity<ProductCriteriaType>(entity =>
        {
            entity.HasKey(e => e.CriteriaTypeId).HasName("PK__ProductC__824897A031082317");

            entity.Property(e => e.CriteriaName).HasMaxLength(100);
        });

        modelBuilder.Entity<ProductCriteriaValue>(entity =>
        {
            entity.HasKey(e => new { e.ProductKey, e.CriteriaTypeId }).HasName("PK_ProductCriteriaValues");

            entity.Property(e => e.CriteriaValue).HasMaxLength(255);

            entity.HasOne(d => d.CriteriaType).WithMany(p => p.ProductCriteriaValues)
                .HasForeignKey(d => d.CriteriaTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ProductCriteriaValues_CriteriaType");

            entity.HasOne(d => d.Product).WithMany(p => p.ProductCriteriaValues)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK_ProductCriteriaValues_Products_Key");
        });

        modelBuilder.Entity<ProductGroup>(entity =>
        {
            entity.HasKey(e => e.GroupId).HasName("PK__ProductG__149AF30A8271C18F");

            entity.HasIndex(e => e.ParentGroupId, "IX_ProductGroups_ParentGroup");

            entity.Property(e => e.GroupId).HasColumnName("GroupID");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.GroupCode).HasMaxLength(50);
            entity.Property(e => e.GroupName).HasMaxLength(200);
            entity.Property(e => e.ParentGroupId).HasColumnName("ParentGroupID");

            entity.HasOne(d => d.ParentGroup).WithMany(p => p.InverseParentGroup)
                .HasForeignKey(d => d.ParentGroupId)
                .HasConstraintName("FK__ProductGr__Paren__5AEE82B9");
        });

        modelBuilder.Entity<ProductReview>(entity =>
        {
            entity.HasKey(e => e.ReviewId).HasName("PK__ProductR__2ECD6E048B969086");

            entity.Property(e => e.ReviewId).HasColumnName("reviewId");
            entity.Property(e => e.Comment).HasColumnName("comment");
            entity.Property(e => e.HelpfulCount)
                .HasDefaultValue(0)
                .HasColumnName("helpful_count");
            entity.Property(e => e.IsApproved)
                .HasDefaultValue(false)
                .HasColumnName("is_approved");
            entity.Property(e => e.OrderId).HasColumnName("orderId");
            entity.Property(e => e.ProductKey).HasColumnName("ProductKey");
            entity.Property(e => e.Rating).HasColumnName("rating");
            entity.Property(e => e.ReviewDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("review_date");
            entity.Property(e => e.Title)
                .HasMaxLength(200)
                .HasColumnName("title");
            entity.Property(e => e.UserId).HasColumnName("userId");

            entity.HasOne(d => d.Order).WithMany(p => p.ProductReviews)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__ProductRe__order__2CBDA3B5");

            entity.HasOne(d => d.Product).WithMany(p => p.ProductReviews)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK__ProductRe__produ__2AD55B43");

            entity.HasOne(d => d.User).WithMany(p => p.ProductReviews)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK__ProductRe__userI__2BC97F7C");
        });

        modelBuilder.Entity<ProductType>(entity =>
        {
            entity.HasKey(e => e.ProTypeId).HasName("PK_ProductTypes");

            entity.ToTable("ProductTypes");

            entity.Property(e => e.ProTypeName)
                .HasMaxLength(255);
            
            entity.Property(e => e.ExternalTypeId).HasColumnName("externalTypeId");
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        });

        modelBuilder.Entity<ProductVehicleCompat>(entity =>
        {
            entity.HasKey(e => e.CompatId).HasName("PK__ProductV__862F76F6D411EF8B");

            entity.ToTable("ProductVehicleCompat");

            entity.Property(e => e.CompatId).HasColumnName("compatId");
            entity.Property(e => e.ManufacturerId).HasColumnName("ManufacturerId");
            entity.Property(e => e.CompatibilityNotes)
                .HasMaxLength(255)
                .HasColumnName("compatibility_notes");
            entity.Property(e => e.VehicleId).HasColumnName("engineId");

            entity.Property(e => e.ModelId).HasColumnName("modelId");
            entity.Property(e => e.ProductKey).HasColumnName("ProductKey");
            entity.Property(e => e.Tecdoc).HasMaxLength(50);

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.ProductVehicleCompats)
                .HasForeignKey(d => d.ManufacturerId)
                .HasConstraintName("FK_ProductVehicleCompat_Manufacturers");

            entity.HasOne(d => d.Vehicle).WithMany(p => p.ProductVehicleCompats)
                .HasForeignKey(d => d.VehicleId)
                .HasConstraintName("FK__ProductVe__engin__30C33EC3");

            entity.HasOne(d => d.Model).WithMany(p => p.ProductVehicleCompats)
                .HasForeignKey(d => d.ModelId)
                .HasConstraintName("FK__ProductVe__model__2FCF1A8A");

            entity.HasOne(d => d.Product).WithMany(p => p.ProductVehicleCompats)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK_ProductVehicleCompat_Products_Key");
        });


        modelBuilder.Entity<PurchaseOrder>(entity =>
        {
            entity.HasKey(e => e.PurchaseOrderId).HasName("PK__Purchase__CD33FA7FEB4E7EDC");

            entity.Property(e => e.PurchaseOrderId).HasColumnName("purchase_orderId");
            entity.Property(e => e.CurrencyCode)
                .HasMaxLength(3)
                .HasColumnName("currency_code");
            entity.Property(e => e.ExchangeRateToTry)
                .HasColumnType("decimal(18, 8)")
                .HasColumnName("exchange_rate_to_try");
            entity.Property(e => e.ExpectedDeliveryDate).HasColumnName("expected_delivery_date");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.OrderDate).HasColumnName("order_date");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasColumnName("status");
            entity.Property(e => e.SupplierId).HasColumnName("supplierId");
            entity.Property(e => e.TotalAmount)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("total_amount");

            entity.HasOne(d => d.Supplier).WithMany(p => p.PurchaseOrders)
                .HasForeignKey(d => d.SupplierId)
                .HasConstraintName("FK__PurchaseO__suppl__2057CCD0");
        });

        modelBuilder.Entity<PurchaseOrderItem>(entity =>
        {
            entity.HasKey(e => e.ItemId).HasName("PK__Purchase__56A128AA6A1B8324");

            entity.Property(e => e.ItemId).HasColumnName("itemId");
            entity.Property(e => e.ProductKey).HasColumnName("ProductKey");
            entity.Property(e => e.PurchaseOrderId).HasColumnName("purchase_orderId");
            entity.Property(e => e.Quantity).HasColumnName("quantity");
            entity.Property(e => e.UnitCost)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("unit_cost");

            entity.HasOne(d => d.Product).WithMany(p => p.PurchaseOrderItems)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK__PurchaseO__produ__24285DB4");

            entity.HasOne(d => d.PurchaseOrder).WithMany(p => p.PurchaseOrderItems)
                .HasForeignKey(d => d.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__PurchaseO__purch__2334397B");
        });

        modelBuilder.Entity<Shipment>(entity =>
        {
            entity.HasKey(e => e.ShipmentId).HasName("PK__Shipment__47217801DA7267D3");

            entity.Property(e => e.ShipmentId).HasColumnName("shipmentId");
            entity.Property(e => e.ActualDeliveryDate)
                .HasColumnType("datetime")
                .HasColumnName("actual_delivery_date");
            entity.Property(e => e.EstimatedDeliveryDate)
                .HasColumnType("datetime")
                .HasColumnName("estimated_delivery_date");
            entity.Property(e => e.Notes)
                .HasMaxLength(255)
                .HasColumnName("notes");
            entity.Property(e => e.OrderId).HasColumnName("orderId");
            entity.Property(e => e.ShippingCompany)
                .HasMaxLength(100)
                .HasColumnName("shipping_company");
            entity.Property(e => e.ShippingCost)
                .HasDefaultValue(0m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("shipping_cost");
            entity.Property(e => e.ShippingDate)
                .HasColumnType("datetime")
                .HasColumnName("shipping_date");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("hazırlanıyor")
                .HasColumnName("status");
            entity.Property(e => e.TrackingNumber)
                .HasMaxLength(100)
                .HasColumnName("tracking_number");

            entity.HasOne(d => d.Order).WithMany(p => p.Shipments)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__Shipments__order__74794A92");
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.HasKey(e => e.MovementId).HasName("PK__StockMov__B9977ED88664362A");
            entity.ToTable("StockMovements", "dbo");

            entity.Property(e => e.MovementId).HasColumnName("movementid");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("currency");
            entity.Property(e => e.ExchangeRate)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("exchange_rate");
            entity.Property(e => e.MovementDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("movement_date");
            entity.Property(e => e.MovementType)
                .HasMaxLength(20)
                .HasColumnName("movement_type");
            entity.Property(e => e.NewStock).HasColumnName("new_stock");
            entity.Property(e => e.Notes)
                .HasMaxLength(255)
                .HasColumnName("notes");
            entity.Property(e => e.PreviousStock).HasColumnName("previous_stock");
            entity.Property(e => e.ProductKey).HasColumnName("product_key");
            entity.Property(e => e.Quantity).HasColumnName("quantity");
            entity.Property(e => e.RelatedOrderId).HasColumnName("related_orderid");
            entity.Property(e => e.SupplierId).HasColumnName("supplierid");
            entity.Property(e => e.CustomerId).HasColumnName("customerid");
            entity.Property(e => e.PaymentMethod).HasColumnName("paymentmethod");
            entity.Property(e => e.UnitCost)
                .HasColumnType("decimal(18, 4)")
                .HasColumnName("unit_cost");
            entity.Property(e => e.WarehouseId).HasColumnName("warehouseid");
            entity.Property(e => e.ShelfId).HasColumnName("shelfid");

            entity.HasOne(d => d.Product).WithMany(p => p.StockMovements)
                .HasForeignKey(d => d.ProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .HasConstraintName("FK__StockMove__produ__7B264821");

            entity.HasOne(d => d.RelatedOrder).WithMany(p => p.StockMovements)
                .HasForeignKey(d => d.RelatedOrderId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK__StockMove__relat__7D0E9093");

            entity.HasOne(d => d.Supplier).WithMany(p => p.StockMovements)
                .HasForeignKey(d => d.SupplierId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK__StockMove__suppl__7C1A6C5A");

            entity.HasOne(d => d.Warehouse).WithMany()
                .HasForeignKey(d => d.WarehouseId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.Shelf).WithMany()
                .HasForeignKey(d => d.ShelfId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.HasKey(e => e.SupplierId).HasName("PK__Supplier__DB8E62ED1D4A7913");
            entity.ToTable("Suppliers", "dbo");

            entity.Property(e => e.SupplierId).HasColumnName("supplierid");
            entity.Property(e => e.ContactEmail)
                .HasMaxLength(100)
                .HasColumnName("contact_email");
            entity.Property(e => e.Phone)
                .HasMaxLength(20)
                .HasColumnName("phone");
            entity.Property(e => e.PreferredCurrency)
                .HasMaxLength(3)
                .HasDefaultValue("TRY")
                .HasColumnName("preferred_currency");
            entity.Property(e => e.SupplierLogoUrl)
                .HasMaxLength(100)
                .HasColumnName("supplier_logo_url");
            entity.Property(e => e.SupplierName)
                .HasMaxLength(100)
                .HasColumnName("suppliername");
            entity.Property(e => e.TaxNumber)
                .HasMaxLength(50)
                .HasColumnName("tax_number");
            entity.Property(e => e.UserId).HasColumnName("userid");

            entity.HasOne(d => d.User).WithMany(p => p.Suppliers)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK__Suppliers__userI__7C4F7684");
        });

        modelBuilder.Entity<SupplierManufacturer>(entity =>
        {
            entity.HasKey(e => e.SupplierManufacturerId).HasName("PK__Supplier__0D17CE7098B20D47");

            entity.HasIndex(e => new { e.SupplierId, e.ManufacturerId }, "UQ__Supplier__5BA537D449583BC9").IsUnique();

            entity.Property(e => e.SupplierManufacturerId).HasColumnName("supplier_manufacturerId");
            entity.Property(e => e.EndDate).HasColumnName("end_date");
            entity.Property(e => e.IsAuthorized)
                .HasDefaultValue(false)
                .HasColumnName("is_authorized");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.Notes)
                .HasMaxLength(255)
                .HasColumnName("notes");
            entity.Property(e => e.RelationshipType)
                .HasMaxLength(20)
                .HasColumnName("relationship_type");
            entity.Property(e => e.StartDate).HasColumnName("start_date");
            entity.Property(e => e.SupplierId).HasColumnName("supplierId");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.SupplierManufacturers)
                .HasForeignKey(d => d.ManufacturerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__SupplierM__manuf__5C6CB6D7");

            entity.HasOne(d => d.Supplier).WithMany(p => p.SupplierManufacturers)
                .HasForeignKey(d => d.SupplierId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__SupplierM__suppl__5B78929E");
        });

        modelBuilder.Entity<TaxRate>(entity =>
        {
            entity.HasKey(e => e.TaxRateId).HasName("PK__TaxRates__A67EC14FBC4C5428");

            entity.Property(e => e.TaxRateId).HasColumnName("tax_rateId");
            entity.Property(e => e.Description)
                .HasMaxLength(255)
                .HasColumnName("description");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.TaxName)
                .HasMaxLength(50)
                .HasColumnName("taxName");
            entity.Property(e => e.TaxRate1)
                .HasColumnType("decimal(5, 2)")
                .HasColumnName("tax_rate");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("PK__Users__1788CC4C1D146198");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.LastName).HasMaxLength(100);
            entity.Property(e => e.Role).HasMaxLength(50).HasColumnName("Role");
            entity.Property(e => e.IsDeleted)
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");

            entity.HasOne(d => d.IdentityUser).WithMany(p => p.Users)
                .HasForeignKey(d => d.IdentityUserId)
                .HasConstraintName("FK__Users__IdentityU__619B8048");

            entity.HasOne(d => d.Customer).WithMany(p => p.Users) // I should check if Customers has Users collection
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK_Users_Customers");
        });

        modelBuilder.Entity<VehicleModel>(entity =>
        {
            entity.HasKey(e => e.ModelId).HasName("PK__VehicleM__0215CC5908B64AD0");

            entity.Property(e => e.ModelId).HasColumnName("modelId");
            entity.Property(e => e.ManufacturerId).HasColumnName("ManufacturerId");
            entity.Property(e => e.ManufacturerOldId).HasColumnName("ManufacturerOldId");
            entity.Property(e => e.EngineType)
                .HasMaxLength(50)
                .HasColumnName("engine_type");
            entity.Property(e => e.FuelType)
                .HasMaxLength(50)
                .HasColumnName("fuel_type");
            entity.Property(e => e.GroupLabel).HasMaxLength(100);
            entity.Property(e => e.ModelName)
                .HasMaxLength(200)
                .HasColumnName("modelName");
            entity.Property(e => e.ModelOldId).HasColumnName("model_OldId");
            entity.Property(e => e.ModelYearFrom).HasColumnType("datetime");
            entity.Property(e => e.ModelYearTo).HasColumnType("datetime");
            entity.Property(e => e.ProductionYears)
                .HasMaxLength(20)
                .HasColumnName("production_years");
            entity.Property(e => e.Vin)
                .HasMaxLength(17)
                .HasColumnName("VIN");

            entity.Property(e => e.VehicleTypeId).HasColumnName("VehicleTypeId");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.EnginesSynced)
                .HasColumnName("EnginesSynced");

            entity.HasOne(d => d.Manufacturer).WithMany(p => p.VehicleModels)
                .HasForeignKey(d => d.ManufacturerId)
                .HasConstraintName("FK_VehicleModels_Manufacturers");

            entity.HasOne(d => d.VehicleType).WithMany()
                .HasForeignKey(d => d.VehicleTypeId)
                .HasConstraintName("FK_VehicleModels_VehicleTypes");
        });

        modelBuilder.Entity<VehicleType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__VehicleT__3213E83F880431E6");

            entity.HasIndex(e => e.IsActive, "IX_VehicleTypes_IsActive");

            entity.HasIndex(e => e.VehicleType1, "IX_VehicleTypes_vehicleType");

            entity.HasIndex(e => e.VehicleTypeEng, "IX_VehicleTypes_vehicleTypeEng");

            entity.HasIndex(e => e.VehicleTypeTr, "IX_VehicleTypes_vehicleTypeTr");

            entity.HasIndex(e => e.VehicleType1, "UQ__VehicleT__0ABC20FC9CD6A69E").IsUnique();

            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("updated_at");
            entity.Property(e => e.VehicleType1)
                .HasMaxLength(50)
                .HasColumnName("vehicleType");
            entity.Property(e => e.VehicleTypeEng)
                .HasMaxLength(100)
                .HasColumnName("vehicleTypeEng");
            entity.Property(e => e.VehicleTypeTr)
                .HasMaxLength(100)
                .HasColumnName("vehicleTypeTr");
            entity.Property(e => e.IsActive)
                .ValueGeneratedNever()
                .HasDefaultValue(true)
                .HasColumnName("is_active");
        });

        modelBuilder.Entity<VwUreticiDetay>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_UreticiDetay");

            entity.Property(e => e.ActiveProducts).HasColumnName("active_products");
            entity.Property(e => e.AvgRating)
                .HasColumnType("decimal(3, 2)")
                .HasColumnName("avg_rating");
            entity.Property(e => e.CompanyName).HasMaxLength(200);
            entity.Property(e => e.Country)
                .HasMaxLength(50)
                .HasColumnName("country");
            entity.Property(e => e.ManufacturerId).HasColumnName("manufacturerId");
            entity.Property(e => e.ShortName)
                .HasMaxLength(50)
                .HasColumnName("shortName");
            entity.Property(e => e.TaxNumber)
                .HasMaxLength(20)
                .HasColumnName("tax_number");
            entity.Property(e => e.TotalProducts).HasColumnName("total_products");
        });

        modelBuilder.Entity<RoleEntityPermission>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_RoleEntityPermissions");

            entity.ToTable("RoleEntityPermissions");

            entity.Property(e => e.EntityName).HasMaxLength(100);
            entity.Property(e => e.CanCreate).HasDefaultValue(false);
            entity.Property(e => e.CanRead).HasDefaultValue(false);
            entity.Property(e => e.CanUpdate).HasDefaultValue(false);
            entity.Property(e => e.CanDelete).HasDefaultValue(false);

            entity.HasOne(d => d.Role).WithMany()
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_RoleEntityPermissions_AuthRoles_RoleId");
        });

        modelBuilder.Entity<SupplierWarehouse>(entity =>
        {
            entity.HasKey(e => e.WarehouseId);
            entity.ToTable("SupplierWarehouses", "dbo");

            entity.Property(e => e.WarehouseId).HasColumnName("warehouseid");
            entity.Property(e => e.WarehouseName).HasColumnName("warehousename");
            entity.Property(e => e.Priority).HasColumnName("priority");
            entity.Property(e => e.IsActive).HasColumnName("isactive");
            entity.Property(e => e.AccountingCode).HasColumnName("accountingcode");
            entity.Property(e => e.SupplierId).HasColumnName("supplierid");
            entity.Property(e => e.CustomerId).HasColumnName("customerid");
            entity.Property(e => e.CreatedAt).HasColumnName("createdat");
            
            entity.HasOne(d => d.Supplier)
                .WithMany()
                .HasForeignKey(d => d.SupplierId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.Customer)
                .WithMany(p => p.SupplierWarehouses)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_SupplierWarehouses_Customers_CustomerId");
        });

        modelBuilder.Entity<SupplierWarehouseShelf>(entity =>
        {
            entity.HasKey(e => e.ShelfId);
            entity.ToTable("SupplierWarehouseShelves", "dbo");

            entity.Property(e => e.ShelfId).HasColumnName("shelfid");
            entity.Property(e => e.ShelfName).HasColumnName("shelfname");
            entity.Property(e => e.WarehouseId).HasColumnName("warehouseid");
            entity.Property(e => e.Priority1).HasColumnName("priority1");
            entity.Property(e => e.Priority2).HasColumnName("priority2");
            entity.Property(e => e.IsClosedToReservation).HasColumnName("isclosedtoreservation");
            entity.Property(e => e.IsActive).HasColumnName("isactive");
            entity.Property(e => e.CreatedAt).HasColumnName("createdat");

            entity.HasOne(d => d.Warehouse)
                .WithMany(p => p.Shelves)
                .HasForeignKey(d => d.WarehouseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Deleted)
            {
                // Check if the entity has an IsDeleted property
                var prop = entry.Entity.GetType().GetProperty("IsDeleted");
                if (prop != null)
                {
                    entry.State = EntityState.Modified;
                    prop.SetValue(entry.Entity, true);
                }
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // Global Query Filters for Soft Delete
        modelBuilder.Entity<Product>().HasQueryFilter(p => !p.IsDeleted);
        modelBuilder.Entity<User>().HasQueryFilter(u => !u.IsDeleted);
        modelBuilder.Entity<Customer>().HasQueryFilter(c => !c.IsDeleted);
        modelBuilder.Entity<Order>().HasQueryFilter(o => !o.IsDeleted);
        modelBuilder.Entity<Manufacturer>().HasQueryFilter(m => !m.IsDeleted);
        modelBuilder.Entity<Address>().HasQueryFilter(a => !a.IsDeleted);
        modelBuilder.Entity<DiscountBrand>().Property(e => e.ManufacturerId).HasColumnName("brandId");
        modelBuilder.Entity<ProductAnalogue>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("ProductAnalogues");

            entity.HasOne(d => d.SourceProduct)
                .WithMany()
                .HasForeignKey(d => d.SourceProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(d => d.TargetProduct)
                .WithMany()
                .HasForeignKey(d => d.TargetProductKey)
                .HasPrincipalKey(p => p.ProductKey)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.HasKey(e => e.TenantId);
            entity.ToTable("OurCustomers", "dbo");
        });

        // =========================================================================
        // MULTI-TENANT ŞEMA İZOLASYONU (TenantModelCacheKeyFactory ile dinamik)
        // =========================================================================
        var tenantSchema = CurrentTenantSchema;

        // 1. Yeni ERP tabloları TÜM kiracılarda kendi şemasında tam izole çalışır
        modelBuilder.Entity<ErpIntegrationConfig>().ToTable("ErpIntegrationConfigs", tenantSchema);
        modelBuilder.Entity<ErpProductMapping>().ToTable("ErpProductMappings", tenantSchema);
        modelBuilder.Entity<ErpSyncLog>().ToTable("ErpSyncLogs", tenantSchema);

        // 2. Yeni açılan tüm kurumsal kiracılar (deneme_velo_parts, sabanci_pilot vb.)
        //    operasyonel tablolarını tamamen kendi şemasında izole çalıştırır.
        //    (Mevcut canlı global_velo_parts'ın dbo'daki 3.078 Inventory / Users / Discounts
        //     verisi bakım penceresinde taşınana kadar kesintisiz korunur.)
        bool fullTenantIsolation = !string.Equals(tenantSchema, "dbo", StringComparison.OrdinalIgnoreCase)
                                && !string.Equals(tenantSchema, "global_velo_parts", StringComparison.OrdinalIgnoreCase);
        if (fullTenantIsolation)
        {
            modelBuilder.Entity<User>().ToTable("Users", tenantSchema);
            modelBuilder.Entity<Customer>().ToTable("Customers", tenantSchema);
            modelBuilder.Entity<CustomerAccount>().ToTable("CustomerAccounts", tenantSchema);
            modelBuilder.Entity<CustomerGroup>().ToTable("CustomerGroups", tenantSchema);
            modelBuilder.Entity<CustomerGroupPricing>().ToTable("CustomerGroupPricing", tenantSchema);
            modelBuilder.Entity<Order>().ToTable("Orders", tenantSchema);
            modelBuilder.Entity<OrderItem>().ToTable("OrderItems", tenantSchema);
            modelBuilder.Entity<Invoice>().ToTable("Invoices", tenantSchema);
            modelBuilder.Entity<AccountTransaction>().ToTable("AccountTransactions", tenantSchema);
            modelBuilder.Entity<Payment>().ToTable("Payments", tenantSchema);
            modelBuilder.Entity<Address>().ToTable("Addresses", tenantSchema);
            modelBuilder.Entity<Inventory>().ToTable("Inventory", tenantSchema);
            modelBuilder.Entity<SupplierWarehouse>().ToTable("SupplierWarehouses", tenantSchema);
            modelBuilder.Entity<SupplierWarehouseShelf>().ToTable("SupplierWarehouseShelves", tenantSchema);
            modelBuilder.Entity<Discount>().ToTable("Discounts", tenantSchema);
            modelBuilder.Entity<DiscountBrand>().ToTable("DiscountBrands", tenantSchema);
            modelBuilder.Entity<DiscountCategory>().ToTable("DiscountCategories", tenantSchema);
            modelBuilder.Entity<DiscountCustomerGroup>().ToTable("DiscountCustomerGroups", tenantSchema);
        }

        modelBuilder.Entity<CustomerTarget>(entity =>
        {
            entity.HasKey(e => e.TargetId).HasName("CustomerTargets_pkey");

            entity.ToTable("CustomerTargets");

            entity.Property(e => e.TargetId).HasColumnName("targetId");
            entity.Property(e => e.CustomerId).HasColumnName("customerId");
            entity.Property(e => e.Year).HasColumnName("year");
            entity.Property(e => e.TargetType)
                .HasMaxLength(50)
                .HasColumnName("target_type");

            entity.Property(e => e.Month1).HasColumnType("numeric(18, 4)").HasColumnName("month_1");
            entity.Property(e => e.Month2).HasColumnType("numeric(18, 4)").HasColumnName("month_2");
            entity.Property(e => e.Month3).HasColumnType("numeric(18, 4)").HasColumnName("month_3");
            entity.Property(e => e.Month4).HasColumnType("numeric(18, 4)").HasColumnName("month_4");
            entity.Property(e => e.Month5).HasColumnType("numeric(18, 4)").HasColumnName("month_5");
            entity.Property(e => e.Month6).HasColumnType("numeric(18, 4)").HasColumnName("month_6");
            entity.Property(e => e.Month7).HasColumnType("numeric(18, 4)").HasColumnName("month_7");
            entity.Property(e => e.Month8).HasColumnType("numeric(18, 4)").HasColumnName("month_8");
            entity.Property(e => e.Month9).HasColumnType("numeric(18, 4)").HasColumnName("month_9");
            entity.Property(e => e.Month10).HasColumnType("numeric(18, 4)").HasColumnName("month_10");
            entity.Property(e => e.Month11).HasColumnType("numeric(18, 4)").HasColumnName("month_11");
            entity.Property(e => e.Month12).HasColumnType("numeric(18, 4)").HasColumnName("month_12");

            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp")
                .HasColumnName("created_at");

            entity.HasOne(d => d.Customer).WithMany(p => p.CustomerTargets)
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("fk_customer");
        });

        modelBuilder.Entity<Country>(entity =>
        {
            entity.HasKey(e => e.CountryId).HasName("Countries_pkey");

            entity.ToTable("Countries");

            entity.Property(e => e.CountryId).HasColumnName("countryId");
            entity.Property(e => e.BinaryCode)
                .HasMaxLength(10)
                .HasColumnName("binaryCode");
            entity.Property(e => e.CountryName)
                .HasMaxLength(100)
                .HasColumnName("countryName");
        });

        modelBuilder.Entity<City>(entity =>
        {
            entity.HasKey(e => e.CityId).HasName("Cities_pkey");

            entity.ToTable("Cities");

            entity.Property(e => e.CityId).HasColumnName("cityId");
            entity.Property(e => e.CountryId).HasColumnName("countryId");
            entity.Property(e => e.CityName)
                .HasMaxLength(100)
                .HasColumnName("cityName");
            entity.Property(e => e.PlateNumber).HasColumnName("plateNumber");

            entity.HasOne(d => d.Country).WithMany(p => p.Cities)
                .HasForeignKey(d => d.CountryId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_country");
        });

        modelBuilder.Entity<District>(entity =>
        {
            entity.HasKey(e => e.DistrictId).HasName("Districts_pkey");

            entity.ToTable("Districts");

            entity.Property(e => e.DistrictId).HasColumnName("districtId");
            entity.Property(e => e.CityId).HasColumnName("cityId");
            entity.Property(e => e.DistrictName)
                .HasMaxLength(100)
                .HasColumnName("districtName");

            entity.HasOne(d => d.City).WithMany(p => p.Districts)
                .HasForeignKey(d => d.CityId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_city");
        });
    }
}

/// <summary>
/// EF Core model önbelleğini kiracı şemasına (CurrentTenantSchema) göre ayırır;
/// böylece her kiracı (global_velo_parts, deneme_velo_parts, vb.) kendi izole tablo haritasıyla çalışır.
/// </summary>
public sealed class TenantModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
        => context is ApplicationDbContext appCtx
            ? (context.GetType(), appCtx.CurrentTenantSchema, designTime)
            : (object)(context.GetType(), designTime);

    public object Create(DbContext context)
        => Create(context, false);
}
