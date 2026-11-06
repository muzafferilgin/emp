using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EMP.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AllSuppliers",
                columns: table => new
                {
                    SupplierId = table.Column<int>(type: "integer", nullable: false),
                    SupplierName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    SupplierMatchCode = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    SupplierLogoName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    S3Image = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    IsPopular = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "(getdate())"),
                    Street = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    City = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    PostalCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Phone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Website = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AllSuppliers", x => x.SupplierId);
                });

            migrationBuilder.CreateTable(
                name: "AuthRoles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedRoleName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AuthRole__3214EC07BA243C9D", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuthUsers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    SecurityStamp = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    PhoneNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AuthUser__3214EC07830919CA", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CashDesks",
                columns: table => new
                {
                    cashDeskId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cashDeskName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    opening_balance = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    current_balance = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashDesks", x => x.cashDeskId);
                });

            migrationBuilder.CreateTable(
                name: "CustomerGroups",
                columns: table => new
                {
                    groupId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    groupName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    discount_rate = table.Column<decimal>(type: "numeric(5,2)", nullable: true, defaultValue: 0m),
                    description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Customer__88C1034DB43061F7", x => x.groupId);
                });

            migrationBuilder.CreateTable(
                name: "DiscountCombinationRules",
                columns: table => new
                {
                    ruleId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ruleName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Discount__121C0661C764FE0B", x => x.ruleId);
                });

            migrationBuilder.CreateTable(
                name: "Discounts",
                columns: table => new
                {
                    discountId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    discount_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    discount_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    discount_value = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    discount_scope = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, defaultValue: "global"),
                    discount_priority = table.Column<int>(type: "integer", nullable: true, defaultValue: 1),
                    min_order_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    max_discount_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    max_usage_per_customer = table.Column<int>(type: "integer", nullable: true),
                    valid_from = table.Column<DateTime>(type: "datetime", nullable: true),
                    valid_to = table.Column<DateTime>(type: "datetime", nullable: true),
                    usage_limit = table.Column<int>(type: "integer", nullable: true),
                    used_count = table.Column<int>(type: "integer", nullable: true, defaultValue: 0),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true),
                    applicable_categories = table.Column<string>(type: "text", nullable: true),
                    applicable_products = table.Column<string>(type: "text", nullable: true),
                    customer_type_restriction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Discount__D2130A663123B685", x => x.discountId);
                });

            migrationBuilder.CreateTable(
                name: "ExchangeRates",
                columns: table => new
                {
                    rateId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    rate_value = table.Column<decimal>(type: "numeric(18,4)", nullable: false, defaultValue: 1m),
                    rate_date = table.Column<DateTime>(type: "datetime", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Exchange__5705EA1442985DAD", x => x.rateId);
                });

            migrationBuilder.CreateTable(
                name: "Manufacturers",
                columns: table => new
                {
                    manufacturerId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    manufacturerOldId = table.Column<int>(type: "integer", nullable: true),
                    CompanyName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LogoPath = table.Column<string>(type: "text", nullable: true),
                    is_popular = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    shortName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    VehicleTypeIds = table.Column<string>(type: "text", nullable: true),
                    tax_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    tax_office = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    website = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Telephone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    fax = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    country = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, defaultValue: "Türkiye"),
                    city = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    district = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Street = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PostalCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    is_approved = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    approval_date = table.Column<DateTime>(type: "datetime", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ModelsSynced = table.Column<bool>(type: "boolean", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    updated_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Manufact__02B553891FD5F4C0", x => x.manufacturerId);
                });

            migrationBuilder.CreateTable(
                name: "ProductCriteriaTypes",
                columns: table => new
                {
                    CriteriaTypeId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CriteriaName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__ProductC__824897A031082317", x => x.CriteriaTypeId);
                });

            migrationBuilder.CreateTable(
                name: "ProductGroups",
                columns: table => new
                {
                    GroupID = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ParentGroupID = table.Column<int>(type: "integer", nullable: true),
                    GroupName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    GroupCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__ProductG__149AF30A8271C18F", x => x.GroupID);
                    table.ForeignKey(
                        name: "FK__ProductGr__Paren__5AEE82B9",
                        column: x => x.ParentGroupID,
                        principalTable: "ProductGroups",
                        principalColumn: "GroupID");
                });

            migrationBuilder.CreateTable(
                name: "ProductTypes",
                columns: table => new
                {
                    ProTypeId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProTypeName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    VehicleTypes = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CategoryIds = table.Column<string>(type: "text", nullable: true),
                    externalTypeId = table.Column<int>(type: "integer", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductTypes", x => x.ProTypeId);
                });

            migrationBuilder.CreateTable(
                name: "SupplierSyncQueue",
                columns: table => new
                {
                    QueueId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BrandName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    PartNumber = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    IsSynced = table.Column<bool>(type: "boolean", nullable: false),
                    SyncedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ErrorMessage = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierSyncQueue", x => x.QueueId);
                });

            migrationBuilder.CreateTable(
                name: "TaxRates",
                columns: table => new
                {
                    tax_rateId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    taxName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    tax_rate = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__TaxRates__A67EC14FBC4C5428", x => x.tax_rateId);
                });

            migrationBuilder.CreateTable(
                name: "VehicleTypes",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    vehicleType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    vehicleTypeEng = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    vehicleTypeTr = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Desc = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    updated_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__VehicleT__3213E83F880431E6", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "AuthRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<int>(type: "integer", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AuthRole__3214EC07FDB8AB4E", x => x.Id);
                    table.ForeignKey(
                        name: "FK__AuthRoleC__RoleI__49C3F6B7",
                        column: x => x.RoleId,
                        principalTable: "AuthRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RoleEntityPermissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<int>(type: "integer", nullable: false),
                    EntityName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CanCreate = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    CanRead = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    CanUpdate = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    CanDelete = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleEntityPermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoleEntityPermissions_AuthRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AuthRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuthUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AuthUser__3214EC073388EC50", x => x.Id);
                    table.ForeignKey(
                        name: "FK__AuthUserC__UserI__46E78A0C",
                        column: x => x.UserId,
                        principalTable: "AuthUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuthUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ProviderKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AuthUser__2B2C5B52D9C1C5BD", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK__AuthUserL__UserI__440B1D61",
                        column: x => x.UserId,
                        principalTable: "AuthUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuthUserRoles",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    RoleId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AuthUser__AF2760AD8C548302", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK__AuthUserR__RoleI__412EB0B6",
                        column: x => x.RoleId,
                        principalTable: "AuthRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK__AuthUserR__UserI__403A8C7D",
                        column: x => x.UserId,
                        principalTable: "AuthUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuthUserTokens",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AuthUser__8CC49841FEB0193A", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK__AuthUserT__UserI__4CA06362",
                        column: x => x.UserId,
                        principalTable: "AuthUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Customers",
                columns: table => new
                {
                    customerId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    companyName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    groupId = table.Column<int>(type: "integer", nullable: true),
                    tax_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    tax_office = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    current_balance = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    credit_limit = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    account_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    preferred_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Customer__B611CB7D92AC8B69", x => x.customerId);
                    table.ForeignKey(
                        name: "FK__Customers__group__6B24EA82",
                        column: x => x.groupId,
                        principalTable: "CustomerGroups",
                        principalColumn: "groupId");
                });

            migrationBuilder.CreateTable(
                name: "DiscountCustomerGroups",
                columns: table => new
                {
                    discount_groupId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    discountId = table.Column<int>(type: "integer", nullable: true),
                    groupId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Discount__62FE06813F4D5B71", x => x.discount_groupId);
                    table.ForeignKey(
                        name: "FK__DiscountC__disco__5224328E",
                        column: x => x.discountId,
                        principalTable: "Discounts",
                        principalColumn: "discountId");
                    table.ForeignKey(
                        name: "FK__DiscountC__group__531856C7",
                        column: x => x.groupId,
                        principalTable: "CustomerGroups",
                        principalColumn: "groupId");
                });

            migrationBuilder.CreateTable(
                name: "DiscountBrands",
                columns: table => new
                {
                    discount_brandId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    discountId = table.Column<int>(type: "integer", nullable: true),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Discount__2DF0558325C30BF5", x => x.discount_brandId);
                    table.ForeignKey(
                        name: "FK_DiscountBrands_Manufacturers",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK__DiscountB__disco__4E53A1AA",
                        column: x => x.discountId,
                        principalTable: "Discounts",
                        principalColumn: "discountId");
                });

            migrationBuilder.CreateTable(
                name: "Engines",
                columns: table => new
                {
                    engineId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    manufacturerOldId = table.Column<int>(type: "integer", nullable: true),
                    engine_old_id = table.Column<int>(type: "integer", nullable: true),
                    engineCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    engPowerKwStart = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    engPowerKwUpto = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    engPowerPsStart = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    engPowerPsUpto = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    engCapacityCcmStart = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    engCapacityCcmUpto = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    engBore = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    engStroke = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    engNumberOfCylinders = table.Column<int>(type: "integer", nullable: true),
                    engNumberOfValves = table.Column<int>(type: "integer", nullable: true),
                    engineConstruction = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    fuelType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    fuelMixture = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    chargeType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    emissionNorm = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    cylinderConstruction = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    engineManagement = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    productionPeriod = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Engines", x => x.engineId);
                    table.ForeignKey(
                        name: "FK_Engines_Manufacturers",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                });

            migrationBuilder.CreateTable(
                name: "ManufacturerContacts",
                columns: table => new
                {
                    contactId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    fullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    position = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    mobile = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    is_primary = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    notes = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Manufact__7121FD35F98E9BF4", x => x.contactId);
                    table.ForeignKey(
                        name: "FK__Manufactu__manuf__4D2A7347",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ManufacturerDocuments",
                columns: table => new
                {
                    documentId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    Tecdoc = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    document_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    documentName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    document_path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    upload_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    valid_until = table.Column<DateOnly>(type: "date", nullable: true),
                    is_approved = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    notes = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Manufact__EFAAAD850DB16A92", x => x.documentId);
                    table.ForeignKey(
                        name: "FK__Manufactu__manuf__52E34C9D",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ManufacturerStats",
                columns: table => new
                {
                    statId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    manufacturerId = table.Column<int>(type: "integer", nullable: false),
                    total_products = table.Column<int>(type: "integer", nullable: true, defaultValue: 0),
                    active_products = table.Column<int>(type: "integer", nullable: true, defaultValue: 0),
                    avg_rating = table.Column<decimal>(type: "numeric(3,2)", nullable: true, defaultValue: 0m),
                    total_ratings = table.Column<int>(type: "integer", nullable: true, defaultValue: 0),
                    last_updated = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Manufact__A869F5EBD41518A5", x => x.statId);
                    table.ForeignKey(
                        name: "FK__Manufactu__manuf__7167D3BD",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    categoryId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    categoryNameEng = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    categoryNameTR = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    category_image_url = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    parent_categoryId = table.Column<int>(type: "integer", nullable: true),
                    level = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    slug = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    default_tax_rateId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Categori__23CAF1D8A0D92F46", x => x.categoryId);
                    table.ForeignKey(
                        name: "FK__Categorie__defau__571DF1D5",
                        column: x => x.default_tax_rateId,
                        principalTable: "TaxRates",
                        principalColumn: "tax_rateId");
                });

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    productId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProTypeId = table.Column<int>(type: "integer", nullable: true),
                    productName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    proDescription = table.Column<string>(type: "text", nullable: true),
                    quantityInStock = table.Column<int>(type: "integer", nullable: true),
                    base_price = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 100m),
                    base_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    tax_rateId = table.Column<int>(type: "integer", nullable: true),
                    CategoryIds = table.Column<string>(type: "text", nullable: true),
                    groupId = table.Column<int>(type: "integer", nullable: true),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    AllSupplierId = table.Column<int>(type: "integer", nullable: true),
                    brandName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    productNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CleanedProductNumber = table.Column<string>(type: "text", nullable: true),
                    product_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    productGroup = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    productGroupDescription = table.Column<string>(type: "text", nullable: true),
                    packagingUnit = table.Column<int>(type: "integer", nullable: true),
                    quantityPerPackagingUnit = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    ean_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_accessory = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    ratingStars = table.Column<int>(type: "integer", nullable: true, defaultValue: 0),
                    ratingCounts = table.Column<int>(type: "integer", nullable: true),
                    avg_rating = table.Column<decimal>(type: "numeric(3,2)", nullable: true, defaultValue: 0m),
                    total_ratings = table.Column<int>(type: "integer", nullable: true, defaultValue: 0),
                    QuantityUnit = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Products__2D10D16A2FAE32AF", x => x.productId);
                    table.UniqueConstraint("AK_Products_product_key", x => x.product_key);
                    table.ForeignKey(
                        name: "FK_Products_AllSuppliers_AllSupplierId",
                        column: x => x.AllSupplierId,
                        principalTable: "AllSuppliers",
                        principalColumn: "SupplierId");
                    table.ForeignKey(
                        name: "FK_Products_Manufacturers",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK_Products_ProductGroups",
                        column: x => x.groupId,
                        principalTable: "ProductGroups",
                        principalColumn: "GroupID");
                    table.ForeignKey(
                        name: "FK_Products_ProductTypes",
                        column: x => x.ProTypeId,
                        principalTable: "ProductTypes",
                        principalColumn: "ProTypeId");
                    table.ForeignKey(
                        name: "FK__Products__tax_ra__59FA5E80",
                        column: x => x.tax_rateId,
                        principalTable: "TaxRates",
                        principalColumn: "tax_rateId");
                });

            migrationBuilder.CreateTable(
                name: "VehicleModels",
                columns: table => new
                {
                    modelId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    model_OldId = table.Column<int>(type: "integer", nullable: true),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    manufacturerOldId = table.Column<int>(type: "integer", nullable: true),
                    ModelIndex = table.Column<int>(type: "integer", nullable: true),
                    modelName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    GroupLabel = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    VIN = table.Column<string>(type: "character varying(17)", maxLength: 17, nullable: true),
                    engine_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    fuel_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    production_years = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ModelYearFrom = table.Column<DateTime>(type: "datetime", nullable: true),
                    ModelYearTo = table.Column<DateTime>(type: "datetime", nullable: true),
                    VehicleTypeId = table.Column<int>(type: "integer", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    EnginesSynced = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__VehicleM__0215CC5908B64AD0", x => x.modelId);
                    table.ForeignKey(
                        name: "FK_VehicleModels_Manufacturers",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK_VehicleModels_VehicleTypes",
                        column: x => x.VehicleTypeId,
                        principalTable: "VehicleTypes",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "Addresses",
                columns: table => new
                {
                    addressId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    customerId = table.Column<int>(type: "integer", nullable: true),
                    address_Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    address_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, defaultValue: "both"),
                    fullName = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FaxNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CellPhone = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    HomePhone = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    Extension = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    address_line1 = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    address_line2 = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    city = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    district = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    postal_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    is_default = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Addresse__26A111AD87CDD2C4", x => x.addressId);
                    table.ForeignKey(
                        name: "FK__Addresses__custo__70DDC3D8",
                        column: x => x.customerId,
                        principalTable: "Customers",
                        principalColumn: "customerId");
                });

            migrationBuilder.CreateTable(
                name: "CustomerAccounts",
                columns: table => new
                {
                    accountId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    customerId = table.Column<int>(type: "integer", nullable: true),
                    current_balance = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    credit_limit = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    last_updated = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Customer__F267251EB069D4DC", x => x.accountId);
                    table.ForeignKey(
                        name: "FK_CustomerAccount_Customer",
                        column: x => x.customerId,
                        principalTable: "Customers",
                        principalColumn: "customerId");
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    IdentityUserId = table.Column<int>(type: "integer", nullable: true),
                    CustomerId = table.Column<int>(type: "integer", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Users__1788CC4C1D146198", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_Users_Customers",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "customerId");
                    table.ForeignKey(
                        name: "FK__Users__IdentityU__619B8048",
                        column: x => x.IdentityUserId,
                        principalTable: "AuthUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DiscountCategories",
                columns: table => new
                {
                    discount_categoryId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    discountId = table.Column<int>(type: "integer", nullable: true),
                    categoryId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Discount__B67EDA0E670F3AAC", x => x.discount_categoryId);
                    table.ForeignKey(
                        name: "FK__DiscountC__categ__4B7734FF",
                        column: x => x.categoryId,
                        principalTable: "Categories",
                        principalColumn: "categoryId");
                    table.ForeignKey(
                        name: "FK__DiscountC__disco__4A8310C6",
                        column: x => x.discountId,
                        principalTable: "Discounts",
                        principalColumn: "discountId");
                });

            migrationBuilder.CreateTable(
                name: "ManufacturerCategories",
                columns: table => new
                {
                    manufacturer_categoryId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    manufacturerId = table.Column<int>(type: "integer", nullable: false),
                    Tecdoc = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    categoryId = table.Column<int>(type: "integer", nullable: false),
                    is_specialized = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    notes = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Manufact__FB3A6077CCA73815", x => x.manufacturer_categoryId);
                    table.ForeignKey(
                        name: "FK__Manufactu__categ__6225902D",
                        column: x => x.categoryId,
                        principalTable: "Categories",
                        principalColumn: "categoryId");
                    table.ForeignKey(
                        name: "FK__Manufactu__manuf__61316BF4",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                });

            migrationBuilder.CreateTable(
                name: "Articles",
                columns: table => new
                {
                    ArticleId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductKey = table.Column<string>(type: "character varying(200)", nullable: true),
                    GenericArticleID = table.Column<int>(type: "integer", nullable: true),
                    ArticleNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    productTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    productSubTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    InStock = table.Column<int>(type: "integer", nullable: true),
                    imageCount = table.Column<int>(type: "integer", nullable: true),
                    SpecificationsCount = table.Column<int>(type: "integer", nullable: true),
                    SupplierId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Articles__9C6270E8B8D9371D", x => x.ArticleId);
                    table.ForeignKey(
                        name: "FK_Articles_AllSuppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "AllSuppliers",
                        principalColumn: "SupplierId");
                    table.ForeignKey(
                        name: "FK_Articles_Products_Key",
                        column: x => x.ProductKey,
                        principalTable: "Products",
                        principalColumn: "product_key",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CustomerGroupPricing",
                columns: table => new
                {
                    group_pricingId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    product_key = table.Column<string>(type: "character varying(200)", nullable: true),
                    groupId = table.Column<int>(type: "integer", nullable: true),
                    price = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 100m),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    min_quantity = table.Column<int>(type: "integer", nullable: true, defaultValue: 1),
                    valid_from = table.Column<DateTime>(type: "datetime", nullable: false),
                    valid_to = table.Column<DateTime>(type: "datetime", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Customer__B597F1865E757BF1", x => x.group_pricingId);
                    table.ForeignKey(
                        name: "FK__CustomerG__group__282DF8C2",
                        column: x => x.groupId,
                        principalTable: "CustomerGroups",
                        principalColumn: "groupId");
                    table.ForeignKey(
                        name: "FK__CustomerG__produ__2739D489",
                        column: x => x.product_key,
                        principalTable: "Products",
                        principalColumn: "product_key");
                });

            migrationBuilder.CreateTable(
                name: "OEMNumbers",
                columns: table => new
                {
                    oemId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    oem_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    product_key = table.Column<string>(type: "character varying(200)", nullable: true),
                    Tecdoc = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ECENorm = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    VINTo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    WVANumber = table.Column<int>(type: "integer", nullable: true),
                    Barkod = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    manufacturer = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ReferenceInfo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SearchLevel = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ReferenceType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    CleanedOemNumber = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__OEMNumbe__8F40CDF5CE641FD8", x => x.oemId);
                    table.ForeignKey(
                        name: "FK_OEMNumbers_Manufacturers",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK_OEMNumbers_Products_Key",
                        column: x => x.product_key,
                        principalTable: "Products",
                        principalColumn: "product_key");
                });

            migrationBuilder.CreateTable(
                name: "ProductAnalogues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SourceProductKey = table.Column<string>(type: "character varying(200)", nullable: false),
                    TargetProductKey = table.Column<string>(type: "character varying(200)", nullable: false),
                    MatchConfidence = table.Column<decimal>(type: "numeric", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductAnalogues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductAnalogues_Products_SourceProductKey",
                        column: x => x.SourceProductKey,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK_ProductAnalogues_Products_TargetProductKey",
                        column: x => x.TargetProductKey,
                        principalTable: "Products",
                        principalColumn: "product_key");
                });

            migrationBuilder.CreateTable(
                name: "ProductCriteriaValues",
                columns: table => new
                {
                    ProductKey = table.Column<string>(type: "character varying(200)", nullable: false),
                    CriteriaTypeId = table.Column<int>(type: "integer", nullable: false),
                    CriteriaValue = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductCriteriaValues", x => new { x.ProductKey, x.CriteriaTypeId });
                    table.ForeignKey(
                        name: "FK_ProductCriteriaValues_CriteriaType",
                        column: x => x.CriteriaTypeId,
                        principalTable: "ProductCriteriaTypes",
                        principalColumn: "CriteriaTypeId");
                    table.ForeignKey(
                        name: "FK_ProductCriteriaValues_Products_Key",
                        column: x => x.ProductKey,
                        principalTable: "Products",
                        principalColumn: "product_key",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Vehicles",
                columns: table => new
                {
                    vehicleId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    manufacturerOldId = table.Column<int>(type: "integer", nullable: true),
                    modelId = table.Column<int>(type: "integer", nullable: true),
                    model_oldId = table.Column<int>(type: "integer", nullable: true),
                    vehicle_oldId = table.Column<int>(type: "integer", nullable: true),
                    EngineId = table.Column<int>(type: "integer", nullable: true),
                    eShortName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    engine_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    fuel_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    power_kw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    power_ps = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    production_period = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    GroupLabel = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    body_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    brake_system = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    capacity_tech = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    capacity_tax = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    construction_interval_start = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    construction_interval_end = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    catalysator_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    drive_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    engine_desc = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    number_of_cylinders = table.Column<int>(type: "integer", nullable: true),
                    number_of_valves = table.Column<int>(type: "integer", nullable: true),
                    vin = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicles", x => x.vehicleId);
                    table.ForeignKey(
                        name: "FK_Vehicles_Engines",
                        column: x => x.EngineId,
                        principalTable: "Engines",
                        principalColumn: "engineId");
                    table.ForeignKey(
                        name: "FK_Vehicles_Manufacturers",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK_Vehicles_Models",
                        column: x => x.modelId,
                        principalTable: "VehicleModels",
                        principalColumn: "modelId");
                });

            migrationBuilder.CreateTable(
                name: "AllImages",
                columns: table => new
                {
                    imageId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    product_key = table.Column<string>(type: "character varying(200)", nullable: true),
                    allSupplierId = table.Column<int>(type: "integer", nullable: true),
                    userId = table.Column<int>(type: "integer", nullable: true),
                    image_url = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    display_order = table.Column<int>(type: "integer", nullable: true, defaultValue: 0),
                    S3Url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MediaType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AllImage__336E9B5556E6043E", x => x.imageId);
                    table.ForeignKey(
                        name: "FK_AllImages_AllSuppliers",
                        column: x => x.allSupplierId,
                        principalTable: "AllSuppliers",
                        principalColumn: "SupplierId");
                    table.ForeignKey(
                        name: "FK_AllImages_Products_Key",
                        column: x => x.product_key,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK__AllImages__userI__4959E263",
                        column: x => x.userId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "Carts",
                columns: table => new
                {
                    cart_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    updated_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    is_active = table.Column<bool>(type: "boolean", nullable: true, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Carts__415B03B861B85594", x => x.cart_id);
                    table.ForeignKey(
                        name: "FK__Carts__userId__32767D0B",
                        column: x => x.user_id,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "Employees",
                columns: table => new
                {
                    EmployeeId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    addressId = table.Column<int>(type: "integer", nullable: true),
                    Department = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Salary = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    Notes = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    customerId = table.Column<int>(type: "integer", nullable: true),
                    userId = table.Column<int>(type: "integer", nullable: true),
                    groupId = table.Column<int>(type: "integer", nullable: true),
                    managerId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Employee__7AD04F11B2B11EB6", x => x.EmployeeId);
                    table.ForeignKey(
                        name: "FK_Employees_Employees_ManagerId",
                        column: x => x.managerId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK__Employees__addre__778AC167",
                        column: x => x.addressId,
                        principalTable: "Addresses",
                        principalColumn: "addressId");
                    table.ForeignKey(
                        name: "FK__Employees__custo__75A278F5",
                        column: x => x.customerId,
                        principalTable: "Customers",
                        principalColumn: "customerId");
                    table.ForeignKey(
                        name: "FK__Employees__group__74AE54BC",
                        column: x => x.groupId,
                        principalTable: "CustomerGroups",
                        principalColumn: "groupId");
                    table.ForeignKey(
                        name: "FK__Employees__userI__76969D2E",
                        column: x => x.userId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "ManufacturerRatings",
                columns: table => new
                {
                    ratingId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    manufacturerId = table.Column<int>(type: "integer", nullable: false),
                    userId = table.Column<int>(type: "integer", nullable: false),
                    rating = table.Column<byte>(type: "smallint", nullable: false),
                    rating_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    comments = table.Column<string>(type: "text", nullable: true),
                    rating_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    is_approved = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Manufact__2D290CA9FD8B418E", x => x.ratingId);
                    table.ForeignKey(
                        name: "FK__Manufactu__manuf__68D28DBC",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK__Manufactu__userI__69C6B1F5",
                        column: x => x.userId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "Orders",
                columns: table => new
                {
                    orderId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    userId = table.Column<int>(type: "integer", nullable: true),
                    order_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    subtotal_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    tax_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    total_discount = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    paid_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    exchange_rate = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 10m),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, defaultValue: "Pending"),
                    SalesChannel = table.Column<string>(type: "text", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    invoiceId = table.Column<int>(type: "integer", nullable: true),
                    billing_addressId = table.Column<int>(type: "integer", nullable: true),
                    shipping_addressId = table.Column<int>(type: "integer", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Orders__0809335D39BBC114", x => x.orderId);
                    table.ForeignKey(
                        name: "FK__Orders__billing___6166761E",
                        column: x => x.billing_addressId,
                        principalTable: "Addresses",
                        principalColumn: "addressId");
                    table.ForeignKey(
                        name: "FK__Orders__shipping__625A9A57",
                        column: x => x.shipping_addressId,
                        principalTable: "Addresses",
                        principalColumn: "addressId");
                    table.ForeignKey(
                        name: "FK__Orders__userId__607251E5",
                        column: x => x.userId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "PriceHistory",
                columns: table => new
                {
                    price_historyId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    product_key = table.Column<string>(type: "character varying(200)", nullable: true),
                    old_price = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    new_price = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    change_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    changed_by = table.Column<int>(type: "integer", nullable: true),
                    reason = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__PriceHis__194E931DF2CE6DA2", x => x.price_historyId);
                    table.ForeignKey(
                        name: "FK__PriceHist__chang__3E1D39E1",
                        column: x => x.changed_by,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK__PriceHist__produ__3D2915A8",
                        column: x => x.product_key,
                        principalTable: "Products",
                        principalColumn: "product_key");
                });

            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    supplierId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    userId = table.Column<int>(type: "integer", nullable: true),
                    supplierName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    contact_email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    tax_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    supplier_logo_url = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    preferred_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Supplier__DB8E62ED1D4A7913", x => x.supplierId);
                    table.ForeignKey(
                        name: "FK__Suppliers__userI__7C4F7684",
                        column: x => x.userId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ProductVehicleCompat",
                columns: table => new
                {
                    compatId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductKey = table.Column<string>(type: "character varying(200)", nullable: true),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    modelId = table.Column<int>(type: "integer", nullable: true),
                    engineId = table.Column<int>(type: "integer", nullable: true),
                    Tecdoc = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    compatibility_notes = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__ProductV__862F76F6D411EF8B", x => x.compatId);
                    table.ForeignKey(
                        name: "FK_ProductVehicleCompat_Manufacturers",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK_ProductVehicleCompat_Products_Key",
                        column: x => x.ProductKey,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK__ProductVe__engin__30C33EC3",
                        column: x => x.engineId,
                        principalTable: "Vehicles",
                        principalColumn: "vehicleId");
                    table.ForeignKey(
                        name: "FK__ProductVe__model__2FCF1A8A",
                        column: x => x.modelId,
                        principalTable: "VehicleModels",
                        principalColumn: "modelId");
                });

            migrationBuilder.CreateTable(
                name: "CartItems",
                columns: table => new
                {
                    cart_item_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cart_id = table.Column<int>(type: "integer", nullable: true),
                    product_key = table.Column<string>(type: "character varying(200)", nullable: true),
                    quantity = table.Column<int>(type: "integer", nullable: true, defaultValue: 1),
                    unit_price = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    tax_rate = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    exchange_rate = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 10m),
                    added_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    updated_at = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__CartItem__C926F9289D5376EB", x => x.cart_item_id);
                    table.ForeignKey(
                        name: "FK_CartItems_Products_Key",
                        column: x => x.product_key,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK__CartItems__cartI__3A179ED3",
                        column: x => x.cart_id,
                        principalTable: "Carts",
                        principalColumn: "cart_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    invoiceId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    orderId = table.Column<int>(type: "integer", nullable: true),
                    userId = table.Column<int>(type: "integer", nullable: true),
                    issue_date = table.Column<DateOnly>(type: "date", nullable: true),
                    due_date = table.Column<DateOnly>(type: "date", nullable: true),
                    subtotal_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    tax_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    total_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    exchange_rate = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 10m),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, defaultValue: "odenmedi")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Invoices__1252416CE89A67DA", x => x.invoiceId);
                    table.ForeignKey(
                        name: "FK__Invoices__orderI__13F1F5EB",
                        column: x => x.orderId,
                        principalTable: "Orders",
                        principalColumn: "orderId");
                    table.ForeignKey(
                        name: "FK__Invoices__userId__14E61A24",
                        column: x => x.userId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "OrderItems",
                columns: table => new
                {
                    order_itemId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    orderId = table.Column<int>(type: "integer", nullable: true),
                    product_key = table.Column<string>(type: "character varying(200)", nullable: true),
                    quantity = table.Column<int>(type: "integer", nullable: true),
                    unit_price = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    tax_rate = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    tax_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    total_price = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    discount_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    applied_discounts = table.Column<string>(type: "text", nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    exchange_rate = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 10m)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__OrderIte__1395FB938ED5AE61", x => x.order_itemId);
                    table.ForeignKey(
                        name: "FK_OrderItems_Products_Key",
                        column: x => x.product_key,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK__OrderItem__order__681373AD",
                        column: x => x.orderId,
                        principalTable: "Orders",
                        principalColumn: "orderId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    paymentId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    orderId = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    exchange_rate = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 10m),
                    payment_method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    payment_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, defaultValue: "bekliyor"),
                    transactionId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    notes = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Payments__A0D9EFC67D6FE630", x => x.paymentId);
                    table.ForeignKey(
                        name: "FK__Payments__orderI__0C50D423",
                        column: x => x.orderId,
                        principalTable: "Orders",
                        principalColumn: "orderId");
                });

            migrationBuilder.CreateTable(
                name: "ProductReviews",
                columns: table => new
                {
                    reviewId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductKey = table.Column<string>(type: "character varying(200)", nullable: true),
                    userId = table.Column<int>(type: "integer", nullable: true),
                    orderId = table.Column<int>(type: "integer", nullable: true),
                    rating = table.Column<byte>(type: "smallint", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    comment = table.Column<string>(type: "text", nullable: true),
                    review_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    is_approved = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    helpful_count = table.Column<int>(type: "integer", nullable: true, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__ProductR__2ECD6E048B969086", x => x.reviewId);
                    table.ForeignKey(
                        name: "FK__ProductRe__order__2CBDA3B5",
                        column: x => x.orderId,
                        principalTable: "Orders",
                        principalColumn: "orderId");
                    table.ForeignKey(
                        name: "FK__ProductRe__produ__2AD55B43",
                        column: x => x.ProductKey,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK__ProductRe__userI__2BC97F7C",
                        column: x => x.userId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "Shipments",
                columns: table => new
                {
                    shipmentId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    orderId = table.Column<int>(type: "integer", nullable: true),
                    tracking_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    shipping_company = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    shipping_date = table.Column<DateTime>(type: "datetime", nullable: true),
                    estimated_delivery_date = table.Column<DateTime>(type: "datetime", nullable: true),
                    actual_delivery_date = table.Column<DateTime>(type: "datetime", nullable: true),
                    shipping_cost = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 0m),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, defaultValue: "hazırlanıyor"),
                    notes = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Shipment__47217801DA7267D3", x => x.shipmentId);
                    table.ForeignKey(
                        name: "FK__Shipments__order__74794A92",
                        column: x => x.orderId,
                        principalTable: "Orders",
                        principalColumn: "orderId");
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrders",
                columns: table => new
                {
                    purchase_orderId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplierId = table.Column<int>(type: "integer", nullable: true),
                    order_date = table.Column<DateOnly>(type: "date", nullable: true),
                    expected_delivery_date = table.Column<DateOnly>(type: "date", nullable: true),
                    total_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    exchange_rate_to_try = table.Column<decimal>(type: "numeric(18,8)", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Purchase__CD33FA7FEB4E7EDC", x => x.purchase_orderId);
                    table.ForeignKey(
                        name: "FK__PurchaseO__suppl__2057CCD0",
                        column: x => x.supplierId,
                        principalTable: "Suppliers",
                        principalColumn: "supplierId");
                });

            migrationBuilder.CreateTable(
                name: "StockMovements",
                columns: table => new
                {
                    movementId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductKey = table.Column<string>(type: "character varying(200)", nullable: true),
                    supplierId = table.Column<int>(type: "integer", nullable: true),
                    CustomerId = table.Column<int>(type: "integer", nullable: true),
                    PaymentMethod = table.Column<string>(type: "text", nullable: true),
                    movement_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    quantity = table.Column<int>(type: "integer", nullable: true),
                    unit_cost = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    exchange_rate = table.Column<decimal>(type: "numeric(18,4)", nullable: true, defaultValue: 10m),
                    previous_stock = table.Column<int>(type: "integer", nullable: true),
                    new_stock = table.Column<int>(type: "integer", nullable: true),
                    movement_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())"),
                    related_orderId = table.Column<int>(type: "integer", nullable: true),
                    notes = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__StockMov__B9977ED88664362A", x => x.movementId);
                    table.ForeignKey(
                        name: "FK__StockMove__produ__7B264821",
                        column: x => x.ProductKey,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK__StockMove__relat__7D0E9093",
                        column: x => x.related_orderId,
                        principalTable: "Orders",
                        principalColumn: "orderId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK__StockMove__suppl__7C1A6C5A",
                        column: x => x.supplierId,
                        principalTable: "Suppliers",
                        principalColumn: "supplierId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SupplierManufacturers",
                columns: table => new
                {
                    supplier_manufacturerId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplierId = table.Column<int>(type: "integer", nullable: false),
                    manufacturerId = table.Column<int>(type: "integer", nullable: false),
                    is_authorized = table.Column<bool>(type: "boolean", nullable: true, defaultValue: false),
                    relationship_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    notes = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Supplier__0D17CE7098B20D47", x => x.supplier_manufacturerId);
                    table.ForeignKey(
                        name: "FK__SupplierM__manuf__5C6CB6D7",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK__SupplierM__suppl__5B78929E",
                        column: x => x.supplierId,
                        principalTable: "Suppliers",
                        principalColumn: "supplierId");
                });

            migrationBuilder.CreateTable(
                name: "SupplierWarehouses",
                columns: table => new
                {
                    WarehouseId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WarehouseName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    AccountingCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SupplierId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierWarehouses", x => x.WarehouseId);
                    table.ForeignKey(
                        name: "FK_SupplierWarehouses_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "supplierId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "DiscountApplications",
                columns: table => new
                {
                    applicationId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    discountId = table.Column<int>(type: "integer", nullable: true),
                    orderId = table.Column<int>(type: "integer", nullable: true),
                    order_itemId = table.Column<int>(type: "integer", nullable: true),
                    applied_value = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    application_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Discount__79FDB1CFF7832146", x => x.applicationId);
                    table.ForeignKey(
                        name: "FK__DiscountA__disco__6CD828CA",
                        column: x => x.discountId,
                        principalTable: "Discounts",
                        principalColumn: "discountId");
                    table.ForeignKey(
                        name: "FK__DiscountA__order__6DCC4D03",
                        column: x => x.orderId,
                        principalTable: "Orders",
                        principalColumn: "orderId");
                    table.ForeignKey(
                        name: "FK__DiscountA__order__6EC0713C",
                        column: x => x.order_itemId,
                        principalTable: "OrderItems",
                        principalColumn: "order_itemId");
                });

            migrationBuilder.CreateTable(
                name: "AccountTransactions",
                columns: table => new
                {
                    transactionId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    accountId = table.Column<int>(type: "integer", nullable: true),
                    invoiceId = table.Column<int>(type: "integer", nullable: true),
                    paymentId = table.Column<int>(type: "integer", nullable: true),
                    StockMovementId = table.Column<int>(type: "integer", nullable: true),
                    transaction_type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    description = table.Column<string>(type: "text", nullable: true),
                    transaction_date = table.Column<DateTime>(type: "datetime", nullable: true, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__AccountT__9B57CF7280B70568", x => x.transactionId);
                    table.ForeignKey(
                        name: "FK__AccountTr__accou__1A9EF37A",
                        column: x => x.accountId,
                        principalTable: "CustomerAccounts",
                        principalColumn: "accountId");
                    table.ForeignKey(
                        name: "FK__AccountTr__invoi__1B9317B3",
                        column: x => x.invoiceId,
                        principalTable: "Invoices",
                        principalColumn: "invoiceId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK__AccountTr__payme__1C873BEC",
                        column: x => x.paymentId,
                        principalTable: "Payments",
                        principalColumn: "paymentId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "CashTransactions",
                columns: table => new
                {
                    TransactionId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CashDeskId = table.Column<int>(type: "integer", nullable: false),
                    TransactionDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    TransactionType = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    PaymentId = table.Column<int>(type: "integer", nullable: true),
                    OrderId = table.Column<int>(type: "integer", nullable: true),
                    StockMovementId = table.Column<int>(type: "integer", nullable: true),
                    ReferenceType = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashTransactions", x => x.TransactionId);
                    table.ForeignKey(
                        name: "FK_CashTransactions_CashDesks_CashDeskId",
                        column: x => x.CashDeskId,
                        principalTable: "CashDesks",
                        principalColumn: "cashDeskId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CashTransactions_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "paymentId");
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrderItems",
                columns: table => new
                {
                    itemId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    purchase_orderId = table.Column<int>(type: "integer", nullable: true),
                    ProductKey = table.Column<string>(type: "character varying(200)", nullable: true),
                    quantity = table.Column<int>(type: "integer", nullable: true),
                    unit_cost = table.Column<decimal>(type: "numeric(18,4)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Purchase__56A128AA6A1B8324", x => x.itemId);
                    table.ForeignKey(
                        name: "FK__PurchaseO__produ__24285DB4",
                        column: x => x.ProductKey,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK__PurchaseO__purch__2334397B",
                        column: x => x.purchase_orderId,
                        principalTable: "PurchaseOrders",
                        principalColumn: "purchase_orderId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierWarehouseShelves",
                columns: table => new
                {
                    ShelfId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ShelfName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    WarehouseId = table.Column<int>(type: "integer", nullable: false),
                    Priority1 = table.Column<int>(type: "integer", nullable: false),
                    Priority2 = table.Column<int>(type: "integer", nullable: false),
                    IsClosedToReservation = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierWarehouseShelves", x => x.ShelfId);
                    table.ForeignKey(
                        name: "FK_SupplierWarehouseShelves_SupplierWarehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "SupplierWarehouses",
                        principalColumn: "WarehouseId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Inventory",
                columns: table => new
                {
                    inventoryId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    product_key = table.Column<string>(type: "character varying(200)", nullable: true),
                    supplierId = table.Column<int>(type: "integer", nullable: true),
                    stock_quantity = table.Column<int>(type: "integer", nullable: true, defaultValue: 0),
                    reorder_level = table.Column<int>(type: "integer", nullable: true, defaultValue: 10),
                    location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    cost_price = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    cost_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, defaultValue: "TRY"),
                    manufacturerId = table.Column<int>(type: "integer", nullable: true),
                    WarehouseId = table.Column<int>(type: "integer", nullable: true),
                    ShelfId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Inventor__C4B7BC0274FE2A5F", x => x.inventoryId);
                    table.ForeignKey(
                        name: "FK_Inventory_Manufacturers",
                        column: x => x.manufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "manufacturerId");
                    table.ForeignKey(
                        name: "FK_Inventory_SupplierWarehouseShelves",
                        column: x => x.ShelfId,
                        principalTable: "SupplierWarehouseShelves",
                        principalColumn: "ShelfId");
                    table.ForeignKey(
                        name: "FK_Inventory_SupplierWarehouses",
                        column: x => x.WarehouseId,
                        principalTable: "SupplierWarehouses",
                        principalColumn: "WarehouseId");
                    table.ForeignKey(
                        name: "FK__Inventory__produ__37703C52",
                        column: x => x.product_key,
                        principalTable: "Products",
                        principalColumn: "product_key");
                    table.ForeignKey(
                        name: "FK__Inventory__suppl__3864608B",
                        column: x => x.supplierId,
                        principalTable: "Suppliers",
                        principalColumn: "supplierId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_accountId",
                table: "AccountTransactions",
                column: "accountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_invoiceId",
                table: "AccountTransactions",
                column: "invoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_paymentId",
                table: "AccountTransactions",
                column: "paymentId");

            migrationBuilder.CreateIndex(
                name: "IX_Addresses_customerId",
                table: "Addresses",
                column: "customerId");

            migrationBuilder.CreateIndex(
                name: "IX_AllImages_allSupplierId",
                table: "AllImages",
                column: "allSupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_AllImages_product_key",
                table: "AllImages",
                column: "product_key");

            migrationBuilder.CreateIndex(
                name: "IX_AllImages_userId",
                table: "AllImages",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_ProductKey",
                table: "Articles",
                column: "ProductKey");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_SupplierId",
                table: "Articles",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthRoleClaims_RoleId",
                table: "AuthRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthRoles_NormalizedRoleName",
                table: "AuthRoles",
                column: "NormalizedRoleName");

            migrationBuilder.CreateIndex(
                name: "IX_AuthRoles_RoleName",
                table: "AuthRoles",
                column: "RoleName");

            migrationBuilder.CreateIndex(
                name: "IX_AuthUserClaims_UserId",
                table: "AuthUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthUserLogins_UserId",
                table: "AuthUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthUserRoles_RoleId",
                table: "AuthUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthUserRoles_UserId",
                table: "AuthUserRoles",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthUsers_Email",
                table: "AuthUsers",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_AuthUsers_NormalizedEmail",
                table: "AuthUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "IX_AuthUsers_NormalizedUserName",
                table: "AuthUsers",
                column: "NormalizedUserName");

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_product_key",
                table: "CartItems",
                column: "product_key");

            migrationBuilder.CreateIndex(
                name: "idx_cartitems_cart_product",
                table: "CartItems",
                columns: new[] { "cart_id", "product_key" });

            migrationBuilder.CreateIndex(
                name: "IX_Carts_user_id",
                table: "Carts",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_CashDeskId",
                table: "CashTransactions",
                column: "CashDeskId");

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_PaymentId",
                table: "CashTransactions",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_default_tax_rateId",
                table: "Categories",
                column: "default_tax_rateId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAccounts_customerId",
                table: "CustomerAccounts",
                column: "customerId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerGroupPricing_groupId",
                table: "CustomerGroupPricing",
                column: "groupId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerGroupPricing_product_key",
                table: "CustomerGroupPricing",
                column: "product_key");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_groupId",
                table: "Customers",
                column: "groupId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountApplications_discountId",
                table: "DiscountApplications",
                column: "discountId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountApplications_order_itemId",
                table: "DiscountApplications",
                column: "order_itemId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountApplications_orderId",
                table: "DiscountApplications",
                column: "orderId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountBrands_discountId",
                table: "DiscountBrands",
                column: "discountId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountBrands_manufacturerId",
                table: "DiscountBrands",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCategories_categoryId",
                table: "DiscountCategories",
                column: "categoryId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCategories_discountId",
                table: "DiscountCategories",
                column: "discountId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCustomerGroups_discountId",
                table: "DiscountCustomerGroups",
                column: "discountId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCustomerGroups_groupId",
                table: "DiscountCustomerGroups",
                column: "groupId");

            migrationBuilder.CreateIndex(
                name: "UQ__Discount__75C1F0064D196511",
                table: "Discounts",
                column: "discount_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_addressId",
                table: "Employees",
                column: "addressId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_customerId",
                table: "Employees",
                column: "customerId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_groupId",
                table: "Employees",
                column: "groupId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_managerId",
                table: "Employees",
                column: "managerId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_userId",
                table: "Employees",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "IX_Engines_manufacturerId",
                table: "Engines",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_Inventory_manufacturerId",
                table: "Inventory",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_Inventory_ShelfId",
                table: "Inventory",
                column: "ShelfId");

            migrationBuilder.CreateIndex(
                name: "IX_Inventory_supplierId",
                table: "Inventory",
                column: "supplierId");

            migrationBuilder.CreateIndex(
                name: "IX_Inventory_WarehouseId",
                table: "Inventory",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "idx_inventory_product",
                table: "Inventory",
                column: "product_key");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_orderId",
                table: "Invoices",
                column: "orderId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_userId",
                table: "Invoices",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "UQ__Invoices__8081A63AF54416AD",
                table: "Invoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManufacturerCategories_categoryId",
                table: "ManufacturerCategories",
                column: "categoryId");

            migrationBuilder.CreateIndex(
                name: "UQ__Manufact__9089FC953F83E735",
                table: "ManufacturerCategories",
                columns: new[] { "manufacturerId", "categoryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManufacturerContacts_manufacturerId",
                table: "ManufacturerContacts",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_ManufacturerDocuments_manufacturerId",
                table: "ManufacturerDocuments",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_ManufacturerRatings_manufacturerId",
                table: "ManufacturerRatings",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_ManufacturerRatings_userId",
                table: "ManufacturerRatings",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "IX_Manufacturers_CompanyName",
                table: "Manufacturers",
                column: "CompanyName");

            migrationBuilder.CreateIndex(
                name: "IX_Manufacturers_Country",
                table: "Manufacturers",
                column: "country");

            migrationBuilder.CreateIndex(
                name: "IX_ManufacturerStats_manufacturerId",
                table: "ManufacturerStats",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_OEMNumbers_manufacturerId",
                table: "OEMNumbers",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_OEMNumbers_ProductID",
                table: "OEMNumbers",
                column: "product_key");

            migrationBuilder.CreateIndex(
                name: "idx_oem_number",
                table: "OEMNumbers",
                column: "oem_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_OENumbers_Product_OEMNumber",
                table: "OEMNumbers",
                columns: new[] { "product_key", "oem_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_product_key",
                table: "OrderItems",
                column: "product_key");

            migrationBuilder.CreateIndex(
                name: "idx_orderitems_order_product",
                table: "OrderItems",
                columns: new[] { "orderId", "product_key" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_billing_addressId",
                table: "Orders",
                column: "billing_addressId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_shipping_addressId",
                table: "Orders",
                column: "shipping_addressId");

            migrationBuilder.CreateIndex(
                name: "idx_orders_user_date",
                table: "Orders",
                columns: new[] { "userId", "order_date" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_orderId",
                table: "Payments",
                column: "orderId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceHistory_changed_by",
                table: "PriceHistory",
                column: "changed_by");

            migrationBuilder.CreateIndex(
                name: "IX_PriceHistory_product_key",
                table: "PriceHistory",
                column: "product_key");

            migrationBuilder.CreateIndex(
                name: "IX_ProductAnalogues_SourceProductKey",
                table: "ProductAnalogues",
                column: "SourceProductKey");

            migrationBuilder.CreateIndex(
                name: "IX_ProductAnalogues_TargetProductKey",
                table: "ProductAnalogues",
                column: "TargetProductKey");

            migrationBuilder.CreateIndex(
                name: "IX_ProductCriteriaValues_CriteriaTypeId",
                table: "ProductCriteriaValues",
                column: "CriteriaTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductGroups_ParentGroup",
                table: "ProductGroups",
                column: "ParentGroupID");

            migrationBuilder.CreateIndex(
                name: "IX_ProductReviews_orderId",
                table: "ProductReviews",
                column: "orderId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductReviews_ProductKey",
                table: "ProductReviews",
                column: "ProductKey");

            migrationBuilder.CreateIndex(
                name: "IX_ProductReviews_userId",
                table: "ProductReviews",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_AllSupplierId",
                table: "Products",
                column: "AllSupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_BrandName",
                table: "Products",
                column: "brandName");

            migrationBuilder.CreateIndex(
                name: "IX_Products_GroupID",
                table: "Products",
                column: "groupId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ManufacturerID",
                table: "Products",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ProductNumber",
                table: "Products",
                column: "productNumber");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ProTypeId",
                table: "Products",
                column: "ProTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Status",
                table: "Products",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_Products_tax_rateId",
                table: "Products",
                column: "tax_rateId");

            migrationBuilder.CreateIndex(
                name: "UQ_Product_ProductKey",
                table: "Products",
                column: "product_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductVehicleCompat_engineId",
                table: "ProductVehicleCompat",
                column: "engineId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVehicleCompat_manufacturerId",
                table: "ProductVehicleCompat",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVehicleCompat_modelId",
                table: "ProductVehicleCompat",
                column: "modelId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVehicleCompat_ProductKey",
                table: "ProductVehicleCompat",
                column: "ProductKey");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderItems_ProductKey",
                table: "PurchaseOrderItems",
                column: "ProductKey");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderItems_purchase_orderId",
                table: "PurchaseOrderItems",
                column: "purchase_orderId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_supplierId",
                table: "PurchaseOrders",
                column: "supplierId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleEntityPermissions_RoleId",
                table: "RoleEntityPermissions",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Shipments_orderId",
                table: "Shipments",
                column: "orderId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductKey",
                table: "StockMovements",
                column: "ProductKey");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_related_orderId",
                table: "StockMovements",
                column: "related_orderId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_supplierId",
                table: "StockMovements",
                column: "supplierId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierManufacturers_manufacturerId",
                table: "SupplierManufacturers",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "UQ__Supplier__5BA537D449583BC9",
                table: "SupplierManufacturers",
                columns: new[] { "supplierId", "manufacturerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_userId",
                table: "Suppliers",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierWarehouses_SupplierId",
                table: "SupplierWarehouses",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierWarehouseShelves_WarehouseId",
                table: "SupplierWarehouseShelves",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_CustomerId",
                table: "Users",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_IdentityUserId",
                table: "Users",
                column: "IdentityUserId");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleModels_manufacturerId",
                table: "VehicleModels",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleModels_VehicleTypeId",
                table: "VehicleModels",
                column: "VehicleTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_EngineId",
                table: "Vehicles",
                column: "EngineId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_manufacturerId",
                table: "Vehicles",
                column: "manufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_modelId",
                table: "Vehicles",
                column: "modelId");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleTypes_IsActive",
                table: "VehicleTypes",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleTypes_vehicleType",
                table: "VehicleTypes",
                column: "vehicleType");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleTypes_vehicleTypeEng",
                table: "VehicleTypes",
                column: "vehicleTypeEng");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleTypes_vehicleTypeTr",
                table: "VehicleTypes",
                column: "vehicleTypeTr");

            migrationBuilder.CreateIndex(
                name: "UQ__VehicleT__0ABC20FC9CD6A69E",
                table: "VehicleTypes",
                column: "vehicleType",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountTransactions");

            migrationBuilder.DropTable(
                name: "AllImages");

            migrationBuilder.DropTable(
                name: "Articles");

            migrationBuilder.DropTable(
                name: "AuthRoleClaims");

            migrationBuilder.DropTable(
                name: "AuthUserClaims");

            migrationBuilder.DropTable(
                name: "AuthUserLogins");

            migrationBuilder.DropTable(
                name: "AuthUserRoles");

            migrationBuilder.DropTable(
                name: "AuthUserTokens");

            migrationBuilder.DropTable(
                name: "CartItems");

            migrationBuilder.DropTable(
                name: "CashTransactions");

            migrationBuilder.DropTable(
                name: "CustomerGroupPricing");

            migrationBuilder.DropTable(
                name: "DiscountApplications");

            migrationBuilder.DropTable(
                name: "DiscountBrands");

            migrationBuilder.DropTable(
                name: "DiscountCategories");

            migrationBuilder.DropTable(
                name: "DiscountCombinationRules");

            migrationBuilder.DropTable(
                name: "DiscountCustomerGroups");

            migrationBuilder.DropTable(
                name: "Employees");

            migrationBuilder.DropTable(
                name: "ExchangeRates");

            migrationBuilder.DropTable(
                name: "Inventory");

            migrationBuilder.DropTable(
                name: "ManufacturerCategories");

            migrationBuilder.DropTable(
                name: "ManufacturerContacts");

            migrationBuilder.DropTable(
                name: "ManufacturerDocuments");

            migrationBuilder.DropTable(
                name: "ManufacturerRatings");

            migrationBuilder.DropTable(
                name: "ManufacturerStats");

            migrationBuilder.DropTable(
                name: "OEMNumbers");

            migrationBuilder.DropTable(
                name: "PriceHistory");

            migrationBuilder.DropTable(
                name: "ProductAnalogues");

            migrationBuilder.DropTable(
                name: "ProductCriteriaValues");

            migrationBuilder.DropTable(
                name: "ProductReviews");

            migrationBuilder.DropTable(
                name: "ProductVehicleCompat");

            migrationBuilder.DropTable(
                name: "PurchaseOrderItems");

            migrationBuilder.DropTable(
                name: "RoleEntityPermissions");

            migrationBuilder.DropTable(
                name: "Shipments");

            migrationBuilder.DropTable(
                name: "StockMovements");

            migrationBuilder.DropTable(
                name: "SupplierManufacturers");

            migrationBuilder.DropTable(
                name: "SupplierSyncQueue");

            migrationBuilder.DropTable(
                name: "CustomerAccounts");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "Carts");

            migrationBuilder.DropTable(
                name: "CashDesks");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropTable(
                name: "OrderItems");

            migrationBuilder.DropTable(
                name: "Discounts");

            migrationBuilder.DropTable(
                name: "SupplierWarehouseShelves");

            migrationBuilder.DropTable(
                name: "Categories");

            migrationBuilder.DropTable(
                name: "ProductCriteriaTypes");

            migrationBuilder.DropTable(
                name: "Vehicles");

            migrationBuilder.DropTable(
                name: "PurchaseOrders");

            migrationBuilder.DropTable(
                name: "AuthRoles");

            migrationBuilder.DropTable(
                name: "Products");

            migrationBuilder.DropTable(
                name: "Orders");

            migrationBuilder.DropTable(
                name: "SupplierWarehouses");

            migrationBuilder.DropTable(
                name: "Engines");

            migrationBuilder.DropTable(
                name: "VehicleModels");

            migrationBuilder.DropTable(
                name: "AllSuppliers");

            migrationBuilder.DropTable(
                name: "ProductGroups");

            migrationBuilder.DropTable(
                name: "ProductTypes");

            migrationBuilder.DropTable(
                name: "TaxRates");

            migrationBuilder.DropTable(
                name: "Addresses");

            migrationBuilder.DropTable(
                name: "Suppliers");

            migrationBuilder.DropTable(
                name: "Manufacturers");

            migrationBuilder.DropTable(
                name: "VehicleTypes");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Customers");

            migrationBuilder.DropTable(
                name: "AuthUsers");

            migrationBuilder.DropTable(
                name: "CustomerGroups");
        }
    }
}
