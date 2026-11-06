using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using EMP.Models;

namespace EMP.Data;

public static class DbInitializer
{
    public static void Initialize(ApplicationDbContext context, IWebHostEnvironment env)
    {
        // Set command timeout to 5 minutes to prevent index creation on large tables from timing out
        context.Database.SetCommandTimeout(300);

        // GeliÅŸtirme aÅŸamasÄ±nda temiz kurulum
        // context.Database.EnsureDeleted();
        context.Database.EnsureCreated();

        // Align DB Schema for ProductKey refactoring (skip on PostgreSQL since it was handled during migration)
        if (context.Database.ProviderName != "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            AlignProductKeySchema(context);
            
            // Align DB Schema for Warehouses and Shelves
            AlignWarehouseSchema(context);

            // Align DB Schema for SupplierSyncQueue
            AlignSupplierSyncQueueSchema(context);
        }
        
        // 0. Seed Identity (Roles & SuperUser)
        SeedIdentity(context);
        
        try {
             // 1. Matched Data (B2B -> Product + OEM + ProductVehicleCompat) YÃ¼kle
             LoadMatchedData(context, env);
        } catch (Exception ex) {
             Console.WriteLine($"Error loading matched data: {ex.Message}");
             if (ex.InnerException != null) Console.WriteLine($"Inner: {ex.InnerException.Message}");
        }

        // 2. TecDoc (Marka/Model/Motor) Verileri YÃ¼kle
        // Veri varsa atla (Ama EnsureDeleted yaptÄ±ÄŸÄ±mÄ±z iÃ§in her seferinde Ã§alÄ±ÅŸacak artÄ±k)
        if (context.Manufacturers.Any()) return;

        var jsonDir = Path.Combine(env.WebRootPath, "json");
        if (!Directory.Exists(jsonDir)) return;

        var files = Directory.GetFiles(jsonDir, "*_data.json");
        Console.WriteLine($"Found {files.Length} JSON files to process.");
        
        foreach (var file in files)
        {
            try 
            {
                var jsonContent = File.ReadAllText(file);
                var makerData = JsonSerializer.Deserialize<JsonMaker>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                
                if (makerData != null && !string.IsNullOrEmpty(makerData.maker))
                {
                    // Üretici var mı kontrol et
                    var manufacturer = context.Manufacturers.FirstOrDefault(b => b.CompanyName == makerData.maker);
                    if (manufacturer == null) {
                        manufacturer = new Manufacturer { CompanyName = makerData.maker, IsActive = true };
                        context.Manufacturers.Add(manufacturer);
                        context.SaveChanges();
                    }
                    
                    if (makerData.models != null)
                    {
                        foreach (var modelJson in makerData.models)
                        {
                            var vModel = new VehicleModel
                            {
                                ManufacturerId = manufacturer.ManufacturerId,
                                ModelOldId = int.TryParse(modelJson.ModelId, out int mid) ? mid : null,
                                ModelName = ExtractModelName(modelJson.modelName),
                                ProductionYears = ExtractYears(modelJson.modelName),
                                GroupLabel = modelJson.modelName
                            };
                            context.VehicleModels.Add(vModel);
                            context.SaveChanges(); 
                            
                            if (modelJson.engines != null)
                            {
                                var vehicles = new List<Vehicle>();
                                foreach (var engineJson in modelJson.engines)
                                {
                                    vehicles.Add(new Vehicle
                                    {
                                        ModelId = vModel.ModelId,
                                        ManufacturerId = manufacturer.ManufacturerId,
                                        EShortName = engineJson.value, 
                                        EngineDesc = engineJson.text,
                                        GroupLabel = engineJson.group,
                                        FuelType = engineJson.fuelType,
                                        KWPower = ParseKw(engineJson.text),
                                        Hpower = ParseHp(engineJson.text),
                                        ProductionPeriod = ExtractYears(engineJson.text)
                                    });
                                }
                                context.Vehicles.AddRange(vehicles);
                                context.SaveChanges();
                            }

                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing file {Path.GetFileName(file)}: {ex.Message}");
            }
        }
    }
    
    private static void SeedIdentity(ApplicationDbContext context)
    {
        // 1. Rollere Bak/Ekle
        var superAdminRole = context.AuthRoles.FirstOrDefault(r => r.RoleName == "SuperAdmin");
        if (superAdminRole == null)
        {
            superAdminRole = new AuthRole 
            { 
                RoleName = "SuperAdmin", 
                NormalizedRoleName = "SUPERADMIN",
                ConcurrencyStamp = Guid.NewGuid().ToString()
            };
            context.AuthRoles.Add(superAdminRole);
            Console.WriteLine("SuperAdmin role created.");
        }

        var customerRole = context.AuthRoles.FirstOrDefault(r => r.RoleName == "Customer");
        if (customerRole == null)
        {
            customerRole = new AuthRole
            {
                RoleName = "Customer",
                NormalizedRoleName = "CUSTOMER",
                ConcurrencyStamp = Guid.NewGuid().ToString()
            };
            context.AuthRoles.Add(customerRole);
            Console.WriteLine("Customer role created.");
        }

        context.SaveChanges();

        // 2. Kullan─▒c─▒ya Bak/Ekle
        var superUser = context.AuthUsers.FirstOrDefault(u => u.UserName == "muzaffer");
        if (superUser == null)
        {
            superUser = new AuthUser
            {
                UserName = "muzaffer",
                NormalizedUserName = "MUZAFFER",
                Email = "muzcuk.ilgin@gmail.com",
                NormalizedEmail = "MUZCUK.ILGIN@GMAIL.COM",
                EmailConfirmed = true,
                SecurityStamp = Guid.NewGuid().ToString(),
                ConcurrencyStamp = Guid.NewGuid().ToString(),
                LockoutEnabled = true,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Muzaffer123!")
            };
            context.AuthUsers.Add(superUser);
            context.SaveChanges();
            
            // Rol├╝ Ata
            superUser.Roles.Add(superAdminRole);
            context.SaveChanges();
            Console.WriteLine("Superuser 'muzaffer' created and assigned to SuperAdmin role.");
        }
        else if (string.IsNullOrEmpty(superUser.PasswordHash))
        {
            superUser.PasswordHash = BCrypt.Net.BCrypt.HashPassword("Muzaffer123!");
            context.SaveChanges();
            Console.WriteLine("Superuser 'muzaffer' password hash updated.");
        }

        // 3. User (Profil) Tablosuna Ekle
        var profile = context.Users.FirstOrDefault(u => u.Email == "muzcuk.ilgin@gmail.com");
        if (profile == null)
        {
            profile = new User
            {
                FirstName = "Muzaffer",
                LastName = "─▒lgin",
                Email = "muzcuk.ilgin@gmail.com",
                IdentityUserId = superUser.Id,
                CreatedAt = DateTime.Now
            };
            context.Users.Add(profile);
            context.SaveChanges();
            Console.WriteLine("User profile for Muzaffer İlgin created.");
        }
    }
    
    public static void LoadMatchedData(ApplicationDbContext context, IWebHostEnvironment env)
    {
        var jsonFile = Path.Combine(env.WebRootPath, "Matched_Data.json");
        if (!File.Exists(jsonFile)) return;

        if (context.Products.Any()) return;

        try
        {
            var jsonContent = File.ReadAllText(jsonFile);
            var items = JsonSerializer.Deserialize<List<TransferData>>(jsonContent);
            
            if (items == null) return;
            
            Console.WriteLine($"Importing {items.Count} matched records...");
            
            // Gruplama: Her PartNumber benzersiz bir ÃœrÃ¼n olmalÄ±
            var grouped = items.GroupBy(x => x.PartNumber);
            
            int count = 0;
            foreach (var group in grouped)
            {
                var partNum = group.Key;
                if(string.IsNullOrEmpty(partNum)) partNum = "UNKNOWN";

                // ÃœrÃ¼n OluÅŸtur (Product)
                // ProductName = PartNumber olarak kullanÄ±yoruz
                var product = new Product
                {
                    ProductName = partNum, 
                    CreatedAt = DateTime.Now,
                    IsActive = true
                };
                context.Products.Add(product);
                
                // OEM Number OluÅŸtur (PartNumber'Ä± buraya da ekliyoruz)
                var oem = new Oemnumber 
                {
                    Product = product,
                    OemNumber = partNum,
                    Manufacturer = "GENERIC" // Bilinmiyor
                };
                context.Oemnumbers.Add(oem);
                
                // Uyumluluk (Compat)
                foreach (var item in group)
                {
                    string notes = $"Make: {item.Brand}, Model: {item.EGM_ModelName}, EGM_IDs: {item.EGM_ID_0}-{item.EGM_ID_1}-{item.EGM_ID_2}-{item.EGM_ID_3}-{item.EGM_ID_4}-{item.EGM_ID_5}";
                    
                    var compat = new ProductVehicleCompat
                    {
                        Product = product,
                        // Not: VehicleModel iliÅŸkilendirmesi henÃ¼z yok, ileride EGM ID'leri Ã¼zerinden yapÄ±lacak.
                        VehicleBrand = item.Brand, // NotMapped alan
                        CompatibilityNotes = notes,
                        Tecdoc = item.Match_Source 
                    };
                    context.ProductVehicleCompats.Add(compat);
                }
                
                count++;
                if (count % 500 == 0)
                {
                    context.SaveChanges(); 
                    context.ChangeTracker.Clear();
                }
            }
            context.SaveChanges();
            Console.WriteLine("Matched Data Import Completed.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error importing matched data: {ex.Message}");
            if (ex.InnerException != null) Console.WriteLine($"Inner: {ex.InnerException.Message}");
            throw; // HatayÄ± yukarÄ± fÄ±rlat ki ana dÃ¶ngÃ¼de yakalansÄ±n
        }
    }
    
    // Helper Classes
    private class JsonMaker {
        public string maker { get; set; } = "";
        public string makerId { get; set; } = "";
        public List<JsonModel>? models { get; set; }
    }
    
    private class JsonModel {
        public string ModelId { get; set; } = "";
        public string modelName { get; set; } = "";
        public List<JsonEngine>? engines { get; set; }
    }
    
    private class JsonEngine {
        public string value { get; set; } = ""; 
        public string text { get; set; } = ""; 
        public string group { get; set; } = ""; 
        public string fuelType { get; set; } = ""; 
    }
    
    private class TransferData
    {
        public string PartNumber { get; set; } = "";
        public string Brand { get; set; } = "";
        public string ModelDetails { get; set; } = ""; 
        public int? EGM_ID_0 { get; set; }
        public int? EGM_ID_1 { get; set; }
        public int? EGM_ID_2 { get; set; }
        public int? EGM_ID_3 { get; set; }
        public int? EGM_ID_4 { get; set; }
        public int? EGM_ID_5 { get; set; }
        public string Match_Source { get; set; } = "";
        public string EGM_ModelName { get; set; } = "";
    }
    
    // Regex Helpers
    private static string? ExtractYears(string text) {
        if (string.IsNullOrEmpty(text)) return null;
        var match = Regex.Match(text, @"\(\d{4}\s*-\s*[\d\w\.]*\)");
        return match.Success ? match.Value.Trim('(', ')') : null;
    }
    
    private static string ExtractModelName(string text) {
        if (string.IsNullOrEmpty(text)) return text;
        return Regex.Replace(text, @"\s*\(\d{4}\s*-\s*[\d\w\.]*\)$", "").Trim();
    }
    
    private static string? ParseKw(string text) {
        if (string.IsNullOrEmpty(text)) return null;
        var match = Regex.Match(text, @"(\d+)\s*kW");
        return match.Success ? match.Groups[1].Value : null;
    }
    
    private static string? ParseHp(string text) {
        if (string.IsNullOrEmpty(text)) return null;
        var match = Regex.Match(text, @"(\d+)\s*hp");
        return match.Success ? match.Groups[1].Value : null;
    }

    private static void AlignProductKeySchema(ApplicationDbContext context)
    {
        try
        {
            Console.WriteLine("Checking database schema alignment for ProductKey...");
            
            // 0. Optimize Vehicles table indexes for high-performance lookups
            OptimizeVehiclesIndexes(context);

            // Align Categories table columns for missing Level, IsActive, Slug, and Description
            AlignCategoriesSchema(context);

            // Align Manufacturers table columns for missing ModelsSynced
            AlignManufacturersSchema(context);

            // 1. Ensure Products.product_key exists (in case it is missing)
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Products]') AND name = N'product_key')
                BEGIN
                    ALTER TABLE [dbo].[Products] ADD [product_key] [nvarchar](200) NULL;
                END
            ");

            // Ensure Products.CleanedProductNumber computed column exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Products]') AND name = N'CleanedProductNumber')
                BEGIN
                    ALTER TABLE [dbo].[Products] ADD CleanedProductNumber AS (CONVERT([varchar](50),replace(replace(replace([ProductNumber],' ',''),'-',''),'.','')));
                END
            ");

            // Populating Products.product_key if null
            ExecuteSqlSilent(context, @"
                UPDATE p
                SET p.product_key = CAST(p.manufacturerId AS NVARCHAR(10)) + '-' + 
                                  UPPER(REPLACE(REPLACE(p.productNumber, ' ', ''), '-', '')) + '-' + 
                                  CAST(ISNULL(a.GenericArticleId, 0) AS NVARCHAR(10))
                FROM Products p
                LEFT JOIN Articles a ON p.productId = a.productId
                WHERE p.product_key IS NULL;
            ");

            // Ensure Product.product_key has unique index
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = N'UQ_Product_ProductKey' AND object_id = OBJECT_ID(N'[dbo].[Products]'))
                BEGIN
                    CREATE UNIQUE INDEX [UQ_Product_ProductKey] ON [dbo].[Products] ([product_key]) WHERE [product_key] IS NOT NULL;
                END
            ");

            // Ensure Products.CleanedProductNumber has non-clustered index
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = N'IX_Products_CleanedProductNumber' AND object_id = OBJECT_ID(N'[dbo].[Products]'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Products_CleanedProductNumber] ON [dbo].[Products] ([CleanedProductNumber]);
                END
            ");

            // 2. Align dependent tables
            AlignTableProductKey(context, "CustomerGroupPricing", "FK__CustomerG__produ__2739D489");
            AlignTableProductKey(context, "AllImages", "FK_AllImages_Products_Key");
            AlignTableProductKey(context, "Articles", "FK_Articles_Products_Key");
            AlignTableProductKey(context, "CartItems", "FK_CartItems_Products_Key");
            AlignTableProductKey(context, "Inventory", "FK__Inventory__produ__37703C52");
            AlignTableProductKey(context, "OrderItems", "FK_OrderItems_Products_Key");
            AlignTableProductKey(context, "ProductVehicleCompat", "FK_ProductVehicleCompat_Products_Key");
            AlignTableProductKey(context, "StockMovements", "FK_StockMovements_Products_Key");
            AlignTableProductKey(context, "PriceHistory", "FK__PriceHist__produ__3D2915A8");
            AlignTableProductKey(context, "ProductReviews", "FK__ProductRe__produ__2AD55B43");
            AlignTableProductKey(context, "PurchaseOrderItems", "FK__PurchaseO__produ__24285DB4");
            AlignTableProductKey(context, "OEMNumbers", "FK_OEMNumbers_Products_Key");
            AlignTableProductKey(context, "ProductCriteriaValues", "FK_ProductCriteriaValues_Products_Key");


            // 3. Align OEMNumbers table columns
            AlignOEMNumbersColumns(context);

            // 4. Align AllImages table columns
            AlignAllImagesColumns(context);

            Console.WriteLine("Database schema alignment for ProductKey completed successfully.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error aligning database schema: {ex.Message}");
            if (ex.InnerException != null) Console.WriteLine($"Inner: {ex.InnerException.Message}");
        }
    }

    private static void AlignOEMNumbersColumns(ApplicationDbContext context)
    {
        try
        {
            if (!TableExists(context, "OEMNumbers")) return;

            Console.WriteLine("Aligning OEMNumbers table columns...");

            // Ensure SearchLevel exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = 'SearchLevel' AND object_id = OBJECT_ID('OEMNumbers'))
                BEGIN
                    ALTER TABLE OEMNumbers ADD SearchLevel NVARCHAR(100) NULL;
                END
            ");

            // Ensure ReferenceType exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = 'ReferenceType' AND object_id = OBJECT_ID('OEMNumbers'))
                BEGIN
                    ALTER TABLE OEMNumbers ADD ReferenceType NVARCHAR(50) NULL;
                END
            ");

            // Ensure CleanedOemNumber computed column exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = 'CleanedOemNumber' AND object_id = OBJECT_ID('OEMNumbers'))
                BEGIN
                    ALTER TABLE OEMNumbers ADD CleanedOemNumber AS (CONVERT([varchar](50),replace(replace(replace([oem_number],' ',''),'-',''),'.','')));
                END
            ");

            // Ensure CleanedOemNumber non-clustered index exists on the local table (if not a synonym)
            ExecuteSqlSilent(context, @"
                IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'OEMNumbers')
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_OEMNumbers_CleanedOemNumber' AND object_id = OBJECT_ID('OEMNumbers'))
                    BEGIN
                        CREATE NONCLUSTERED INDEX IX_OEMNumbers_CleanedOemNumber ON OEMNumbers(CleanedOemNumber);
                    END
                END
            ");

            // Ensure CleanedOemNumber computed column and index exist on partition databases (production)
            string[] dbPartitions = { "globalv7_muzcuk1", "globalv7_muzcuk2", "globalv7_muzcuk5" };
            foreach (var dbName in dbPartitions)
            {
                ExecuteSqlSilent(context, $@"
                    IF DB_ID('{dbName}') IS NOT NULL
                    BEGIN
                        EXEC {dbName}.sys.sp_executesql N'
                            IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = ''CleanedOemNumber'' AND object_id = OBJECT_ID(''dbo.OEMNumbers''))
                            BEGIN
                                ALTER TABLE dbo.OEMNumbers ADD CleanedOemNumber AS (CONVERT([varchar](50),replace(replace(replace([oem_number],'' '',''''),''-'',''''),''.'','''')));
                            END
                            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = ''IX_OEMNumbers_CleanedOemNumber'' AND object_id = OBJECT_ID(''dbo.OEMNumbers''))
                            BEGIN
                                CREATE NONCLUSTERED INDEX IX_OEMNumbers_CleanedOemNumber ON dbo.OEMNumbers(CleanedOemNumber);
                            END
                        ';
                    END
                ");
            }

            // Ensure OEMNumbers_View exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT 1 FROM sys.views WHERE name = 'OEMNumbers_View')
                BEGIN
                    EXEC('CREATE VIEW dbo.OEMNumbers_View AS 
                          SELECT 
                              oemId, oem_number, Tecdoc, ECENorm, VINTo, WVANumber, Barkod, 
                              manufacturer, ReferenceInfo, manufacturerId, product_key, SearchLevel, ReferenceType, CleanedOemNumber
                          FROM dbo.OEMNumbers WITH (NOLOCK)');
                END
            ");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to align OEMNumbers: {ex.Message}");
        }
    }

    private static void AlignAllImagesColumns(ApplicationDbContext context)
    {
        try
        {
            if (!TableExists(context, "AllImages")) return;

            Console.WriteLine("Aligning AllImages table columns...");

            // Ensure S3Url exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = 'S3Url' AND object_id = OBJECT_ID('AllImages'))
                BEGIN
                    ALTER TABLE AllImages ADD S3Url NVARCHAR(500) NULL;
                END
            ");

            // Ensure MediaType exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = 'MediaType' AND object_id = OBJECT_ID('AllImages'))
                BEGIN
                    ALTER TABLE AllImages ADD MediaType NVARCHAR(50) NULL;
                END
            ");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to align AllImages columns: {ex.Message}");
        }
    }

    private static void AlignCategoriesSchema(ApplicationDbContext context)
    {
        try
        {
            if (!TableExists(context, "Categories")) return;

            Console.WriteLine("Aligning Categories table columns...");

            // Ensure level exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Categories]') AND name = N'level')
                BEGIN
                    ALTER TABLE [dbo].[Categories] ADD [level] INT NOT NULL DEFAULT 1;
                END
            ");

            // Ensure is_active exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Categories]') AND name = N'is_active')
                BEGIN
                    ALTER TABLE [dbo].[Categories] ADD [is_active] BIT NOT NULL DEFAULT 1;
                END
            ");

            // Ensure slug exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Categories]') AND name = N'slug')
                BEGIN
                    ALTER TABLE [dbo].[Categories] ADD [slug] NVARCHAR(255) NULL;
                END
            ");

            // Ensure description exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Categories]') AND name = N'description')
                BEGIN
                    ALTER TABLE [dbo].[Categories] ADD [description] NVARCHAR(MAX) NULL;
                END
            ");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to align Categories columns: {ex.Message}");
        }
    }

    private static void AlignManufacturersSchema(ApplicationDbContext context)
    {
        try
        {
            if (!TableExists(context, "Manufacturers")) return;

            Console.WriteLine("Aligning Manufacturers table columns...");

            // Ensure ModelsSynced exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = 'ModelsSynced' AND object_id = OBJECT_ID('Manufacturers'))
                BEGIN
                    ALTER TABLE Manufacturers ADD ModelsSynced BIT NULL;
                END
            ");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to align Manufacturers schema: {ex.Message}");
        }
    }

    private static void OptimizeVehiclesIndexes(ApplicationDbContext context)
    {
        try
        {
            if (!TableExists(context, "Vehicles")) return;

            Console.WriteLine("Optimizing Vehicles table indexes for catalog searches...");

            // Ensure model_oldId and manufacturerOldId composite index exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = N'IX_Vehicles_ModelOldId_ManufacturerOldId' AND object_id = OBJECT_ID(N'[dbo].[Vehicles]'))
                BEGIN
                    CREATE INDEX [IX_Vehicles_ModelOldId_ManufacturerOldId] ON [dbo].[Vehicles] ([model_oldId], [manufacturerOldId]);
                END
            ");

            // Ensure vehicle_oldId index exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = N'IX_Vehicles_VehicleOldId' AND object_id = OBJECT_ID(N'[dbo].[Vehicles]'))
                BEGIN
                    CREATE INDEX [IX_Vehicles_VehicleOldId] ON [dbo].[Vehicles] ([vehicle_oldId]);
                END
            ");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to optimize Vehicles indexes: {ex.Message}");
        }
    }



    private static void AlignTableProductKey(ApplicationDbContext context, string tableName, string preferredFkName)
    {
        try
        {
            if (!TableExists(context, tableName)) return;

            Console.WriteLine($"Aligning ProductKey for table: {tableName}...");

            // 1. Add product_key column if not exists
            ExecuteSqlSilent(context, $@"
                IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE name = 'product_key' AND object_id = OBJECT_ID('{tableName}'))
                BEGIN
                    ALTER TABLE {tableName} ADD product_key NVARCHAR(200) NULL;
                END
            ");

            // 2. Populate product_key from Products if productId column exists
            ExecuteSqlSilent(context, $@"
                IF EXISTS (SELECT 1 FROM sys.columns WHERE LOWER(name) = 'productid' AND object_id = OBJECT_ID('{tableName}'))
                BEGIN
                    IF EXISTS (SELECT 1 FROM sys.columns WHERE name = 'ProductID' AND object_id = OBJECT_ID('{tableName}'))
                    BEGIN
                        EXEC('UPDATE t SET t.product_key = p.product_key FROM {tableName} t JOIN Products p ON t.ProductID = p.productId WHERE t.product_key IS NULL');
                    END
                    ELSE
                    BEGIN
                        EXEC('UPDATE t SET t.product_key = p.product_key FROM {tableName} t JOIN Products p ON t.productId = p.productId WHERE t.product_key IS NULL');
                    END
                END
            ");

            // 3. Drop legacy foreign key pointing to productId dynamically
            string dropFkSql = $@"
                DECLARE @fkName NVARCHAR(255);
                SELECT TOP 1 @fkName = fk.name 
                FROM sys.foreign_keys fk
                JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
                WHERE fk.parent_object_id = OBJECT_ID('{tableName}') AND LOWER(c.name) = 'productid';
                
                IF @fkName IS NOT NULL
                BEGIN
                    EXEC('ALTER TABLE {tableName} DROP CONSTRAINT [' + @fkName + ']');
                END
            ";
            ExecuteSqlSilent(context, dropFkSql);

            // 4. Add new foreign key to Products(product_key)
            if (!string.IsNullOrEmpty(preferredFkName))
            {
                string addFkSql = $@"
                    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = '{preferredFkName}')
                    BEGIN
                        IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_Product_ProductKey' AND object_id = OBJECT_ID('Products'))
                        BEGIN
                            ALTER TABLE {tableName} ADD CONSTRAINT {preferredFkName} FOREIGN KEY (product_key) REFERENCES Products(product_key);
                        END
                    END
                ";
                ExecuteSqlSilent(context, addFkSql);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to align ProductKey for {tableName}: {ex.Message}");
        }
    }

    private static bool TableExists(ApplicationDbContext context, string tableName)
    {
        try
        {
            using (var command = context.Database.GetDbConnection().CreateCommand())
            {
                command.CommandText = $"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = '{tableName}'";
                context.Database.OpenConnection();
                using (var result = command.ExecuteReader())
                {
                    return result.HasRows;
                }
            }
        }
        catch
        {
            return false;
        }
        finally
        {
            context.Database.CloseConnection();
        }
    }

    private static void ExecuteSqlSilent(ApplicationDbContext context, string sql)
    {
        try
        {
            using (var command = context.Database.GetDbConnection().CreateCommand())
            {
                command.CommandText = sql;
                command.CommandTimeout = 300; // Set command timeout to 5 minutes to prevent index creation timeouts
                context.Database.OpenConnection();
                command.ExecuteNonQuery();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"SQL Warning: {ex.Message} while executing:\n{sql}");
        }
        finally
        {
            context.Database.CloseConnection();
        }
    }

    private static void AlignWarehouseSchema(ApplicationDbContext context)
    {
        try
        {
            Console.WriteLine("Checking database schema alignment for Warehouses and Shelves...");

            // 1. Create SupplierWarehouses Table if not exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SupplierWarehouses' AND schema_id = SCHEMA_ID('dbo'))
                BEGIN
                    CREATE TABLE [dbo].[SupplierWarehouses] (
                        [WarehouseId] INT IDENTITY(1,1) NOT NULL,
                        [WarehouseName] NVARCHAR(150) NOT NULL,
                        [Priority] INT NULL,
                        [IsActive] BIT NOT NULL DEFAULT 1,
                        [AccountingCode] NVARCHAR(100) NULL,
                        [SupplierId] INT NULL,
                        [CreatedAt] DATETIME NOT NULL DEFAULT GETDATE(),
                        CONSTRAINT [PK_SupplierWarehouses] PRIMARY KEY CLUSTERED ([WarehouseId] ASC),
                        CONSTRAINT [FK_SupplierWarehouses_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [dbo].[Suppliers] ([SupplierId]) ON DELETE SET NULL
                    );
                END
            ");

            // 2. Create SupplierWarehouseShelves Table if not exists
            ExecuteSqlSilent(context, @"
                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SupplierWarehouseShelves' AND schema_id = SCHEMA_ID('dbo'))
                BEGIN
                    CREATE TABLE [dbo].[SupplierWarehouseShelves] (
                        [ShelfId] INT IDENTITY(1,1) NOT NULL,
                        [ShelfName] NVARCHAR(150) NOT NULL,
                        [WarehouseId] INT NOT NULL,
                        [Priority1] INT NOT NULL DEFAULT 1,
                        [Priority2] INT NOT NULL DEFAULT 1,
                        [IsClosedToReservation] BIT NOT NULL DEFAULT 0,
                        [IsActive] BIT NOT NULL DEFAULT 1,
                        [CreatedAt] DATETIME NOT NULL DEFAULT GETDATE(),
                        CONSTRAINT [PK_SupplierWarehouseShelves] PRIMARY KEY CLUSTERED ([ShelfId] ASC),
                        CONSTRAINT [FK_SupplierWarehouseShelves_SupplierWarehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [dbo].[SupplierWarehouses] ([WarehouseId]) ON DELETE CASCADE
                    );
                END
            ");

            // 3. Seed Warehouses if empty
            if (!context.SupplierWarehouses.Any())
            {
                Console.WriteLine("Seeding default warehouses...");
                var wSamsun = new SupplierWarehouse { WarehouseName = "Samsun", Priority = 1, IsActive = true, AccountingCode = "SAMSUN DEPO" };
                var wAnkara = new SupplierWarehouse { WarehouseName = "Ankara", Priority = 2, IsActive = true, AccountingCode = "ANKARA Depo" };
                var wIhracat = new SupplierWarehouse { WarehouseName = "IHRACAT", Priority = 3, IsActive = true, AccountingCode = "IHRACAT DEPO" };
                var wDof = new SupplierWarehouse { WarehouseName = "DOF DEPO", Priority = 4, IsActive = true, AccountingCode = "DOF DEPO" };
                var wBaski = new SupplierWarehouse { WarehouseName = "BASKI DEGISIM", Priority = 5, IsActive = true, AccountingCode = "BASKI DEGISIM" };

                context.SupplierWarehouses.AddRange(wSamsun, wAnkara, wIhracat, wDof, wBaski);
                context.SaveChanges();

                Console.WriteLine("Seeding default shelves...");
                // Samsun Shelves
                context.SupplierWarehouseShelves.AddRange(
                    new SupplierWarehouseShelf { WarehouseId = wSamsun.WarehouseId, ShelfName = "RAF1", Priority1 = 1, Priority2 = 1, IsClosedToReservation = false },
                    new SupplierWarehouseShelf { WarehouseId = wSamsun.WarehouseId, ShelfName = "RAF2", Priority1 = 2, Priority2 = 1, IsClosedToReservation = true },
                    new SupplierWarehouseShelf { WarehouseId = wSamsun.WarehouseId, ShelfName = "MALKABUL", Priority1 = 1, Priority2 = 2, IsClosedToReservation = true },
                    new SupplierWarehouseShelf { WarehouseId = wSamsun.WarehouseId, ShelfName = "RAF3", Priority1 = 1, Priority2 = 3, IsClosedToReservation = true },
                    new SupplierWarehouseShelf { WarehouseId = wSamsun.WarehouseId, ShelfName = "DEPO TRANSFER", Priority1 = 1, Priority2 = 3, IsClosedToReservation = true },
                    new SupplierWarehouseShelf { WarehouseId = wSamsun.WarehouseId, ShelfName = "KAYIP", Priority1 = 1, Priority2 = 4, IsClosedToReservation = true },
                    new SupplierWarehouseShelf { WarehouseId = wSamsun.WarehouseId, ShelfName = "Y4", Priority1 = 1000, Priority2 = 1000, IsClosedToReservation = true }
                );

                // Ankara Shelves
                context.SupplierWarehouseShelves.AddRange(
                    new SupplierWarehouseShelf { WarehouseId = wAnkara.WarehouseId, ShelfName = "MALKABUL", Priority1 = 1, Priority2 = 1, IsClosedToReservation = true },
                    new SupplierWarehouseShelf { WarehouseId = wAnkara.WarehouseId, ShelfName = "RAF1", Priority1 = 1, Priority2 = 2, IsClosedToReservation = false }
                );

                context.SaveChanges();
                Console.WriteLine("Warehouse and shelf seeding completed successfully.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during warehouse/shelf schema alignment: {ex.Message}");
            if (ex.InnerException != null) Console.WriteLine($"Inner: {ex.InnerException.Message}");
        }
    }

    private static void AlignSupplierSyncQueueSchema(ApplicationDbContext context)
    {
        try
        {
            if (TableExists(context, "SupplierSyncQueue")) return;

            Console.WriteLine("Creating SupplierSyncQueue table...");
            ExecuteSqlSilent(context, @"
                CREATE TABLE [dbo].[SupplierSyncQueue] (
                    [QueueId] INT IDENTITY(1,1) NOT NULL,
                    [BrandName] NVARCHAR(255) NOT NULL,
                    [PartNumber] NVARCHAR(255) NOT NULL,
                    [IsSynced] BIT NOT NULL DEFAULT 0,
                    [SyncedAt] DATETIME NULL,
                    [ErrorMessage] NVARCHAR(MAX) NULL,
                    CONSTRAINT [PK_SupplierSyncQueue] PRIMARY KEY CLUSTERED ([QueueId] ASC)
                );
            ");
            Console.WriteLine("SupplierSyncQueue table created successfully.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Failed to align SupplierSyncQueue: {ex.Message}");
        }
    }
}

