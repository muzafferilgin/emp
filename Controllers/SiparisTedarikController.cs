using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace EMP.Controllers;

[Authorize(Roles = "SuperAdmin,Admin")]
public class SiparisTedarikController : Controller
{
    private readonly ApplicationDbContext _context;

    public SiparisTedarikController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var purchaseOrders = await _context.PurchaseOrders
            .Include(p => p.Supplier)
            .Include(p => p.PurchaseOrderItems)
            .OrderByDescending(p => p.PurchaseOrderId)
            .ToListAsync();

        ViewBag.Vendors = await _context.Customers
            .Where(c => !c.IsDeleted && (c.CariType == "Vendor" || c.CariType == "Both"))
            .OrderBy(c => c.CompanyName)
            .ToListAsync();

        return View(purchaseOrders);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vendors = await _context.Customers
            .Where(c => !c.IsDeleted && (c.CariType == "Vendor" || c.CariType == "Both"))
            .OrderBy(c => c.CompanyName)
            .ToListAsync();

        var warehouses = await _context.SupplierWarehouses
            .Where(w => w.IsActive)
            .OrderBy(w => w.WarehouseName)
            .ToListAsync();

        ViewBag.Vendors = vendors;
        ViewBag.Warehouses = warehouses;

        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        var po = await _context.PurchaseOrders
            .Include(p => p.Supplier)
            .Include(p => p.PurchaseOrderItems)
                .ThenInclude(poi => poi.Product)
            .FirstOrDefaultAsync(p => p.PurchaseOrderId == id);

        if (po == null)
        {
            TempData["Error"] = "Alım siparişi bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(po);
    }

    [HttpPost]
    public async Task<IActionResult> CreateSiparisTedarikforManual([FromBody] JsonElement body)
    {
        int saticiKoduId = -1;
        int hedefDepoId = -1;
        int sevkAdresiId = -1;
        string notlar = "";
        string kurTuru = "1";
        string alimTuru = "";
        decimal alimmaliyet = 0m;

        if (body.ValueKind != JsonValueKind.Undefined)
        {
            if (body.TryGetProperty("SaticiKoduId", out var sProp)) int.TryParse(sProp.GetString() ?? sProp.GetRawText(), out saticiKoduId);
            if (body.TryGetProperty("hedefDepoId", out var hProp)) int.TryParse(hProp.GetString() ?? hProp.GetRawText(), out hedefDepoId);
            if (body.TryGetProperty("SevkAdresiId", out var saProp)) int.TryParse(saProp.GetString() ?? saProp.GetRawText(), out sevkAdresiId);
            if (body.TryGetProperty("Notlar", out var nProp)) notlar = nProp.GetString() ?? "";
            if (body.TryGetProperty("KurTuru", out var kProp)) kurTuru = kProp.GetString() ?? "1";
            if (body.TryGetProperty("AlimTuru", out var aProp)) alimTuru = aProp.GetString() ?? "";
            if (body.TryGetProperty("alimmaliyet", out var mProp)) decimal.TryParse((mProp.GetString() ?? mProp.GetRawText()).Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out alimmaliyet);
        }

        if (saticiKoduId <= 0)
        {
            // Fallback manual parsing if single quoted JSON
            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync();
            saticiKoduId = ParseInt(rawBody, "SaticiKoduId");
            hedefDepoId = ParseInt(rawBody, "hedefDepoId");
            sevkAdresiId = ParseInt(rawBody, "SevkAdresiId");
            notlar = ParseString(rawBody, "Notlar");
            kurTuru = ParseString(rawBody, "KurTuru");
            alimTuru = ParseString(rawBody, "AlimTuru");
            alimmaliyet = ParseDecimal(rawBody, "alimmaliyet");
        }

        if (saticiKoduId <= 0)
        {
            return Json(new { StatusCode = 1, Message = "Satıcı kodu seçimi yapılmalı !" });
        }

        // Ensure Supplier record exists in Suppliers table for FK integrity
        var supplier = await _context.Suppliers.FindAsync(saticiKoduId);
        if (supplier == null)
        {
            var customer = await _context.Customers.FindAsync(saticiKoduId);
            if (customer != null)
            {
                supplier = new Supplier
                {
                    SupplierId = customer.CustomerId,
                    SupplierName = customer.CompanyName,
                    Phone = customer.Phone,
                    TaxNumber = customer.TaxNumber,
                    PreferredCurrency = customer.PreferredCurrency
                };
                _context.Suppliers.Add(supplier);
                await _context.SaveChangesAsync();
            }
        }

        string currencyCode = kurTuru switch
        {
            "2" => "USD",
            "3" => "EUR",
            _ => "TRY"
        };

        decimal exchangeRate = 1.0m;
        if (currencyCode != "TRY")
        {
            var rate = await _context.ExchangeRates
                .Where(r => r.CurrencyCode == currencyCode && r.IsActive == true)
                .OrderByDescending(r => r.RateDate)
                .FirstOrDefaultAsync();
            if (rate != null)
            {
                exchangeRate = rate.RateValue;
            }
        }

        var po = new PurchaseOrder
        {
            SupplierId = saticiKoduId,
            OrderDate = DateOnly.FromDateTime(DateTime.Today),
            ExpectedDeliveryDate = DateOnly.FromDateTime(DateTime.Today.AddDays(7)),
            TotalAmount = 0m,
            CurrencyCode = currencyCode,
            ExchangeRateToTry = exchangeRate,
            Status = "Draft",
            Notes = string.IsNullOrEmpty(notlar) ? null : notlar
        };

        _context.PurchaseOrders.Add(po);
        await _context.SaveChangesAsync();

        // Store active PurchaseOrderId in cookie
        Response.Cookies.Append("ActivePurchaseOrderId", po.PurchaseOrderId.ToString(), new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddHours(2),
            HttpOnly = true
        });

