# EMP (Global Velo Spare Parts) — Complete Project Architecture Analysis

> **Document Scope:** End-to-end reverse-engineered architectural specification and technical audit of the **EMP** (`EMP.csproj` / `EMP.sln`) multi-tenant B2B automotive spare-parts e-commerce and ERP/portal platform.  
> **Analysis Basis:** Direct inspection of source code, EF Core models, controllers, services, Razor views, static assets, configuration templates, and deployment tooling in the repository. No application source code was modified during this analysis. All credentials and secrets have been redacted.

---

## Table of Contents

1. [Executive Summary](#1-executive-summary)
2. [Verified Technology Stack](#2-verified-technology-stack)
3. [Project Structure](#3-project-structure)
4. [Complete System Architecture](#4-complete-system-architecture)
5. [Frontend Architecture](#5-frontend-architecture)
6. [Backend Architecture](#6-backend-architecture)
7. [Database Architecture](#7-database-architecture)
8. [API & Endpoint Architecture](#8-api--endpoint-architecture)
9. [Authentication, Authorization & Multi-Tenancy](#9-authentication-authorization--multi-tenancy)
10. [Core Business Workflows & Data Flow](#10-core-business-workflows--data-flow)
11. [Infrastructure, Caching, Background Jobs & Integrations](#11-infrastructure-caching-background-jobs--integrations)
12. [Technical Audit & Architectural Findings](#12-technical-audit--architectural-findings)
13. [Security Assessment](#13-security-assessment)
14. [Performance & Scalability Assessment](#14-performance--scalability-assessment)
15. [Prioritized Recommendations](#15-prioritized-recommendations)
16. [Technical Glossary](#16-technical-glossary)

---

## 1. Executive Summary

**EMP** is a monolithic **ASP.NET Core 9.0 MVC** web application backed by **PostgreSQL** (`Npgsql.EntityFrameworkCore.PostgreSQL 9.0.0`) that serves two primary user personas from a single deployable binary:

1. **B2B Storefront (Dealers / Customers):** Vehicle- and VIN-based parts discovery, OE/part-number/EAN catalog search across global + tenant-local products, dynamic B2B group/campaign pricing, multi-warehouse stock visibility, shopping cart, checkout, order history/reordering, address management, and B2B finance modals.
2. **Back-Office Admin & ERP Portal (`/Admin` and `/yoneticim`):** Product/catalog management, global-to-local product cloning (`GlobalCloneMappings`), supplier/manufacturer management, vehicle/model/engine taxonomy, campaign & banner management, customer/user/role management, multi-warehouse inventory & shelf stock movements, procurement (`SiparisTedarik`), financial cash desks & reconciliation, and external catalog synchronization.

### Architectural Highlights
- **Hybrid Multi-Tenancy:** Combines **PostgreSQL schema switching** (`SearchPath={tenant.SchemaName},dbo,public` via `ApplicationDbContext.OnConfiguring` and raw `SET search_path` in `AdminController`) with **row-level `TenantId` global query filters** on 6 entities (`Product`, `User`, `Customer`, `Order`, `Manufacturer`, `Address`) and **SQL `UNION ALL` queries** (`StorefrontProductsUnionSql`) merging global `dbo."Products"` with tenant-local `"Products"`.
- **Scale Profile:** Designed around a large automotive catalog (~767K+ products in `dbo."Products"` and ~19.7M partitioned OEM cross-references in `dbo."OEMNumbers"` in production), supplemented by on-demand lookups and background queue syncing against the **RapidAPI Auto Parts Catalog** (`auto-parts-catalog.p.rapidapi.com`).
- **Primary Architectural Risks:** God-object concentration (`AdminController.cs`: 7,326 lines / 146 actions; `RapidCatalogService.cs`: 3,500 lines; `ApplicationDbContext.cs`: 2,505 lines / 73 entities), per-request synchronous DB queries inside `TenantService`, hardcoded fallback DB credentials in `ApplicationDbContext.cs`, `MockPaymentService` wired in production DI, missing SMTP email delivery for verification/reset tokens, unused `IPermissionService`, and 17 `[HttpPost]` endpoints lacking `[ValidateAntiForgeryToken]`.

---

## 2. Verified Technology Stack

All items below were verified directly from `EMP.csproj`, `Program.cs`, `package.json`, `Views/Shared/_Layout.cshtml`, and `Views/Shared/_AdminLayout.cshtml`.

| Layer | Technology / Package | Version / Detail | Source Evidence |
| :--- | :--- | :--- | :--- |
| **Runtime & Framework** | .NET / ASP.NET Core MVC | `net9.0`, `OutOfProcess` | `EMP.csproj` |
| **ORM & Database Driver** | EF Core + Npgsql | `Npgsql.EntityFrameworkCore.PostgreSQL 9.0.0`, `EF Core Design/Tools 9.0.0` | `EMP.csproj` |
| **Database Engine** | PostgreSQL | Legacy timestamp switch enabled (`Npgsql.EnableLegacyTimestampBehavior = true`); `dbo` default schema | `Program.cs:14`, `ApplicationDbContext.cs:228` |
| **Authentication** | ASP.NET Core Cookie Auth | `Microsoft.AspNetCore.Authentication.Cookies 2.3.9` (`AutoPartsAuth`, 8h sliding) | `EMP.csproj`, `Program.cs:44-53` |
| **Password Hashing** | BCrypt | `BCrypt.Net-Next 4.1.0` | `EMP.csproj`, `AccountController.cs:84,201` |
| **Data Protection** | Filesystem Key Ring | `DataProtection-Keys/` (`EMP.AutoParts`) | `Program.cs:38-42` |
| **Caching** | In-Process Memory Cache | `IMemoryCache` (`AddMemoryCache()`) | `Program.cs:27`, `PriceCalculationService.cs`, `B2BHeaderViewComponent.cs`, `RapidCatalogService.cs` |
| **Background Processing** | Hosted Background Service | `SupplierSyncBackgroundService : BackgroundService` | `Program.cs:35`, `Services/External/SupplierSyncBackgroundService.cs` |
| **Frontend Templating** | Razor Views (`.cshtml`) + ViewComponents | 100 Razor views across 14 folders, 2 ViewComponents | `Views/`, `ViewComponents/` |
| **Frontend UI & JS Libraries** | Bootstrap 5, jQuery, Select2, Swiper, Font Awesome, SweetAlert2 | Loaded via CDN + local `wwwroot/css/velo-theme.css`, `velo-auth.css`, `home.css`, `site.css`, `js/site.js` | `Views/Shared/_Layout.cshtml`, `wwwroot/` |
| **Node Tooling** | `xlsx` (`^0.18.5`), `zero` (`^1.1.23`) | Auxiliary root scripts (`compare_sheets.js`, `verify_data.js`), not part of ASP.NET build pipeline | `package.json` |
| **External API** | RapidAPI Auto Parts Catalog | `https://auto-parts-catalog.p.rapidapi.com/` via typed `HttpClient` | `Program.cs:28`, `Services/External/RapidCatalogService.cs` |
| **External Object Storage** | Brand Logo Source | `https://fsn1.your-objectstorage.com/tecdoc2025/brands/` (used during import) | `Services/DataImportService.cs` |

---

## 3. Project Structure

```text
c:\EMP\
├── Program.cs                        # App bootstrap, DI container, cookie auth, tenant middleware, routing
├── EMP.csproj / EMP.sln              # .NET 9.0 web project & solution
├── CLAUDE.md                         # UI design system guide & protected backend/JS contracts
├── appsettings.template.json         # Redacted configuration template (secrets gitignored)
├── Controllers/                      # 11 MVC controllers (251 public actions total)
│   ├── HomeController.cs             # Storefront home, 2-stage search, details, vehicle/VIN/category AJAX (2,303L)
│   ├── AccountController.cs          # Auth, registration, profile, orders, reorder, cancel, print (763L)
│   ├── CartController.cs             # Session/DB shopping cart & AJAX quantity/remove endpoints (427L)
│   ├── CheckoutController.cs         # Checkout, PlaceOrder, MockPaymentService integration, callback (381L)
│   ├── AddressController.cs          # Customer shipping/billing address CRUD (99L)
│   ├── AdminController.cs            # Monolithic ERP/admin back-office (7,326L, 146 actions)
│   ├── BrandController.cs            # Vehicle models, vehicles, engines admin CRUD (306L)
│   ├── CampaignsController.cs        # Discount campaigns, banners, product targeting (920L)
│   ├── FinanceController.cs          # Cash desks, cash transactions, customer balance reconciliation (124L)
│   ├── SiparisTedarikController.cs   # Procurement / purchase order management (564L)
│   └── StockController.cs            # Warehouse/shelf stock movement entry (279L)
├── Data/
│   ├── ApplicationDbContext.cs       # EF Core DbContext (2,505L, 73 DbSets, 104 FKs, 6 query filters)
│   └── DbInitializer.cs              # Startup DB seeding (860L)
├── Migrations/                       # Single InitialPostgres EF migration + cari_unification.sql
├── Models/                           # 95 entity & ViewModel classes
├── Services/                         # 16 service files (Pricing, Finance, Payment, Permission, Tenant, Import)
│   └── External/                     # RapidCatalogService (3,500L), RapidApiDtos (1,361L), SupplierSyncBackgroundService
├── ViewComponents/                   # B2BHeaderViewComponent, CartSummaryViewComponent
├── Views/                            # 100 Razor views (50 Admin, 50 Storefront/Account/Shared)
│   ├── Shared/                       # _Layout, _AdminLayout, _B2BModals, Error, Components/
│   ├── Home/                         # Index, Search, Details, CategoryResults, Privacy
│   ├── Account/                      # Login, Register, Forgot/Reset/ChangePassword, Profile, Orders, OrderDetail, PrintOrder
│   ├── Cart/ & Checkout/ & Address/  # Storefront commerce views
│   └── Admin/ & Brand/ & Campaigns/ & Finance/ & SiparisTedarik/ & Stock/
├── wwwroot/                          # Static assets (CSS, JS, 1,380+ supplier/brand/velo images)
│   ├── css/                          # velo-theme.css, velo-auth.css, home.css, site.css
│   ├── js/                           # site.js
│   └── img/                          # velo/, logos/ (68 part-brand logos), brands/ (vehicle IDs), Allsupliers/
├── scratch/                          # Gitignored ops/deploy/DB inspection Python scripts (incl. deploy.py)
└── *.py / *.sql / *.ps1              # Gitignored root-level ETL/import/maintenance scripts
```

---

## 4. Complete System Architecture

The system operates as a **server-rendered ASP.NET Core 9 MVC monolith** with AJAX-enhanced interactive workflows, backed by a **PostgreSQL** database with multi-tenant schema resolution, an in-memory cache, an in-process background worker, and an external RapidAPI automotive catalog integration.

```mermaid
flowchart TB
    subgraph Clients["Client Layer (Browser)"]
        B2BUser["B2B Dealer / Customer Browser"]
        AdminUser["Admin / SuperAdmin Browser"]
    end

    subgraph Edge["Reverse Proxy / Hosting Edge"]
        Nginx["Nginx Reverse Proxy + TLS (Let's Encrypt)"]
    end

    subgraph App["ASP.NET Core 9.0 MVC Monolith (Kestrel / systemd emp.service)"]
        MW["HTTP Pipeline: StaticFiles -> Routing -> Cookie Auth -> Tenant Middleware -> Authorization"]
        subgraph Presentation["Presentation Layer"]
            StoreViews["Storefront Razor Views (VeloB2B Theme) + ViewComponents"]
            AdminViews["Admin/ERP Razor Views (_AdminLayout)"]
        end
        subgraph Controllers["Controllers (11 Controllers / 251 Actions)"]
            StoreCtrl["Home, Account, Cart, Checkout, Address"]
            AdminCtrl["Admin, Brand, Campaigns, Finance, SiparisTedarik, Stock"]
        end
        subgraph Services["Business & Integration Services"]
            PriceSvc["PriceCalculationService (IMemoryCache)"]
            TenantSvc["TenantService (OurCustomers Lookup)"]
            FinanceSvc["FinanceService"]
            PaySvc["MockPaymentService (IPaymentService)"]
            ImportSvc["DataImportService"]
            PermSvc["PermissionService (Unused in Controllers)"]
            CatalogSvc["RapidCatalogService (HttpClient + IMemoryCache)"]
            BgWorker["SupplierSyncBackgroundService (BackgroundService)"]
        end
        DbCtx["ApplicationDbContext (EF Core 9 + Dynamic SearchPath + 6 Query Filters)"]
        KeyRing["DataProtection-Keys (Filesystem)"]
    end

    subgraph Data["Data & External Services"]
        PG[("PostgreSQL Database (dbo schema + tenant schemas + OEMNumbers_p0..p9)")]
        RapidAPI["RapidAPI Auto Parts Catalog (auto-parts-catalog.p.rapidapi.com)"]
        ObjStore["Object Storage (fsn1.your-objectstorage.com/tecdoc2025/brands)"]
    end

    B2BUser --> Nginx
    AdminUser --> Nginx
    Nginx --> MW
    MW --> StoreCtrl
    MW --> AdminCtrl
    StoreCtrl --> StoreViews
    AdminCtrl --> AdminViews
    StoreCtrl --> PriceSvc
    StoreCtrl --> CatalogSvc
    StoreCtrl --> PaySvc
    StoreCtrl --> TenantSvc
    AdminCtrl --> ImportSvc
    AdminCtrl --> CatalogSvc
    AdminCtrl --> FinanceSvc
    BgWorker --> CatalogSvc
    BgWorker --> DbCtx
    PriceSvc --> DbCtx
    FinanceSvc --> DbCtx
    ImportSvc --> DbCtx
    CatalogSvc --> DbCtx
    PermSvc --> DbCtx
    TenantSvc --> PG
    DbCtx --> PG
    CatalogSvc --> RapidAPI
    ImportSvc --> ObjStore
    MW --> KeyRing
```

---

## 5. Frontend Architecture

The frontend uses **server-side Razor rendering (ASP.NET Core MVC)** enhanced with **jQuery AJAX**, **Bootstrap 5**, **Select2**, **Swiper**, and **SweetAlert2**—without a client-side SPA build pipeline.

### Dual Layout Architecture
1. **B2B Storefront Layout (`Views/Shared/_Layout.cshtml`):**
   - Applies `<body class="velo-app">` styled by `wwwroot/css/velo-theme.css` (CSS custom properties `--v-nv`, `--v-gr`, `--v-sf`, `--v-bg`, `--v-ln`, `--v-ink`, `--v-mut` with `:root[data-theme="dark"]` dark-mode toggle persisted in `localStorage`).
   - Renders `B2BHeaderViewComponent` (`Views/Shared/Components/B2BHeader/Default.cshtml`) for tenant branding, live FX rates (USD/EUR cached 15 min), dealer balance, quick search bar, and navigation.
   - Renders `CartSummaryViewComponent` (`Views/Shared/Components/CartSummary/Default.cshtml`) for live cart item badge/total.
   - Includes `_B2BModals.cshtml` (7 interactive modals: Cari Ekstre, Sanal POS, Banka IBAN, Parça Talep, İade/Garanti, Kargo Takip, Mutabakat).
2. **Auth Pages (`Views/Account/Login.cshtml`, `Register.cshtml`, `ForgotPassword.cshtml`, `ResetPassword.cshtml`):**
   - Standalone split-panel Velo authentication layout styled with `wwwroot/css/velo-auth.css` and `velo-theme.css`.
3. **Admin/ERP Layout (`Views/Shared/_AdminLayout.cshtml`):**
   - Isolated back-office shell used by 50 Admin views plus `Brand`, `Campaigns`, `Finance`, `SiparisTedarik`, and `Stock` views. Deliberately decoupled from `velo-theme.css`.

### Client-Side State & AJAX Communication
- **State Persistence:** `localStorage` stores dark/light theme (`velo-theme`), search layout mode (`searchLayoutMode`: `list` vs `table`), and recent vehicle search history. Cookies store auth session (`AutoPartsAuth`) and remembered tenant code (`SavedTenantCode`).
- **Interactive Modules:**
  - `Views/Home/Index.cshtml`: Full-width hero carousel, Markalar logo strip (`/img/logos/`), "Sizin için" 5-column cards + 11-column table toggle, Popüler/Starline carousels, Günün Parçası countdown, Ürün Grupları strip, plus collapsible `#vehicleSearchDrawer` driving cascading AJAX calls (`GetBrands` → `GetModels` → `GetEngines` → `GetVehicleDetails` → `GetCategories`) and 17-digit VIN decoding (`SearchByVin`).
  - `Views/Home/Search.cshtml`: Multi-facet sidebar filtering (Product Groups, Brands, Number Type), Liste/11-column Tablo switching, KDV Dahil/Hariç & İskonto toggles, right-click/part-number context menu (`GetBrandDetails`, `GetOemNumbers`), and AJAX/form `AddToCart`.
  - `Views/Home/Details.cshtml`: Image gallery switcher, OE reference brand filter, lazy-loaded compatible vehicles accordion (`GetCompatibleVehicles`), manufacturer info, and analogues tab.
  - `Views/Cart/Index.cshtml`: Live AJAX quantity updates (`UpdateQuantityAjax`), item deletion (`RemoveItemAjax`), cart clearing (`ClearCart`), and free-shipping progress bar.

```mermaid
flowchart TD
    subgraph Layouts["Razor Layout Shells"]
        StoreLayout["_Layout.cshtml (VeloB2B Theme + velo-theme.css)"]
        AuthLayout["Standalone Auth Views (velo-auth.css)"]
        AdminLayout["_AdminLayout.cshtml (ERP Back-Office)"]
    end

    subgraph HeaderParts["Persistent Storefront Components"]
        B2BHeader["B2BHeaderViewComponent (Tenant, FX, Cari, Nav)"]
        CartSum["CartSummaryViewComponent (Cart Count & Total)"]
        Modals["_B2BModals.cshtml (7 Quick B2B Modals)"]
    end

    subgraph StorePages["Storefront Pages (Views/)"]
        HomeIdx["Home/Index (Hero, Brands, For-You Cards/Table, Vehicle/VIN Drawer)"]
        HomeSearch["Home/Search (Facets, Liste/11-Col Tablo, Context Menu)"]
        HomeDetails["Home/Details (Gallery, OE Table, Tabs, Vehicles AJAX)"]
        CatResults["Home/CategoryResults (Vehicle Specs + Compatible Articles)"]
        CartPage["Cart/Index (AJAX Stepper, Shipping Progress)"]
        CheckoutPage["Checkout/Index & Success (Address, Payment, Order Confirm)"]
        AcctPages["Account/Orders, OrderDetail, Profile, ChangePassword, Address/Index"]
    end

    subgraph ClientState["Browser State & Libraries"]
        LS["localStorage (theme, searchLayoutMode, vehicleHistory)"]
        Libs["Bootstrap 5 + jQuery + Select2 + Swiper + SweetAlert2"]
    end

    subgraph BackendEndpoints["MVC & JSON AJAX Endpoints"]
        HomeApi["/Home/GetBrands, GetModels, GetEngines, SearchByVin, GetCategories, GetOemNumbers, GetCompatibleVehicles"]
        CartApi["/Cart/AddToCart, UpdateQuantityAjax, RemoveItemAjax, ClearCart, GetCartSummaryJson"]
        PageRoutes["/Home/Search, /Home/Details, /Checkout/PlaceOrder, /Account/*"]
    end

    StoreLayout --> B2BHeader
    StoreLayout --> CartSum
    StoreLayout --> Modals
    StoreLayout --> StorePages
    StorePages --> Libs
    StorePages --> LS
    HomeIdx --> HomeApi
    HomeDetails --> HomeApi
    HomeSearch --> HomeApi
    HomeSearch --> CartApi
    CartPage --> CartApi
    StorePages --> PageRoutes
```

---

## 6. Backend Architecture

The backend follows a classic **ASP.NET Core MVC layered monolith** where controllers coordinate between EF Core (`ApplicationDbContext`) directly and a set of scoped domain/integration services.

### Registered Services & Lifetimes (`Program.cs`)
- **Scoped Services:**
  - `IPriceCalculationService` → `PriceCalculationService` (computes customer-group pricing, active discount campaigns, tax rates, and currency conversion; uses 2-minute `IMemoryCache` for user/group/campaign metadata).
  - `IDataImportService` → `DataImportService` (imports categories, brands, vehicles, suppliers, products, and downloads brand logos from object storage).
  - `IPaymentService` → `MockPaymentService` (simulated 1s delay; approves cards starting with `4444`, rejects others).
  - `IFinanceService` → `FinanceService` (customer balance reconciliation against `AccountTransactions` and `CustomerAccounts`).
  - `IPermissionService` → `PermissionService` (evaluates `RoleEntityPermissions` CRUD flags; currently **unused** by controllers).
  - `ITenantService` → `TenantService` (resolves active `Tenant` from `dbo."OurCustomers"` by `TenantId` claim or `Host` header).
- **Typed HttpClient Service:**
  - `ICatalogService` → `RapidCatalogService` (3,500 lines; wraps RapidAPI Auto Parts Catalog endpoints, maps 80+ DTOs in `RapidApiDtos.cs`, caches responses in `IMemoryCache`, and persists articles/OEMs/compatibilities into PostgreSQL).
- **Hosted Background Service:**
  - `SupplierSyncBackgroundService` (polls `SupplierSyncQueues` continuously, fetches missing part details via `ICatalogService.GetArticleDetailsByNoAsync`, syncs to DB, throttles at 1.5s/item or 10s idle).

```mermaid
flowchart LR
    subgraph Middleware["ASP.NET Core Pipeline"]
        AuthMW["Cookie Auth (AutoPartsAuth)"]
        TenantMW["Inline Tenant Middleware (Claim TenantId -> Host Fallback)"]
        AuthzMW["Role Authorization"]
    end

    subgraph StoreControllers["Storefront Controllers"]
        HomeC["HomeController (20 actions, 2303L)"]
        AccountC["AccountController (19 actions, 763L)"]
        CartC["CartController (8 actions, 427L)"]
        CheckoutC["CheckoutController (4 actions, 381L)"]
        AddressC["AddressController (6 actions, 99L)"]
    end

    subgraph AdminControllers["Admin & ERP Controllers (SuperAdmin,Admin)"]
        AdminC["AdminController (146 actions, 7326L)"]
        BrandC["BrandController (17 actions, 306L)"]
        CampC["CampaignsController (9 actions, 920L)"]
        FinC["FinanceController (8 actions, 124L)"]
        TedarikC["SiparisTedarikController (10 actions, 564L)"]
        StockC["StockController (4 actions, 279L)"]
    end

    subgraph DomainServices["Services Layer"]
        Price["PriceCalculationService"]
        Catalog["RapidCatalogService"]
        Import["DataImportService"]
        Finance["FinanceService"]
        Payment["MockPaymentService"]
        Tenant["TenantService"]
        SyncBg["SupplierSyncBackgroundService"]
    end

    subgraph Persistence["Data Access"]
        DbCtx["ApplicationDbContext (73 DbSets)"]
        Cache["IMemoryCache"]
        Rapid["RapidAPI Auto Parts"]
    end

    AuthMW --> TenantMW --> AuthzMW
    AuthzMW --> StoreControllers
    AuthzMW --> AdminControllers

    HomeC --> Price
    HomeC --> Catalog
    HomeC --> DbCtx
    AccountC --> Tenant
    AccountC --> DbCtx
    CartC --> Price
    CartC --> DbCtx
    CheckoutC --> Price
    CheckoutC --> Payment
    CheckoutC --> DbCtx
    AddressC --> DbCtx

    AdminC --> Import
    AdminC --> Catalog
    AdminC --> DbCtx
    BrandC --> DbCtx
    CampC --> DbCtx
    FinC --> Finance
    FinC --> DbCtx
    TedarikC --> DbCtx
    StockC --> DbCtx

    SyncBg --> Catalog
    SyncBg --> DbCtx
    Price --> Cache
    Price --> DbCtx
    Catalog --> Cache
    Catalog --> Rapid
    Catalog --> DbCtx
    Import --> DbCtx
    Finance --> DbCtx
```

---

## 7. Database Architecture

### Engine, Schemas & Migrations
- **Engine:** PostgreSQL via `Npgsql.EntityFrameworkCore.PostgreSQL 9.0.0`.
- **Default Schema:** `dbo` (`modelBuilder.HasDefaultSchema("dbo")` in `ApplicationDbContext.cs:228`).
- **Tenant Schemas:** Each active tenant in `dbo."OurCustomers"` can specify a `SchemaName` (and/or dedicated `ConnectionString`). When set, `ApplicationDbContext.OnConfiguring` rewrites `SearchPath={tenant.SchemaName},dbo,public`.
- **EF Migrations:** Only a single baseline migration exists (`Migrations/20260619100142_InitialPostgres.cs`), plus a standalone `Migrations/cari_unification.sql`. Subsequent schema evolutions and high-scale production indexes (e.g., `pg_trgm` GIN indexes on `dbo."Products"`, B-Tree indexes on `dbo."AllImages"`, and partitioned `dbo."OEMNumbers_p0..p9"` B-Tree indexes on `CleanedOemNumber`) were applied directly to PostgreSQL outside EF migrations.
- **Global Query Filters (6 of 73 entities):** `Product`, `User`, `Customer`, `Order`, `Manufacturer`, `Address` enforce `TenantId` isolation in `ApplicationDbContext`.

### Complete 73-Entity Catalog (Verified from `ApplicationDbContext.cs`)

| Domain | Entities (`DbSet<T>` → Table) | Count |
| :--- | :--- | :---: |
| **Multi-Tenancy & Identity/Auth** | `Tenant` (`OurCustomers`), `AuthUser` (`AuthUsers`), `AuthRole` (`AuthRoles`), `AuthRoleClaim` (`AuthRoleClaims`), `AuthUserClaim` (`AuthUserClaims`), `AuthUserLogin` (`AuthUserLogins`), `AuthUserToken` (`AuthUserTokens`), `User` (`Users`), `Employee` (`Employees`), `RoleEntityPermission` (`RoleEntityPermissions`) | 10 |
| **Product Catalog & Cross-Ref** | `Product` (`Products`), `Article` (`Articles`), `AllImage` (`AllImages`), `AllSupplier` (`AllSuppliers`), `Category` (`Categories`), `ProductGroup` (`ProductGroups`), `ProductType` (`ProductTypes`), `ProductCriteriaType` (`ProductCriteriaTypes`), `ProductCriteriaValue` (`ProductCriteriaValues`), `ProductAnalogue` (`ProductAnalogues`), `ProductReview` (`ProductReviews`), `Oemnumber` (`OEMNumbers`), `OemSearchHistory` (`OemSearchHistories`), `GlobalCloneMapping` (`GlobalCloneMappings`), `SupplierSyncQueue` (`SupplierSyncQueues`) | 15 |
| **Vehicle Taxonomy & Fitment** | `Manufacturer` (`Manufacturers`), `ManufacturerCategory` (`ManufacturerCategories`), `ManufacturerContact` (`ManufacturerContacts`), `ManufacturerDocument` (`ManufacturerDocuments`), `ManufacturerRating` (`ManufacturerRatings`), `ManufacturerStat` (`ManufacturerStats`), `VehicleType` (`VehicleTypes`), `VehicleModel` (`VehicleModels`), `Engine` (`Engines`), `Vehicle` (`Vehicles`), `ProductVehicleCompat` (`ProductVehicleCompats`), `VwUreticiDetay` (`VwUreticiDetays` view) | 12 |
| **Customers, Addresses & Geography** | `Customer` (`Customers`), `CustomerGroup` (`CustomerGroups`), `CustomerAccount` (`CustomerAccounts`), `CustomerTarget` (`CustomerTargets`), `Address` (`Addresses`), `Country` (`Countries`), `City` (`Cities`), `District` (`Districts`) | 8 |
| **Pricing, Tax & Campaigns** | `CustomerGroupPricing` (`CustomerGroupPricing`), `PriceHistory` (`PriceHistories`), `TaxRate` (`TaxRates`), `ExchangeRate` (`ExchangeRates`), `Discount` (`Discounts`), `DiscountApplication` (`DiscountApplications`), `DiscountBrand` (`DiscountBrands`), `DiscountCategory` (`DiscountCategories`), `DiscountCombinationRule` (`DiscountCombinationRules`), `DiscountCustomerGroup` (`DiscountCustomerGroups`) | 10 |
| **Cart, Orders & Fulfillment** | `Cart` (`Carts`), `CartItem` (`CartItems`), `Order` (`Orders`), `OrderItem` (`OrderItems`), `Shipment` (`Shipments`), `Invoice` (`Invoices`), `Payment` (`Payments`) | 7 |
| **Inventory, Warehouses & Procurement** | `Supplier` (`Suppliers`), `SupplierManufacturer` (`SupplierManufacturers`), `SupplierWarehouse` (`SupplierWarehouses`), `SupplierWarehouseShelf` (`SupplierWarehouseShelves`), `Inventory` (`Inventory`), `StockMovement` (`StockMovements`), `PurchaseOrder` (`PurchaseOrders`), `PurchaseOrderItem` (`PurchaseOrderItems`) | 8 |
| **Finance & Cash Management** | `AccountTransaction` (`AccountTransactions`), `CashDesk` (`CashDesks`), `CashTransaction` (`CashTransactions`) | 3 |
| **Total** | **73 DbSets, 104 Foreign Keys, 34 EF-defined Indexes** | **73** |

### Core Database Entity-Relationship Diagram

```mermaid
erDiagram
    OurCustomers ||--o{ Users : "scopes TenantId"
    OurCustomers ||--o{ Customers : "scopes TenantId"
    OurCustomers ||--o{ Orders : "scopes TenantId"

    AuthUsers ||--o{ Users : "IdentityUserId"
    AuthUsers }o--o{ AuthRoles : "AuthUserRoles"
    AuthUsers ||--o{ AuthUserTokens : "UserId"
    AuthRoles ||--o{ RoleEntityPermissions : "RoleId"

    CustomerGroups ||--o{ Customers : "GroupId"
    Customers ||--o{ Users : "CustomerId"
    Customers ||--o{ Addresses : "CustomerId"
    Customers ||--o{ CustomerAccounts : "CustomerId"
    Customers ||--o{ Orders : "CustomerId"
    CustomerAccounts ||--o{ AccountTransactions : "AccountId"

    Countries ||--o{ Cities : "CountryId"
    Cities ||--o{ Districts : "CityId"

    Manufacturers ||--o{ VehicleModels : "ManufacturerId"
    VehicleTypes ||--o{ VehicleModels : "VehicleTypeId"
    Manufacturers ||--o{ Engines : "ManufacturerId"
    VehicleModels ||--o{ Vehicles : "ModelId"
    Engines ||--o{ Vehicles : "EngineId"
    Manufacturers ||--o{ Vehicles : "ManufacturerId"

    Products ||--o{ OEMNumbers : "ProductKey"
    Products ||--o{ AllImages : "ProductKey"
    Products ||--o{ ProductCriteriaValues : "ProductKey"
    ProductCriteriaTypes ||--o{ ProductCriteriaValues : "CriteriaTypeId"
    Products ||--o{ ProductVehicleCompats : "ProductKey"
    Vehicles ||--o{ ProductVehicleCompats : "VehicleId"
    Products ||--o{ ProductAnalogues : "SourceProductKey"
    Products ||--o{ CustomerGroupPricing : "ProductKey"
    CustomerGroups ||--o{ CustomerGroupPricing : "GroupId"

    Users ||--o{ Carts : "UserId"
    Carts ||--o{ CartItems : "CartId"
    Products ||--o{ CartItems : "ProductKey"

    Orders ||--o{ OrderItems : "OrderId"
    Products ||--o{ OrderItems : "ProductKey"
    Orders ||--o{ Shipments : "OrderId"
    Orders ||--o{ Payments : "OrderId"
    Orders ||--o{ Invoices : "OrderId"
    Orders ||--o{ DiscountApplications : "OrderId"
    Discounts ||--o{ DiscountApplications : "DiscountId"
    Discounts ||--o{ DiscountBrands : "DiscountId"
    Discounts ||--o{ DiscountCategories : "DiscountId"
    Discounts ||--o{ DiscountCustomerGroups : "DiscountId"

    Suppliers ||--o{ SupplierWarehouses : "SupplierId"
    SupplierWarehouses ||--o{ SupplierWarehouseShelves : "WarehouseId"
    SupplierWarehouses ||--o{ Inventory : "WarehouseId"
    Products ||--o{ Inventory : "ProductKey"
    Products ||--o{ StockMovements : "ProductKey"
    SupplierWarehouses ||--o{ StockMovements : "WarehouseId"
    PurchaseOrders ||--o{ PurchaseOrderItems : "PurchaseOrderId"
    Products ||--o{ PurchaseOrderItems : "ProductKey"
```

---

## 8. API & Endpoint Architecture

EMP uses ASP.NET Core MVC conventional routing (`{controller=Home}/{action=Index}/{id?}`) combined with attribute routes on `AdminController` and `BrandController` (`[Route("yoneticim")]`, `[Route("Admin")]`). There is no separate REST/OpenAPI layer; JSON endpoints live alongside HTML view actions inside MVC controllers.

| Controller | Auth Policy | Lines / Actions | Key HTML & JSON Endpoints |
| :--- | :--- | :---: | :--- |
| **HomeController** | `[Authorize]` | 2,303L / 20 | `Index`, `Search`, `Details`, `CategoryResults` (`GetArticlesByCategory`), `Privacy`, `Error`, `DbStatus`; JSON AJAX: `GetBrands`, `GetModels`, `GetEngines`, `GetVehicleDetails`, `SearchByVin`, `GetCategories`, `GetCriteria`, `GetBrandDetails`, `GetOemNumbers`, `GetCompatibleVehicles`, `GetAllSuppliers`, `GetAllProductNames` |
| **AccountController** | Public (`Login`/`Register`/Reset) + Auth checks | 763L / 19 | `Login`, `Register`, `Logout`, `ForgotPassword`, `ResetPassword`, `ConfirmEmail`, `Profile`, `ChangePassword`, `Orders`, `OrderDetail`, `CancelOrder`, `Reorder`, `PrintOrder` |
| **CartController** | `[Authorize]` | 427L / 8 | `Index`, `AddToCart`, `UpdateQuantityAjax`, `RemoveItemAjax`, `ClearCart`, `GetCartSummaryJson`, `UpdateQuantity`, `RemoveItem` |
| **CheckoutController** | `[Authorize]` | 381L / 4 | `Index`, `PlaceOrder`, `Success`, `PaymentCallback` |
| **AddressController** | `[Authorize]` | 99L / 6 | `Index`, `Create`, `Edit`, `Delete` |
| **AdminController** | `[Authorize(Roles = "SuperAdmin,Admin")]` | 7,326L / 146 | Dashboard, Global/Local Products, Clone Mapping, Orders, Shipments, Customers, Users, Roles, Permissions, Suppliers, Manufacturers, Warehouses, Shelves, Exchange Rates, Tax Rates, Data Imports, RapidAPI Sync |
| **BrandController** | `[Authorize(Roles = "SuperAdmin,Admin")]` | 306L / 17 | `VehicleModels`, `Vehicles`, `Engines` CRUD + `GetModelsByManufacturer`, `GetEnginesByManufacturer` |
| **CampaignsController** | `[Authorize(Roles = "SuperAdmin,Admin")]` | 920L / 9 | `Index`, `Create`, `Edit`, `SaveCampaign`, `SearchProducts`, `ToggleStatus`, `UploadGeneratedBanner`, `Duplicate`, `Delete` |
| **FinanceController** | `[Authorize(Roles = "SuperAdmin,Admin")]` | 124L / 8 | `Reconciliation`, `SyncBalance`, `CashDesks`, `CreateCashDesk`, `CashTransactions`, `AddTransaction` |
| **SiparisTedarikController** | `[Authorize(Roles = "SuperAdmin,Admin")]` | 564L / 10 | `Index`, `Create`, `Detail`, `CreateSiparisTedarikforManual`, `ParcaAra`, `SatirBilgileriGetir`, `YeniSiparisTedarikDetaylari`, `TabloyuAktar` |
| **StockController** | `[Authorize(Roles = "SuperAdmin,Admin")]` | 279L / 4 | `Index`, `GetRaflarByDepo`, `Create` |

---

## 9. Authentication, Authorization & Multi-Tenancy

### Identity & Session Mechanics
- **Scheme:** Cookie Authentication (`AutoPartsAuth`), 8-hour sliding expiration (or 30 days when `RememberMe` is checked). Cookie protection keys are persisted to `DataProtection-Keys/` on disk.
- **Password Storage:** `BCrypt.Net.BCrypt.HashPassword` / `Verify` against `AuthUsers.PasswordHash`.
- **Account Lockout:** 5 failed logins trigger a 15-minute lockout (`AccessFailedCount >= 5` → `LockoutEnd = UtcNow + 15m`) when `LockoutEnabled` is true.
- **B2B Onboarding Gate:** Self-registered accounts (`AccountController.Register`) create a `Customer` with `IsActive = false`, an `AuthUser` with `EmailConfirmed = false`, a `CustomerAccount`, a `User` profile, and an optional `Address`. Login blocks users until `EmailConfirmed == true` AND `Customer.IsActive == true` (unless `SuperAdmin`).
- **Issued Cookie Claims:** `ClaimTypes.Name`, `ClaimTypes.Email`, `UserId`, `SecurityStamp`, `TenantId`, `CustomerId` (if applicable), and one or more `ClaimTypes.Role` claims (combining tenant `Users.Role` and global `AuthUser.Roles`).

### Multi-Tenant Resolution Flow
1. On **Login (`POST /Account/Login`)**, the user enters a `TenantCode` (optionally saved in `SavedTenantCode` HttpOnly cookie). `AccountController` resolves it via `ITenantService.GetTenantById(model.TenantCode)` and sets the active tenant before querying `AuthUsers` and `Users`.
2. On **subsequent requests**, the inline middleware in `Program.cs:92-119` runs **after `UseAuthentication()`** and **before `UseAuthorization()`**:
   - Reads the `TenantId` claim if authenticated → `GetTenantById(tenantId)`.
   - Falls back to `Request.Host` → `GetTenantByHost(host)` (exact host match, then wildcard `*`).
   - Stores the resolved `Tenant` in the scoped `TenantService`, which `ApplicationDbContext.OnConfiguring` uses to set PostgreSQL `SearchPath={tenant.SchemaName},dbo,public` and EF global query filters.

```mermaid
sequenceDiagram
    actor User as B2B User
    participant Browser
    participant Pipeline as ASP.NET Pipeline
    participant TenantMW as Tenant Middleware
    participant AcctCtrl as AccountController
    participant TenantSvc as TenantService
    participant PG as PostgreSQL (dbo + tenant schemas)

    User->>Browser: Submit Login (TenantCode, UserName, Password)
    Browser->>AcctCtrl: POST /Account/Login (AntiForgeryToken)
    AcctCtrl->>TenantSvc: GetTenantById(TenantCode)
    TenantSvc->>PG: SELECT * FROM dbo.OurCustomers WHERE IsActive=true
    PG-->>TenantSvc: Active Tenants
    AcctCtrl->>TenantSvc: SetCurrentTenant(tenant)
    AcctCtrl->>PG: Query AuthUsers + Roles (BCrypt.Verify, Lockout, EmailConfirmed)
    AcctCtrl->>PG: Query tenant Users & Customers (IsActive check)
    AcctCtrl-->>Browser: Set-Cookie AutoPartsAuth (Claims: UserId, TenantId, CustomerId, Roles, SecurityStamp)

    Note over Browser,PG: Subsequent Authenticated Request
    Browser->>Pipeline: GET /Home/Search?query=VOL-62700 (Cookie: AutoPartsAuth)
    Pipeline->>Pipeline: UseAuthentication() -> Decrypt Cookie via DataProtection-Keys
    Pipeline->>TenantMW: Extract TenantId claim (fallback: Host header)
    TenantMW->>TenantSvc: GetTenantById(tenantId) + SetCurrentTenant(tenant)
    Pipeline->>Pipeline: UseAuthorization() -> Check [Authorize] / Roles
    Pipeline->>PG: ApplicationDbContext sets SearchPath={Schema},dbo,public + TenantId filters
    PG-->>Browser: Tenant-scoped HTML/JSON Response
```

---

## 10. Core Business Workflows & Data Flow

### Workflow A: Two-Stage Catalog Search (`HomeController.Search`)
1. User submits a query (`VOL-62700`, OE number, EAN, or product name) with optional `numberType`, `brands`, `categories`, `page`, `pageSize`.
2. **Query Normalization:** Strips spaces, hyphens, and dots (`cleanedQuery`).
3. **Stage 1 (Fast-Path B-Tree Exact Lookup):** Queries `dbo."OEMNumbers"` with exact equality (`CleanedOemNumber == cleanedQuery`, hitting partitioned B-Tree indexes in sub-millisecond time) and `StorefrontProductsUnionSql` (single materialized `UNION ALL` of global `dbo."Products"` + tenant-local `"Products"`) matching `CleanedProductNumber`, `EanNumber`, or matched `oemProductKeys`.
4. **Stage 2 (Broad GIN Fallback):** Only if Stage 1 returns zero hits, falls back to PostgreSQL `ILike` queries backed by `pg_trgm` GIN indexes on `ProductNumber`, `CleanedProductNumber`, `productName`, `brandName`.
5. **Enrichment:** `BuildProductListViewModel` loads images (with `CloneProductKey` fallback), multi-warehouse stock (`Inventory` + `SupplierWarehouses`), and calculates B2B net/gross prices via `PriceCalculationService` (using 2-min cached customer group & active discount rules).

### Workflow B: Cart & Order Placement (`CartController` → `CheckoutController`)
1. User clicks **Sepete Ekle** (`POST /Cart/AddToCart`) with `productKey` and `quantity`. `CartController` verifies stock, computes unit price/tax via `PriceCalculationService`, and upserts `Cart` + `CartItem`.
2. On `POST /Checkout/PlaceOrder`:
   - Loads user's `CartItems`, recalculates prices, and checks stock.
   - If payment method is `kredi_karti`, calls `IPaymentService.ProcessPaymentAsync(...)` (currently `MockPaymentService`).
   - Within a DB transaction, creates `Order`, `OrderItems`, `Payment`, decrements stock (`Inventory` / `Products`), writes `StockMovements`, updates `CustomerAccounts` & `AccountTransactions` (for `cari` credit account), clears `CartItems`, and redirects to `Checkout/Success`.

```mermaid
sequenceDiagram
    actor Dealer as B2B Dealer
    participant UI as Razor View (Search / Cart / Checkout)
    participant HomeC as HomeController
    participant CartC as CartController
    participant CheckC as CheckoutController
    participant Price as PriceCalculationService
    participant Pay as MockPaymentService
    participant PG as PostgreSQL

    Note over Dealer,PG: 1. Two-Stage Catalog Search
    Dealer->>UI: Search "VOL-62700"
    UI->>HomeC: GET /Home/Search?query=VOL-62700
    HomeC->>PG: Exact B-Tree lookup on OEMNumbers + StorefrontProductsUnionSql
    alt No exact hits
        HomeC->>PG: GIN pg_trgm ILike fallback on Products
    end
    HomeC->>Price: CalculatePriceAsync (2-min IMemoryCache for group & campaigns)
    Price->>PG: Fetch CustomerGroupPricing / Discounts (on cache miss)
    HomeC->>PG: Load AllImages (with CloneProductKey fallback) + Warehouse Inventory
    HomeC-->>UI: Render Search.cshtml (Liste / 11-Col Tablo)

    Note over Dealer,PG: 2. Add to Cart & Checkout
    Dealer->>UI: Click "Sepete Ekle" (qty=2)
    UI->>CartC: POST /Cart/AddToCart
    CartC->>Price: CalculatePriceAsync
    CartC->>PG: Upsert Cart + CartItem
    CartC-->>UI: Updated Cart Summary

    Dealer->>UI: Submit Checkout (Address + PaymentMethod)
    UI->>CheckC: POST /Checkout/PlaceOrder
    opt PaymentMethod == kredi_karti
        CheckC->>Pay: ProcessPaymentAsync (Mock: 4444*=OK)
        Pay-->>CheckC: PaymentResult
    end
    CheckC->>PG: BEGIN TX -> Insert Order, OrderItems, Payment, StockMovements -> Update Inventory & CustomerAccount -> Clear Cart -> COMMIT
    CheckC-->>UI: Redirect /Checkout/Success/{orderId}
```

---

## 11. Infrastructure, Caching, Background Jobs & Integrations

### Hosting & Deployment Topology (Verified from `scratch/deploy.py` & Server Ops Context)
- **Production Runtime:** Linux VPS running **Kestrel** as a `systemd` service (`emp.service`) in `/var/www/emp` with `ASPNETCORE_ENVIRONMENT=Production`.
- **Reverse Proxy & TLS:** **Nginx** terminates HTTPS (`b2b.globalveloparts.com` / `www.b2b.globalveloparts.com`) using Let's Encrypt certificates managed by `certbot.timer`, forwarding HTTP traffic to local Kestrel.
- **Database Hosting:** PostgreSQL running on the server (`Database=postgres` with `SearchPath=dbo,public` in production `appsettings.Production.json`; `AutoPartsDB` in development/template).
- **Deployment Mechanism:** Manual developer-triggered Python script (`scratch/deploy.py` — gitignored) that runs `dotnet publish`, packages binaries/views/static assets (with an explicit `ALWAYS_UPLOAD` list for `EMP.dll`, `EMP.Views.dll`, `velo-theme.css`, `velo-auth.css`, `logo-velo.png`, `_Layout.cshtml`), transfers via SSH/SFTP, clears precompressed `.gz`/`.br` files where needed, and restarts `emp.service`. **No CI/CD pipeline (GitHub Actions / Docker / Kubernetes) exists** in the repository.

### Caching & Background Processing
- **In-Memory Cache (`IMemoryCache`):**
  - `B2BHeaderViewComponent`: 15-minute per-tenant FX rate cache (`b2b_fx_rates_{tenantId}`).
  - `PriceCalculationService`: 2-minute cache for user group, customer group, and active campaigns.
  - `RapidCatalogService`: Caches external RapidAPI vehicle/category/article lookups.
  - *Limitation:* Single-node in-process cache only; cannot be shared across multiple app instances without Redis.
- **Background Worker (`SupplierSyncBackgroundService`):**
  - Polls `SupplierSyncQueues` (`WHERE IsSynced = false`) one row at a time, queries RapidAPI (`GetArticleDetailsByNoAsync`), persists articles/OEMs via `SyncArticlesAndOemsToDbAsync`, and sleeps 1.5s between items (10s when empty). Errors are caught and recorded in `ErrorMessage`, marking `IsSynced = true` to avoid infinite retry loops.

```mermaid
flowchart LR
    subgraph Dev["Developer Workstation (Windows)"]
        Git["Git Repo (main / feature/velo-v2-adapt / design/velo-ui)"]
        DeployPy["scratch/deploy.py (dotnet publish + SFTP + systemd restart)"]
    end

    subgraph GH["Source Control"]
        GitHub["GitHub Private Repo (muzafferilgin/emp)"]
    end

    subgraph ProdVPS["Production Linux VPS"]
        Nginx["Nginx + Let's Encrypt (certbot.timer)"]
        Systemd["systemd: emp.service (/var/www/emp)"]
        Kestrel["ASP.NET Core 9 Kestrel Process"]
        MemCache["In-Process IMemoryCache"]
        BgSync["SupplierSyncBackgroundService"]
        DiskKeys["DataProtection-Keys/ & wwwroot/img/"]
        PG[("PostgreSQL (dbo + tenant schemas + OEMNumbers_p0..p9)")]
    end

    subgraph External["Third-Party Services"]
        RapidAPI["RapidAPI Auto Parts Catalog"]
        ObjStore["Object Storage (tecdoc2025/brands)"]
        CDN["Public CDNs (Bootstrap, jQuery, Select2, Swiper, SweetAlert2, FontAwesome)"]
    end

    Git <--> GitHub
    Git --> DeployPy
    DeployPy -- "SSH / SFTP" --> Systemd
    Nginx --> Kestrel
    Systemd --> Kestrel
    Kestrel --> MemCache
    Kestrel --> BgSync
    Kestrel --> DiskKeys
    Kestrel --> PG
    BgSync --> RapidAPI
    Kestrel --> RapidAPI
    Kestrel --> ObjStore
    Nginx -. "Browser fetches assets" .-> CDN
```

---

## 12. Technical Audit & Architectural Findings

> **Verification Legend:** Every finding below is marked **[VERIFIED]** (directly observed in source code) or **[UNVERIFIED / ASSUMPTION]** (cannot be confirmed solely from repository files).

| ID | Category | Finding & Evidence | Severity | Recommended Solution |
| :--- | :--- | :--- | :---: | :--- |
| **A-01** | Architecture | **[VERIFIED] God Controller (`Controllers/AdminController.cs`):** 7,326 lines, 146 public actions spanning catalog, orders, users, tenants, warehouses, imports, and API sync. High merge-conflict risk and low maintainability. | **High** | Decompose into cohesive controllers (`AdminProductController`, `AdminOrderController`, `AdminCustomerController`, `AdminTenantController`, `AdminImportController`) and move business logic into application services. |
| **A-02** | Architecture | **[VERIFIED] God Service (`Services/External/RapidCatalogService.cs`):** 3,500 lines mixing HTTP client calls, DTO mapping, caching, VIN decoding, and direct EF Core database writes (`SyncArticlesAndOemsToDbAsync`). | **High** | Split into `IRapidApiClient` (pure HTTP), `CatalogSyncService` (DB persistence), and `VinDecoderService`. |
| **A-03** | Routing | **[VERIFIED] Duplicate Class-Level Route Prefixes:** Both `AdminController` and `BrandController` declare `[Route("yoneticim")]` and `[Route("Admin")]`. Any colliding action name causes ambiguous route exceptions at runtime. | **Medium** | Assign distinct route prefixes or migrate admin controllers into an ASP.NET Core `Area("Admin")` with standard routing. |
| **A-04** | Incomplete / Dead Code | **[VERIFIED] Unused `IPermissionService`:** Registered in `Program.cs:33` with `RoleEntityPermissions` table, but `HasPermissionAsync` is never invoked in any controller, filter, or view. | **Medium** | Implement an `IAuthorizationHandler` / `[RequirePermission(entity, action)]` attribute backed by `IPermissionService` (with caching), or remove the dead abstraction. |
| **A-05** | Incomplete Feature | **[VERIFIED] Mock Payment Gateway in Production DI:** `Program.cs:31` binds `IPaymentService` to `MockPaymentService` (approves cards starting with `4444`, sleeps 1s). | **Critical** | Implement a real Turkish POS/PSP adapter (iyzico, PayTR, Garanti/İşbank 3D Secure) and gate `MockPaymentService` strictly behind `env.IsDevelopment()`. |
| **A-06** | Incomplete Feature | **[VERIFIED] Missing Email / SMTP Delivery:** `AccountController.Register` and `ForgotPassword` generate `EmailVerificationToken` / `ResetPasswordToken` in `AuthUserTokens` and display success messages, but never send emails. | **High** | Add an `IEmailService` (SMTP / SendGrid / Resend) and wire it into `Register`, `ForgotPassword`, and order confirmation flows. |
| **A-07** | Incomplete Feature | **[VERIFIED] Static Demo Data in Storefront Modals & Home Cards:** `_B2BModals.cshtml` (Cari Ekstre rows, Sanal POS submit alert, Kargo Takip static box, Mutabakat alert) and `Home/Index.cshtml` ("Sizin için" / "Popüler" / "Starline" / "Günün Parçası") use client-side static datasets rather than live DB queries. | **Medium** | Bind `_B2BModals` to real `AccountTransactions`, `Shipments`, and `Orders` endpoints; load Home showcase sections from curated DB queries/cached endpoints. |
| **A-08** | Database Design | **[VERIFIED] EF Migration Drift & SQL Server Scaffold Remnants:** Only 1 EF migration (`InitialPostgres`) exists, while `ApplicationDbContext.cs` still has SQL Server expressions (`(getdate())`, `datetime`, `dbo`) and production indexes/partitions were applied manually via scripts. | **High** | Standardize schema migrations using versioned SQL migrations (Flyway/DbUp) or reconciled EF Core migrations; replace `getdate()`/`datetime` with PostgreSQL `now()`/`timestamp`. |
| **A-09** | Database Design | **[VERIFIED] Partial Multi-Tenant Query Filters:** Only 6 of 73 entities (`Product`, `User`, `Customer`, `Order`, `Manufacturer`, `Address`) have EF `HasQueryFilter` on `TenantId`. Financial/cart/inventory entities (`CartItem`, `CashTransaction`, `Invoice`, `Payment`, `Inventory`, `Discount`) rely solely on schema `SearchPath` or manual joins. | **Medium** | Audit every tenant-owned table to ensure consistent schema isolation or `TenantId` filtering across all queries and raw SQL unions. |
| **A-10** | Repository Hygiene | **[VERIFIED] Root-Level Ad-Hoc Scripts & Artifacts:** 80+ `.py`/`.sql`/`.ps1` scripts, DB dumps, and `publish_output/` exist in the working directory (mitigated by `.gitignore`, but increases local confusion). | **Low** | Move operational/ETL scripts into a dedicated `tools/` directory or separate ETL repository. |

---

## 13. Security Assessment

| ID | Vulnerability / Risk | Evidence (File & Line) | Severity | Remediation |
| :--- | :--- | :--- | :---: | :--- |
| **S-01** | **[VERIFIED] Hardcoded Fallback Database Credentials** in source code (`OnConfiguring` fallback connection string contains plaintext DB password). | `Data/ApplicationDbContext.cs:186,222` | **Critical** | Remove hardcoded fallback connection strings immediately; fail fast if `DefaultConnection` is missing; rotate the database password. |
| **S-02** | **[VERIFIED] String-Interpolated Raw SQL `SET search_path`** using `targetTenant.SchemaName` without strict identifier validation. | `Controllers/AdminController.cs:1245,4442` | **High** | Validate `SchemaName` against a strict regex (`^[a-zA-Z_][a-zA-Z0-9_]*$`) and allowlist against `OurCustomers` before executing `SET search_path`. |
| **S-03** | **[VERIFIED] 17 `[HttpPost]` Actions Missing `[ValidateAntiForgeryToken]`** across `AdminController` (11), `SiparisTedarikController` (5), and `FinanceController` (1). | `AdminController.cs` (L453, 462, 471, 480, 673, 729, 738, 754, 783, 1222, 4424), `FinanceController.cs:27`, `SiparisTedarikController.cs` (L79, 194, 228, 270, 381) | **High** | Apply `[AutoValidateAntiforgeryToken]` globally in `AddControllersWithViews` and pass `RequestVerificationToken` headers in AJAX POST calls. |
| **S-04** | **[VERIFIED] Cookie `SecurityStamp` Never Validated:** `Login` embeds `SecurityStamp` in cookie claims and `ResetPassword` rotates it, but `AddCookie()` has no `OnValidatePrincipal` check—compromised cookies remain valid for up to 30 days after password reset. | `Program.cs:44-53`, `AccountController.cs:239,379` | **High** | Implement `CookieAuthenticationEvents.OnValidatePrincipal` (cached briefly in `IMemoryCache`) to reject cookies whose `SecurityStamp` no longer matches `AuthUsers`. |
| **S-05** | **[VERIFIED] Unencrypted DataProtection Keys on Disk:** `DataProtection-Keys/` is persisted to filesystem without encryption-at-rest (`ProtectKeysWith...`). | `Program.cs:38-42` | **Medium** | Restrict OS filesystem permissions (`chmod 700` owned by service user) or protect keys with a certificate/KMS. |
| **S-06** | **[VERIFIED] Missing Rate Limiting on Auth & Search Endpoints:** No ASP.NET Core `AddRateLimiter` middleware is configured for `Login`, `Register`, `ForgotPassword`, or expensive `Search` queries. | `Program.cs` | **Medium** | Enable built-in .NET 9 `AddRateLimiter` with fixed/sliding window policies on `/Account/Login`, `/Account/ForgotPassword`, and `/Home/Search`. |
| **S-07** | **[UNVERIFIED] Server-Side Secret Storage:** Production `appsettings.Production.json` and `scratch/deploy.py` are gitignored (good), but live file permissions and DB role least-privilege on the VPS could not be audited from the repository alone. | `.gitignore` | **Info** | Verify `chmod 600` on `appsettings.Production.json` and use a non-superuser PostgreSQL role for the app connection string. |

---

## 14. Performance & Scalability Assessment

| ID | Bottleneck / Constraint | Evidence | Impact | Recommended Fix |
| :--- | :--- | :--- | :---: | :--- |
| **P-01** | **[VERIFIED] Per-Request Synchronous DB Connection in `TenantService`:** Registered as `Scoped` (`Program.cs:34`); constructor opens a new synchronous `NpgsqlConnection` and queries `dbo."OurCustomers"` on **every HTTP request** (even static-like or AJAX calls). | `Services/TenantService.cs:15-44`, `Program.cs:34` | **Critical** | Cache active tenants in `IMemoryCache` (5–15 min TTL, invalidated on tenant admin updates) via a `Singleton` store, keeping only `_currentTenant` in the `Scoped` accessor. |
| **P-02** | **[VERIFIED] Multi-Instance Scaling Blocked by In-Process State:** `IMemoryCache`, local filesystem `DataProtection-Keys/`, and in-process `SupplierSyncBackgroundService` assume a single server instance. | `Program.cs:27,35,38-42` | **High** | To scale horizontally beyond 1 VPS: move caching & DataProtection keys to **Redis**, and extract `SupplierSyncBackgroundService` into a dedicated worker process with row-level `FOR UPDATE SKIP LOCKED` queue claiming. |
| **P-03** | **[VERIFIED] Massive Monolithic `ApplicationDbContext` (73 DbSets):** Large EF Core model increases cold-start model-building time and memory footprint per DbContext. | `Data/ApplicationDbContext.cs` (2,505L) | **Medium** | Use EF Core compiled models (`dotnet ef dbcontext optimize`) or split into bounded contexts (`CatalogDbContext`, `CommerceDbContext`, `IdentityDbContext`). |
| **P-04** | **[VERIFIED] Startup Synchronous Seeding in Request Host:** `DbInitializer.Initialize(context, env)` runs synchronously on every app startup inside `Program.cs:61-75`. | `Program.cs:61-75`, `Data/DbInitializer.cs` (860L) | **Low** | Gate seeding behind a configuration flag or CLI command in production to ensure fast zero-downtime restarts. |
| **P-05** | **[VERIFIED] Search Engine Optimization Status:** Two-stage search (`HomeController.Search`) with exact B-Tree `OEMNumbers` lookup + single `StorefrontProductsUnionSql` + GIN `pg_trgm` fallback + 2-min `PriceCalculationService` cache already reduced real-world search latency from ~17s to ~2.5–3s. | `Controllers/HomeController.cs`, `Services/PriceCalculationService.cs` | **Positive** | Further reduce latency to <500ms by eliminating `TenantService` per-request DB hits (P-01) and materializing/indexing a unified search view or OpenSearch/Meilisearch index as catalog exceeds 1M+ rows. |

---

## 15. Prioritized Recommendations

### Phase 1 — Immediate Security & Quick Performance Wins (1–3 Days)
1. **Eliminate Hardcoded DB Credentials (`S-01`):** Remove fallback passwords in `Data/ApplicationDbContext.cs:186,222` and rotate the DB password.
2. **Cache `TenantService` Lookups (`P-01`):** Stop opening a synchronous `NpgsqlConnection` on every request; cache `dbo."OurCustomers"` in `IMemoryCache`.
3. **Global CSRF Protection & `search_path` Validation (`S-02`, `S-03`):** Add `[AutoValidateAntiforgeryToken]` globally and enforce a strict schema-name regex allowlist before `SET search_path`.
4. **Validate `SecurityStamp` & Add Rate Limiting (`S-04`, `S-06`):** Wire `OnValidatePrincipal` on `AutoPartsAuth` cookie and add `.NET 9` rate limiting on auth and search endpoints.

### Phase 2 — Production Completeness (1–2 Weeks)
5. **Replace `MockPaymentService` (`A-05`):** Integrate a real 3D Secure payment provider and restrict mock payments to `Development`.
6. **Add Real Email Service (`A-06`):** Wire SMTP/API email delivery for registration verification, password resets, and order notifications.
7. **Bind Remaining Storefront Modals & Home Showcases to Live Data (`A-07`):** Connect `_B2BModals` (Cari Ekstre, Kargo Takip, Mutabakat) and Home showcase cards to real database queries.
8. **Enforce `IPermissionService` (`A-04`):** Activate policy-based CRUD authorization for `RoleEntityPermissions` across Admin endpoints.

### Phase 3 — Structural Refactoring & Scale-Out Readiness (2–6 Weeks)
9. **Decompose `AdminController` & `RapidCatalogService` (`A-01`, `A-02`, `A-03`):** Split into focused area controllers and single-responsibility services; resolve the `AdminController`/`BrandController` route overlap.
10. **Reconcile Database Migrations (`A-08`):** Capture all production indexes, partitions (`OEMNumbers_p0..p9`), and PostgreSQL-native defaults in versioned migrations.
11. **Horizontal Scale Prep (`P-02`):** Adopt Redis for distributed cache/DataProtection keys and `FOR UPDATE SKIP LOCKED` for `SupplierSyncBackgroundService` if multi-node deployment is planned.

---

## 16. Technical Glossary

| Term | Meaning in EMP Context |
| :--- | :--- |
| **OE / OEM Number** | Original Equipment Manufacturer part number (stored in partitioned `dbo."OEMNumbers"` with normalized `CleanedOemNumber` for fast lookup). |
| **ProductKey** | Composite string identifier (`{Brand}_{CleanedPartNo}` or UUID/key) used as the primary key of `Products` and foreign key across catalog, cart, inventory, and orders. |
| **CloneProductKey / `GlobalCloneMappings`** | Mechanism linking tenant-local products to global catalog products so local items inherit global images, OEM references, and technical criteria. |
| **StorefrontProductsUnionSql** | Raw SQL `UNION ALL` query combining global `dbo."Products"` with tenant-schema `"Products"` for unified B2B catalog search. |
| **Tenant / `OurCustomers`** | Multi-tenant customer organization record defining `TenantId`, `Host`, optional `SchemaName`, and optional `ConnectionString`. |
| **Cari / `CustomerAccounts`** | Turkish B2B current-account (credit ledger) tracking dealer balance, credit limit, and debit/credit `AccountTransactions`. |
| **VIN (Şasi No)** | 17-character Vehicle Identification Number decoded via `HomeController.SearchByVin` and `RapidCatalogService` to match exact vehicle/engine variants. |
| **VeloB2B Theme (`velo-theme.css`)** | Storefront design system (navy `#0B2545`, emerald `#128058`, light/dark CSS tokens) applied exclusively to customer-facing views while keeping `_AdminLayout.cshtml` isolated. |
| **K-Type (`VehicleOldId`)** | Standard automotive catalog vehicle/engine type identifier used to map vehicles to compatible part categories and articles. |