        return Json(new
        {
            StatusCode = 0,
            Message = "Success",
            Items = new
            {
                KurCarpani = exchangeRate,
                KurTuru = currencyCode
            }
        });
    }

    [HttpPost]
    public async Task<IActionResult> ParcaAra([FromBody] JsonElement body)
    {
        string arananKelime = "";
        if (body.ValueKind != JsonValueKind.Undefined && body.TryGetProperty("arananKelime", out var prop))
        {
            arananKelime = prop.GetString() ?? "";
        }

        if (string.IsNullOrEmpty(arananKelime))
        {
            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync();
            arananKelime = ParseString(rawBody, "arananKelime");
        }

        if (string.IsNullOrEmpty(arananKelime))
        {
            return Content("<div class='alert alert-warning'>Kelime girilmeli !</div>");
        }

        var cleanedWord = arananKelime.Replace(" ", "").ToUpper();
        var products = await _context.Products
            .Include(p => p.TaxRate)
            .Where(p => !p.IsDeleted &&
                       (p.ProductName.Contains(arananKelime) ||
                        p.ProductNumber.Contains(arananKelime) ||
                        (p.CleanedProductNumber != null && p.CleanedProductNumber.Contains(cleanedWord))))
            .Take(50)
            .ToListAsync();

        return PartialView("_ProductSearchResults", products);
    }

    [HttpPost]
    public async Task<IActionResult> SatirBilgileriGetir([FromBody] JsonElement body)
    {
        long parcaKartiId = 0;
        if (body.ValueKind != JsonValueKind.Undefined && body.TryGetProperty("parcaKartiId", out var prop))
        {
            if (prop.ValueKind == JsonValueKind.Number) parcaKartiId = prop.GetInt64();
            else if (prop.ValueKind == JsonValueKind.String) long.TryParse(prop.GetString(), out parcaKartiId);
        }

        if (parcaKartiId == 0)
        {
            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync();
            long.TryParse(ParseString(rawBody, "parcaKartiId"), out parcaKartiId);
        }

        var product = await _context.Products
            .Include(p => p.TaxRate)
            .FirstOrDefaultAsync(p => p.ProductId == parcaKartiId);

        if (product == null)
        {
            return Json(new { StatusCode = 1, Message = "Ürün bulunamadı." });
        }

        return Json(new
        {
            StatusCode = 0,
            Items = new
            {
                ParcaKartiId = product.ProductId,
                ParcaNo = product.ProductNumber,
                ParcaAdi = product.ProductName,
                PaketlemeAdedi = product.PackagingUnit ?? 1,
                BirimFiyat = product.BasePrice ?? 0.00m,
                AlimIskontoOran = 0m,
                KDVOrani = product.TaxRate?.TaxRate1 ?? 20.0m
            }
        });
    }

    [HttpPost]
    public async Task<IActionResult> YeniSiparisTedarikDetaylari([FromBody] JsonElement body)
    {
        int poId = 0;
        if (Request.Cookies.TryGetValue("ActivePurchaseOrderId", out var poIdStr))
        {
            int.TryParse(poIdStr, out poId);
        }

        PurchaseOrder? po = null;
        if (poId > 0)
        {
            po = await _context.PurchaseOrders
                .Include(p => p.PurchaseOrderItems)
                .FirstOrDefaultAsync(p => p.PurchaseOrderId == poId);
        }

        if (po == null)
        {
            // Fallback: Get most recent draft purchase order
            po = await _context.PurchaseOrders
                .Include(p => p.PurchaseOrderItems)
                .Where(p => p.Status == "Draft")
                .OrderByDescending(p => p.PurchaseOrderId)
                .FirstOrDefaultAsync();
        }

        if (po == null)
        {
            return Json(new { StatusCode = 1, Message = "Aktif alım siparişi bulunamadı." });
        }

        JsonElement listElement = default;
        if (body.ValueKind != JsonValueKind.Undefined && body.TryGetProperty("detayListesi", out var dProp))
        {
            listElement = dProp;
        }
        else
        {
            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync();
            try
            {
                var doc = JsonDocument.Parse(rawBody);
                if (doc.RootElement.TryGetProperty("detayListesi", out var dPropRaw))
                {
                    listElement = dPropRaw;
                }
            }
            catch { }
        }

        if (listElement.ValueKind != JsonValueKind.Array)
        {
            return Json(new { StatusCode = 1, Message = "Ürün listesi alınamadı." });
        }

        if (po.PurchaseOrderItems.Any())
        {
            _context.PurchaseOrderItems.RemoveRange(po.PurchaseOrderItems);
        }

        decimal totalAmount = 0m;

        foreach (var item in listElement.EnumerateArray())
        {
            long parcaKartiId = 0;
            int adet = 0;
            decimal birimFiyat = 0m;

            if (item.TryGetProperty("ParcaKartiId", out var pProp))
            {
                long.TryParse(pProp.GetString() ?? pProp.GetRawText(), out parcaKartiId);
            }
            if (item.TryGetProperty("Adet", out var aProp))
            {
                int.TryParse(aProp.GetString() ?? aProp.GetRawText(), out adet);
            }
            if (item.TryGetProperty("BirimFiyat", out var fProp))
            {
                var fStr = (fProp.GetString() ?? fProp.GetRawText()).Replace(",", ".");
                decimal.TryParse(fStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out birimFiyat);
            }

            if (parcaKartiId > 0 && adet > 0)
            {
                var product = await _context.Products.FindAsync(parcaKartiId);
                if (product != null)
                {
                    var poItem = new PurchaseOrderItem
                    {
                        PurchaseOrderId = po.PurchaseOrderId,
                        ProductKey = product.ProductKey,
                        Quantity = adet,
                        UnitCost = birimFiyat
                    };
                    _context.PurchaseOrderItems.Add(poItem);
                    totalAmount += adet * birimFiyat;
                }
            }
        }

        po.TotalAmount = totalAmount;
        po.Status = "Completed";
        await _context.SaveChangesAsync();

        Response.Cookies.Delete("ActivePurchaseOrderId");

        return Json(new { StatusCode = 0, Message = "Başarıyla kaydedildi." });
    }

    [HttpPost]
    public async Task<IActionResult> TabloyuAktar(IFormFile? alimFatura, int SaticiKoduId)
    {
        if (alimFatura == null || alimFatura.Length == 0)
        {
            return Json(new { IsSuccess = false, Items = "Lütfen geçerli bir dosya yükleyiniz." });
        }

        try
        {
            var tempFolder = Path.Combine(Directory.GetCurrentDirectory(), "scratch", "uploads");
            if (!Directory.Exists(tempFolder)) Directory.CreateDirectory(tempFolder);

            var tempFileName = Guid.NewGuid().ToString() + Path.GetExtension(alimFatura.FileName);
            var tempFilePath = Path.Combine(tempFolder, tempFileName);

            using (var stream = new FileStream(tempFilePath, FileMode.Create))
            {
                await alimFatura.CopyToAsync(stream);
            }

            var pythonPath = Path.Combine(Directory.GetCurrentDirectory(), ".venv", "Scripts", "python.exe");
            var scriptPath = Path.Combine(Directory.GetCurrentDirectory(), "scratch", "parse_excel.py");

            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = pythonPath,
                Arguments = $"\"{scriptPath}\" \"{tempFilePath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8
            };

            using var process = System.Diagnostics.Process.Start(startInfo);
            if (process == null)
            {
                return Json(new { IsSuccess = false, Items = "Dosya işleme servis hatası." });
            }

            string output = await process.StandardOutput.ReadToEndAsync();
            string error = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            try { System.IO.File.Delete(tempFilePath); } catch { }

            if (process.ExitCode != 0)
            {
                return Json(new { IsSuccess = false, Items = $"Ayrıştırma hatası: {error}" });
            }

            var parsedItems = JsonSerializer.Deserialize<List<ParsedExcelItem>>(output);
            if (parsedItems == null || parsedItems.Count == 0)
            {
                return Json(new { IsSuccess = false, Items = "Dosyada aktarılacak uygun veri bulunamadı." });
            }

            var mappedItems = new List<object>();
            foreach (var parsed in parsedItems)
            {
                if (string.IsNullOrEmpty(parsed.ProductNumber)) continue;

                var cleanedNum = CleanNumber(parsed.ProductNumber);
                var product = await _context.Products
                    .Include(p => p.TaxRate)
                    .FirstOrDefaultAsync(p => p.ProductNumber == parsed.ProductNumber || (p.CleanedProductNumber != null && p.CleanedProductNumber == cleanedNum));

                if (product != null)
                {
                    mappedItems.Add(new
                    {
                        ParcaKartiId = product.ProductId,
                        ParcaNo = product.ProductNumber,
                        ParcaAdi = product.ProductName,
                        Miktar = parsed.Quantity,
                        BirimFiyat = parsed.UnitPrice > 0 ? parsed.UnitPrice : (product.BasePrice ?? 0.00m),
                        AlimIskontoOran = 0m,
                        KDVOrani = product.TaxRate?.TaxRate1 ?? 20.0m
                    });
                }
            }

            if (!mappedItems.Any())
            {
                return Json(new { IsSuccess = false, Items = "Eşleşen ürün bulunamadı." });
            }

            return Json(new { IsSuccess = true, Items = mappedItems });
        }
        catch (Exception ex)
        {
            return Json(new { IsSuccess = false, Items = $"Sistem hatası: {ex.Message}" });
        }
    }

    [HttpGet]
    public async Task<IActionResult> SaticininSevkAdresleriniGetir(int saticiKartId)
    {
        var addresses = await _context.Addresses
            .Where(a => a.CustomerId == saticiKartId && !a.IsDeleted)
            .Select(a => new
            {
                SevkAdresiId = a.AddressId,
                SevkAdresiAdi = string.IsNullOrEmpty(a.AddressName) ? (a.AddressLine1 ?? "Adres " + a.AddressId) : a.AddressName
            })
            .ToListAsync();

        return Json(addresses);
    }

    [HttpGet]
    public async Task<IActionResult> SaticininDeposunuGetir(int saticiKartId)
    {
        var customer = await _context.Customers.FindAsync(saticiKartId);
        if (customer != null && !string.IsNullOrEmpty(customer.TargetWarehouse))
        {
            if (int.TryParse(customer.TargetWarehouse, out int whId))
            {
                return Json(whId);
            }
            var wh = await _context.SupplierWarehouses.FirstOrDefaultAsync(w => w.WarehouseName == customer.TargetWarehouse);
            if (wh != null)
            {
                return Json(wh.WarehouseId);
            }
        }

        var defaultWh = await _context.SupplierWarehouses.FirstOrDefaultAsync(w => w.IsActive);
        if (defaultWh != null)
        {
            return Json(defaultWh.WarehouseId);
        }

        return Json(null);
    }

    private int ParseInt(string body, string key)
    {
        var val = ParseString(body, key);
        int.TryParse(val, out int res);
        return res;
    }

    private decimal ParseDecimal(string body, string key)
    {
        var val = ParseString(body, key);
        decimal.TryParse(val.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal res);
        return res;
    }

    private string ParseString(string body, string key)
    {
        if (string.IsNullOrEmpty(body) || !body.Contains(key)) return string.Empty;
        var idx = body.IndexOf(key);
        var start = body.IndexOf(':', idx);
        if (start == -1) return string.Empty;
        start++;
        var end = body.IndexOf(',', start);
        if (end == -1) end = body.IndexOf('}', start);
        if (end == -1) return string.Empty;
        return body.Substring(start, end - start).Trim(' ', '"', '\'', '\r', '\n');
    }

    private string CleanNumber(string number)
    {
        if (string.IsNullOrEmpty(number)) return string.Empty;
        var sb = new StringBuilder();
        foreach (var c in number)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        }
        return sb.ToString().ToUpper();
    }

    private class ParsedExcelItem
    {
        public string ProductNumber { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; } = 0.00m;
    }
}
