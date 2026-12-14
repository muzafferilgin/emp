using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EMP.Data;
using EMP.Models;
using EMP.Services;

namespace EMP.Controllers;

/// <summary>
/// ERP-bağımsız standart REST Entegrasyon API'si (/api/v1/erp/*).
/// SAP, Logo Tiger/Go, Mikro, Netsis, Dia veya özel ERP sistemleri için
/// API Key (SHA-256) + opsiyonel HMAC-SHA256 + IP Allowlist + Idempotency destekler.
/// </summary>
[ApiController]
[Route("api/v1/erp")]
[AllowAnonymous]
public class ErpApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ITenantService _tenantService;
    private readonly ILogger<ErpApiController> _logger;

    public ErpApiController(
        ApplicationDbContext context,
        ITenantService tenantService,
        ILogger<ErpApiController> logger)
    {
        _context = context;
        _tenantService = tenantService;
        _logger = logger;
    }

    // =========================================================================
    // 1. HEALTH / HEARTBEAT
    // =========================================================================

    [HttpGet("health")]
    public async Task<IActionResult> Health()
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var tenant = _tenantService.GetCurrentTenant();
        return Ok(new
        {
            status = "ok",
            tenant = tenant?.TenantId ?? "default",
            erpType = cfg!.ErpType,
            sourceOfTruthPrice = cfg.SourceOfTruthPrice,
            sourceOfTruthStock = cfg.SourceOfTruthStock,
            vatRoundingMode = cfg.VatRoundingMode,
            backorderErpStatus = cfg.BackorderErpStatus,
            serverUtc = DateTime.UtcNow
        });
    }

    // =========================================================================
    // 2. PRODUCT CODE MAPPING (EMP ProductKey <-> ERP ItemCode)
    // =========================================================================

    [HttpPost("products/map")]
    public async Task<IActionResult> MapProducts([FromBody] List<ErpProductMapDto> items)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var idemKey = GetIdempotencyKey();
        if (await IsAlreadyProcessedAsync(idemKey))
            return Ok(new { status = "already_processed", idempotencyKey = idemKey });

        if (items == null || items.Count == 0)
            return BadRequest(new { error = "empty_payload" });

        int inserted = 0, updated = 0;
        var now = DateTime.Now;
        var codes = items.Where(x => !string.IsNullOrWhiteSpace(x.ErpItemCode))
                         .Select(x => x.ErpItemCode!.Trim())
                         .Distinct()
                         .ToList();

        var existing = await _context.ErpProductMappings
            .Where(m => codes.Contains(m.ErpItemCode))
            .ToDictionaryAsync(m => m.ErpItemCode, StringComparer.OrdinalIgnoreCase);

        foreach (var dto in items)
        {
            if (string.IsNullOrWhiteSpace(dto.ErpItemCode) || string.IsNullOrWhiteSpace(dto.ProductKey))
                continue;

            var code = dto.ErpItemCode.Trim();
            if (existing.TryGetValue(code, out var map))
            {
                map.ProductKey = dto.ProductKey.Trim();
                map.ErpBarcode = dto.ErpBarcode?.Trim() ?? map.ErpBarcode;
                map.ErpBrandCode = dto.ErpBrandCode?.Trim() ?? map.ErpBrandCode;
                map.ErpUnitCode = dto.ErpUnitCode?.Trim() ?? map.ErpUnitCode;
                map.ErpVatRate = dto.ErpVatRate ?? map.ErpVatRate;
                map.ErpVatCode = dto.ErpVatCode?.Trim() ?? map.ErpVatCode;
                map.IsActive = dto.IsActive ?? true;
                map.LastSyncedAt = now;
                map.UpdatedAt = now;
                updated++;
            }
            else
            {
                var created = new ErpProductMapping
                {
                    ProductKey = dto.ProductKey.Trim(),
                    ErpItemCode = code,
                    ErpBarcode = dto.ErpBarcode?.Trim(),
                    ErpBrandCode = dto.ErpBrandCode?.Trim(),
                    ErpUnitCode = string.IsNullOrWhiteSpace(dto.ErpUnitCode) ? "ADET" : dto.ErpUnitCode.Trim(),
                    ErpVatRate = dto.ErpVatRate,
                    ErpVatCode = dto.ErpVatCode?.Trim(),
                    IsActive = dto.IsActive ?? true,
                    LastSyncedAt = now,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _context.ErpProductMappings.Add(created);
                existing[code] = created;
                inserted++;
            }
        }

        await _context.SaveChangesAsync();
        await LogSyncAsync(idemKey, "IN", "ProductMap", $"{inserted + updated}", null, "Success", null);
        return Ok(new { status = "ok", inserted, updated });
    }

    // =========================================================================
    // 3. STOCK BATCH SYNC (ERP -> EMP Multi-Warehouse Inventory)
    // =========================================================================

    [HttpPost("stock/batch")]
    public async Task<IActionResult> SyncStockBatch([FromBody] List<ErpStockUpdateDto> items)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var idemKey = GetIdempotencyKey();
        if (await IsAlreadyProcessedAsync(idemKey))
            return Ok(new { status = "already_processed", idempotencyKey = idemKey });

        if (items == null || items.Count == 0)
            return BadRequest(new { error = "empty_payload" });

        var now = DateTime.Now;
        var erpCodes = items.Where(x => !string.IsNullOrWhiteSpace(x.ErpItemCode))
                            .Select(x => x.ErpItemCode!.Trim()).Distinct().ToList();
        var mapByErp = erpCodes.Count > 0
            ? await _context.ErpProductMappings.AsNoTracking()
                .Where(m => erpCodes.Contains(m.ErpItemCode))
                .ToDictionaryAsync(m => m.ErpItemCode, m => m.ProductKey, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var whByCode = await _context.SupplierWarehouses.AsNoTracking()
            .Where(w => w.ErpWarehouseCode != null && w.ErpWarehouseCode != "")
            .ToDictionaryAsync(w => w.ErpWarehouseCode!, w => w.WarehouseId, StringComparer.OrdinalIgnoreCase);

        int updated = 0, inserted = 0, skipped = 0;

        foreach (var dto in items)
        {
            string? pKey = !string.IsNullOrWhiteSpace(dto.ProductKey) ? dto.ProductKey.Trim() : null;
            if (pKey == null && !string.IsNullOrWhiteSpace(dto.ErpItemCode) && mapByErp.TryGetValue(dto.ErpItemCode.Trim(), out var mapped))
                pKey = mapped;

            if (string.IsNullOrWhiteSpace(pKey))
            {
                skipped++;
                continue;
            }

            int? whId = dto.WarehouseId;
            if (!whId.HasValue && !string.IsNullOrWhiteSpace(dto.ErpWarehouseCode) && whByCode.TryGetValue(dto.ErpWarehouseCode.Trim(), out var mappedWh))
                whId = mappedWh;

            var inv = await _context.Inventories
                .FirstOrDefaultAsync(i => i.ProductKey == pKey && i.WarehouseId == whId);

            if (inv != null)
            {
                inv.StockQuantity = dto.StockQuantity;
                if (!string.IsNullOrWhiteSpace(dto.ErpItemCode)) inv.ErpItemCode = dto.ErpItemCode.Trim();
                inv.ErpLastSyncedAt = now;
                updated++;
            }
            else
            {
                _context.Inventories.Add(new Inventory
                {
                    ProductKey = pKey,
                    WarehouseId = whId,
                    StockQuantity = dto.StockQuantity,
                    ErpItemCode = dto.ErpItemCode?.Trim(),
                    ErpLastSyncedAt = now
                });
                inserted++;
            }
        }

        await _context.SaveChangesAsync();
        await LogSyncAsync(idemKey, "IN", "Stock", $"{inserted + updated}", null, "Success", null);
        return Ok(new { status = "ok", inserted, updated, skipped });
    }

    // =========================================================================
    // 4. PRICE BATCH SYNC (ERP -> EMP)
    // =========================================================================

    [HttpPost("prices/batch")]
    public async Task<IActionResult> SyncPricesBatch([FromBody] List<ErpPriceUpdateDto> items)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var idemKey = GetIdempotencyKey();
        if (await IsAlreadyProcessedAsync(idemKey))
            return Ok(new { status = "already_processed", idempotencyKey = idemKey });

        if (items == null || items.Count == 0)
            return BadRequest(new { error = "empty_payload" });

        var now = DateTime.Now;
        var erpCodes = items.Where(x => !string.IsNullOrWhiteSpace(x.ErpItemCode))
                            .Select(x => x.ErpItemCode!.Trim()).Distinct().ToList();
        var mapByErp = erpCodes.Count > 0
            ? await _context.ErpProductMappings.AsNoTracking()
                .Where(m => erpCodes.Contains(m.ErpItemCode))
                .ToDictionaryAsync(m => m.ErpItemCode, m => m.ProductKey, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        int updated = 0, skipped = 0;

        foreach (var dto in items)
        {
            string? pKey = !string.IsNullOrWhiteSpace(dto.ProductKey) ? dto.ProductKey.Trim() : null;
            if (pKey == null && !string.IsNullOrWhiteSpace(dto.ErpItemCode) && mapByErp.TryGetValue(dto.ErpItemCode.Trim(), out var mapped))
                pKey = mapped;

            if (string.IsNullOrWhiteSpace(pKey))
            {
                skipped++;
                continue;
            }

            if (dto.CostPrice.HasValue)
            {
                var invRows = await _context.Inventories.Where(i => i.ProductKey == pKey).ToListAsync();
                foreach (var inv in invRows)
                {
                    inv.CostPrice = dto.CostPrice.Value;
                    if (!string.IsNullOrWhiteSpace(dto.Currency)) inv.CostCurrency = dto.Currency.Trim().ToUpperInvariant();
                    inv.ErpLastSyncedAt = now;
                }
            }

            if (dto.BasePrice.HasValue && string.Equals(cfg!.SourceOfTruthPrice, "ERP", StringComparison.OrdinalIgnoreCase))
            {
                var prod = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == pKey);
                if (prod != null)
                {
                    prod.BasePrice = dto.BasePrice.Value;
                    if (!string.IsNullOrWhiteSpace(dto.Currency)) prod.BaseCurrency = dto.Currency.Trim().ToUpperInvariant();
                    updated++;
                }
                else
                {
                    skipped++;
                }
            }
            else
            {
                updated++;
            }
        }

        await _context.SaveChangesAsync();
        await LogSyncAsync(idemKey, "IN", "Price", $"{updated}", null, "Success", null);
        return Ok(new { status = "ok", updated, skipped });
    }

    // =========================================================================
    // 5. CUSTOMERS UPSERT (ERP -> EMP)
    // =========================================================================

    [HttpPost("customers/upsert")]
    public async Task<IActionResult> UpsertCustomers([FromBody] List<ErpCustomerDto> items)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var idemKey = GetIdempotencyKey();
        if (await IsAlreadyProcessedAsync(idemKey))
            return Ok(new { status = "already_processed", idempotencyKey = idemKey });

        if (items == null || items.Count == 0)
            return BadRequest(new { error = "empty_payload" });

        var now = DateTime.Now;
        int inserted = 0, updated = 0;

        foreach (var dto in items)
        {
            if (string.IsNullOrWhiteSpace(dto.ErpCustomerCode) || string.IsNullOrWhiteSpace(dto.CompanyName))
                continue;

            var code = dto.ErpCustomerCode.Trim();
            var cust = await _context.Customers.FirstOrDefaultAsync(c =>
                c.ErpCustomerCode == code ||
                c.AccountingNo == code ||
                (!string.IsNullOrWhiteSpace(dto.TaxNumber) && c.TaxNumber == dto.TaxNumber.Trim()));

            if (cust != null)
            {
                cust.CompanyName = dto.CompanyName.Trim();
                cust.ErpCustomerCode = code;
                cust.AccountingNo = code;
                cust.ErpRefId = dto.ErpRefId?.Trim() ?? cust.ErpRefId;
                if (!string.IsNullOrWhiteSpace(dto.TaxNumber)) cust.TaxNumber = dto.TaxNumber.Trim();
                if (!string.IsNullOrWhiteSpace(dto.TaxOffice)) cust.TaxOffice = dto.TaxOffice.Trim();
                if (dto.CreditLimit.HasValue) cust.CreditLimit = dto.CreditLimit.Value;
                if (dto.CurrentBalance.HasValue) cust.CurrentBalance = dto.CurrentBalance.Value;
                if (!string.IsNullOrWhiteSpace(dto.Currency)) cust.AccountCurrency = dto.Currency.Trim().ToUpperInvariant();
                if (dto.IsActive.HasValue) cust.IsActive = dto.IsActive.Value;
                cust.ErpSyncStatus = "Synced";
                cust.ErpLastSyncedAt = now;
                updated++;
            }
            else
            {
                _context.Customers.Add(new Customer
                {
                    CompanyName = dto.CompanyName.Trim(),
                    ErpCustomerCode = code,
                    AccountingNo = code,
                    CustomerNo = code,
                    ErpRefId = dto.ErpRefId?.Trim(),
                    TaxNumber = dto.TaxNumber?.Trim(),
                    TaxOffice = dto.TaxOffice?.Trim(),
                    CreditLimit = dto.CreditLimit ?? 0m,
                    CurrentBalance = dto.CurrentBalance ?? 0m,
                    AccountCurrency = string.IsNullOrWhiteSpace(dto.Currency) ? "TRY" : dto.Currency.Trim().ToUpperInvariant(),
                    IsActive = dto.IsActive ?? true,
                    IsDeleted = false,
                    ErpSyncStatus = "Synced",
                    ErpLastSyncedAt = now,
                    CreatedAt = now
                });
                inserted++;
            }
        }

        await _context.SaveChangesAsync();
        await LogSyncAsync(idemKey, "IN", "Customer", $"{inserted + updated}", null, "Success", null);
        return Ok(new { status = "ok", inserted, updated });
    }

    // =========================================================================
    // 6. PENDING ORDERS PULL (EMP -> ERP) & ACK (ERP -> EMP)
    // =========================================================================

    [HttpGet("orders/pending")]
    public async Task<IActionResult> GetPendingOrders([FromQuery] int take = 50)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        take = Math.Clamp(take, 1, 200);
        var tenantCode = _tenantService.GetCurrentTenant()?.TenantId ?? "default";

        var orders = await _context.Orders
            .Include(o => o.User).ThenInclude(u => u!.Customer)
            .Include(o => o.OrderItems)
            .Where(o => !o.IsDeleted && (o.ErpSyncStatus == null || o.ErpSyncStatus == "Pending" || o.ErpSyncStatus == "Retrying"))
            .OrderBy(o => o.OrderId)
            .Take(take)
            .ToListAsync();

        var allKeys = orders.SelectMany(o => o.OrderItems)
            .Where(i => !string.IsNullOrWhiteSpace(i.ProductKey))
            .Select(i => i.ProductKey!)
            .Distinct()
            .ToList();

        var mapByKey = allKeys.Count > 0
            ? await _context.ErpProductMappings.AsNoTracking()
                .Where(m => allKeys.Contains(m.ProductKey))
                .GroupBy(m => m.ProductKey)
                .ToDictionaryAsync(g => g.Key, g => g.First().ErpItemCode, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        bool touched = false;
        foreach (var o in orders)
        {
            if (string.IsNullOrWhiteSpace(o.IdempotencyKey))
            {
                o.IdempotencyKey = $"ord-{tenantCode}-{o.OrderId}";
                touched = true;
            }
        }
        if (touched) await _context.SaveChangesAsync();

        var result = orders.Select(o =>
        {
            var cust = o.User?.Customer;
            var hasBackorder = o.OrderItems.Any(i => i.BackorderQuantity > 0)
                               || (o.Notes != null && o.Notes.Contains("BAKİYE", StringComparison.OrdinalIgnoreCase));
            return new
            {
                orderId = o.OrderId,
                idempotencyKey = o.IdempotencyKey,
                orderDate = o.OrderDate,
                erpCustomerCode = cust?.ErpCustomerCode ?? cust?.AccountingNo ?? cust?.CustomerNo,
                customerTaxNumber = cust?.TaxNumber,
                customerName = cust?.CompanyName,
                currency = o.Currency ?? "TRY",
                exchangeRate = o.ExchangeRate ?? 1m,
                subtotalAmount = o.SubtotalAmount,
                taxAmount = o.TaxAmount,
                totalDiscount = o.TotalDiscount ?? 0m,
                totalAmount = o.TotalAmount,
                status = o.Status,
                notes = o.Notes,
                hasBackorder,
                recommendedErpStatus = hasBackorder ? cfg!.BackorderErpStatus : "APPROVED",
                vatRoundingMode = cfg!.VatRoundingMode,
                lines = o.OrderItems.Select((li, idx) => new
                {
                    orderItemId = li.OrderItemId,
                    lineNo = li.ErpLineNo ?? (idx + 1),
                    productKey = li.ProductKey,
                    erpItemCode = li.ErpItemCode ?? (li.ProductKey != null && mapByKey.TryGetValue(li.ProductKey, out var ec) ? ec : null),
                    quantity = li.Quantity ?? 0,
                    backorderQuantity = li.BackorderQuantity,
                    unitPriceNet = li.UnitPrice ?? 0m,
                    vatRate = li.TaxRate ?? 20m,
                    taxAmount = li.TaxAmount ?? 0m,
                    totalPrice = li.TotalPrice ?? 0m,
                    discountAmount = li.DiscountAmount ?? 0m
                }).ToList()
            };
        }).ToList();

        return Ok(new { count = result.Count, orders = result });
    }

    [HttpPost("orders/{orderId:int}/ack")]
    public async Task<IActionResult> AcknowledgeOrder(int orderId, [FromBody] ErpOrderAckDto dto)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var order = await _context.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId);
        if (order == null) return NotFound(new { error = "order_not_found" });

        var now = DateTime.Now;
        var st = string.IsNullOrWhiteSpace(dto.Status) ? "Synced" : dto.Status.Trim();
        order.ErpOrderNo = dto.ErpOrderNo?.Trim() ?? order.ErpOrderNo;
        order.ErpRefId = dto.ErpRefId?.Trim() ?? order.ErpRefId;
        order.ErpSyncStatus = st;
        order.ErpErrorMessage = dto.ErrorMessage;
        order.ErpLastSyncedAt = now;

        await _context.SaveChangesAsync();
        await LogSyncAsync(GetIdempotencyKey(), "OUT", "Order", orderId.ToString(), order.ErpRefId ?? order.ErpOrderNo, st, dto.ErrorMessage);
        return Ok(new { status = "ok", orderId, erpOrderNo = order.ErpOrderNo, erpSyncStatus = order.ErpSyncStatus });
    }

    // =========================================================================
    // 7. INVOICES UPSERT (ERP -> EMP with ETTN UUID)
    // =========================================================================

    [HttpPost("invoices/upsert")]
    public async Task<IActionResult> UpsertInvoices([FromBody] List<ErpInvoiceDto> items)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var idemKey = GetIdempotencyKey();
        if (await IsAlreadyProcessedAsync(idemKey))
            return Ok(new { status = "already_processed", idempotencyKey = idemKey });

        if (items == null || items.Count == 0)
            return BadRequest(new { error = "empty_payload" });

        var now = DateTime.Now;
        int inserted = 0, updated = 0;

        foreach (var dto in items)
        {
            if (string.IsNullOrWhiteSpace(dto.ErpInvoiceNo)) continue;
            var invNo = dto.ErpInvoiceNo.Trim();

            var inv = await _context.Invoices.FirstOrDefaultAsync(i =>
                i.ErpInvoiceNo == invNo ||
                i.InvoiceNumber == invNo ||
                (!string.IsNullOrWhiteSpace(dto.EttnUuid) && i.EttnUuid == dto.EttnUuid.Trim()));

            if (inv != null)
            {
                inv.ErpInvoiceNo = invNo;
                inv.ErpRefId = dto.ErpRefId?.Trim() ?? inv.ErpRefId;
                inv.EttnUuid = dto.EttnUuid?.Trim() ?? inv.EttnUuid;
                inv.IssueDate = dto.IssueDate ?? inv.IssueDate;
                inv.DueDate = dto.DueDate ?? inv.DueDate;
                inv.SubtotalAmount = dto.SubtotalAmount ?? inv.SubtotalAmount;
                inv.TaxAmount = dto.TaxAmount ?? inv.TaxAmount;
                inv.TotalAmount = dto.TotalAmount ?? inv.TotalAmount;
                inv.Currency = dto.Currency?.Trim().ToUpperInvariant() ?? inv.Currency;
                inv.Status = dto.Status?.Trim() ?? inv.Status;
                inv.ErpLastSyncedAt = now;
                updated++;
            }
            else
            {
                _context.Invoices.Add(new Invoice
                {
                    InvoiceNumber = invNo,
                    ErpInvoiceNo = invNo,
                    ErpRefId = dto.ErpRefId?.Trim(),
                    EttnUuid = dto.EttnUuid?.Trim(),
                    OrderId = dto.OrderId,
                    IssueDate = dto.IssueDate,
                    DueDate = dto.DueDate,
                    SubtotalAmount = dto.SubtotalAmount,
                    TaxAmount = dto.TaxAmount,
                    TotalAmount = dto.TotalAmount,
                    Currency = string.IsNullOrWhiteSpace(dto.Currency) ? "TRY" : dto.Currency.Trim().ToUpperInvariant(),
                    ExchangeRate = dto.ExchangeRate ?? 1m,
                    Status = string.IsNullOrWhiteSpace(dto.Status) ? "Open" : dto.Status.Trim(),
                    ErpLastSyncedAt = now
                });
                inserted++;
            }
        }

        await _context.SaveChangesAsync();
        await LogSyncAsync(idemKey, "IN", "Invoice", $"{inserted + updated}", null, "Success", null);
        return Ok(new { status = "ok", inserted, updated });
    }

    // =========================================================================
    // 8. ACCOUNT TRANSACTIONS BATCH (ERP -> EMP Cari Ekstre)
    // =========================================================================

    [HttpPost("transactions/batch")]
    public async Task<IActionResult> SyncTransactionsBatch([FromBody] List<ErpTransactionDto> items)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var idemKey = GetIdempotencyKey();
        if (await IsAlreadyProcessedAsync(idemKey))
            return Ok(new { status = "already_processed", idempotencyKey = idemKey });

        if (items == null || items.Count == 0)
            return BadRequest(new { error = "empty_payload" });

        var now = DateTime.Now;
        int inserted = 0, updated = 0, skipped = 0;

        foreach (var dto in items)
        {
            if (string.IsNullOrWhiteSpace(dto.ErpCustomerCode) || string.IsNullOrWhiteSpace(dto.ErpRefId))
            {
                skipped++;
                continue;
            }

            var custCode = dto.ErpCustomerCode.Trim();
            var cust = await _context.Customers
                .Include(c => c.CustomerAccounts)
                .FirstOrDefaultAsync(c => c.ErpCustomerCode == custCode || c.AccountingNo == custCode);

            if (cust == null)
            {
                skipped++;
                continue;
            }

            var acc = cust.CustomerAccounts.FirstOrDefault();
            if (acc == null)
            {
                acc = new CustomerAccount
                {
                    CustomerId = cust.CustomerId,
                    CurrentBalance = cust.CurrentBalance ?? 0m,
                    CreditLimit = cust.CreditLimit ?? 0m,
                    Currency = cust.AccountCurrency ?? "TRY",
                    LastUpdated = now
                };
                _context.CustomerAccounts.Add(acc);
                await _context.SaveChangesAsync();
            }

            var refId = dto.ErpRefId.Trim();
            var tx = await _context.AccountTransactions.FirstOrDefaultAsync(t => t.ErpRefId == refId);
            if (tx != null)
            {
                tx.TransactionType = dto.TransactionType?.Trim() ?? tx.TransactionType;
                tx.Amount = dto.Amount;
                tx.Currency = dto.Currency?.Trim().ToUpperInvariant() ?? tx.Currency;
                tx.Description = dto.Description ?? tx.Description;
                tx.TransactionDate = dto.TransactionDate ?? tx.TransactionDate;
                tx.ErpDocNo = dto.ErpDocNo?.Trim() ?? tx.ErpDocNo;
                tx.ErpLastSyncedAt = now;
                updated++;
            }
            else
            {
                _context.AccountTransactions.Add(new AccountTransaction
                {
                    AccountId = acc.AccountId,
                    TransactionType = string.IsNullOrWhiteSpace(dto.TransactionType) ? "Fatura" : dto.TransactionType.Trim(),
                    Amount = dto.Amount,
                    Currency = string.IsNullOrWhiteSpace(dto.Currency) ? "TRY" : dto.Currency.Trim().ToUpperInvariant(),
                    Description = dto.Description,
                    TransactionDate = dto.TransactionDate ?? now,
                    ErpDocNo = dto.ErpDocNo?.Trim(),
                    ErpRefId = refId,
                    ErpLastSyncedAt = now
                });
                inserted++;
            }
        }

        await _context.SaveChangesAsync();
        await LogSyncAsync(idemKey, "IN", "Transaction", $"{inserted + updated}", null, "Success", null);
        return Ok(new { status = "ok", inserted, updated, skipped });
    }

    // =========================================================================
    // 9. PENDING PAYMENTS PULL (EMP -> ERP Sanal POS / Tahsilat Fişi) & ACK
    // =========================================================================

    [HttpGet("payments/pending")]
    public async Task<IActionResult> GetPendingPayments([FromQuery] int take = 50)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        take = Math.Clamp(take, 1, 200);
        var syncedIds = await _context.ErpSyncLogs.AsNoTracking()
            .Where(l => l.EntityType == "Payment" && (l.Status == "Synced" || l.Status == "Success") && l.EntityId != null)
            .Select(l => l.EntityId!)
            .Distinct()
            .ToListAsync();

        var syncedIntIds = syncedIds.Select(s => int.TryParse(s, out var v) ? v : -1).Where(v => v > 0).ToHashSet();

        var payments = await _context.Payments.AsNoTracking()
            .Include(p => p.Order).ThenInclude(o => o.User).ThenInclude(u => u!.Customer)
            .Where(p => p.Status != null && (p.Status == "Completed" || p.Status == "Paid" || p.Status == "Success"))
            .OrderBy(p => p.PaymentId)
            .Take(take + syncedIntIds.Count)
            .ToListAsync();

        var pending = payments
            .Where(p => !syncedIntIds.Contains(p.PaymentId))
            .Take(take)
            .Select(p =>
            {
                var cust = p.Order?.User?.Customer;
                return new
                {
                    paymentId = p.PaymentId,
                    orderId = p.OrderId,
                    erpOrderNo = p.Order?.ErpOrderNo,
                    erpCustomerCode = cust?.ErpCustomerCode ?? cust?.AccountingNo ?? cust?.CustomerNo,
                    customerName = cust?.CompanyName,
                    amount = p.Amount ?? 0m,
                    currency = p.Currency ?? "TRY",
                    exchangeRate = p.ExchangeRate ?? 1m,
                    paymentMethod = p.PaymentMethod,
                    paymentDate = p.PaymentDate,
                    transactionId = p.TransactionId,
                    notes = p.Notes
                };
            }).ToList();

        return Ok(new { count = pending.Count, payments = pending });
    }

    [HttpPost("payments/{paymentId:int}/ack")]
    public async Task<IActionResult> AcknowledgePayment(int paymentId, [FromBody] ErpOrderAckDto dto)
    {
        var (cfg, err) = await AuthorizeErpRequestAsync();
        if (err != null) return err;

        var exists = await _context.Payments.AsNoTracking().AnyAsync(p => p.PaymentId == paymentId);
        if (!exists) return NotFound(new { error = "payment_not_found" });

        var st = string.IsNullOrWhiteSpace(dto.Status) ? "Synced" : dto.Status.Trim();
        await LogSyncAsync(GetIdempotencyKey(), "OUT", "Payment", paymentId.ToString(), dto.ErpRefId ?? dto.ErpOrderNo, st, dto.ErrorMessage);
        return Ok(new { status = "ok", paymentId, erpSyncStatus = st });
    }

    // =========================================================================
    // SECURITY & IDEMPOTENCY HELPERS
    // =========================================================================

    private async Task<(ErpIntegrationConfig? Config, IActionResult? Error)> AuthorizeErpRequestAsync()
    {
        var cfg = await _context.ErpIntegrationConfigs.FirstOrDefaultAsync(c => c.IsActive);
        if (cfg == null || string.IsNullOrWhiteSpace(cfg.ApiKeyHash))
            return (null, Unauthorized(new { error = "erp_integration_disabled" }));

        var apiKey = Request.Headers["X-Api-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(apiKey))
            return (null, Unauthorized(new { error = "missing_api_key" }));

        var computedHash = ComputeSha256Hex(apiKey.Trim());
        if (!FixedTimeEqualsHex(computedHash, cfg.ApiKeyHash.Trim()))
            return (null, Unauthorized(new { error = "invalid_api_key" }));

        // Optional IP Allowlist check
        if (!string.IsNullOrWhiteSpace(cfg.AllowedIps))
        {
            var allowed = cfg.AllowedIps.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var clientIp = Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim()
                           ?? HttpContext.Connection.RemoteIpAddress?.ToString()
                           ?? "";
            if (!allowed.Contains(clientIp, StringComparer.OrdinalIgnoreCase))
                return (null, StatusCode(StatusCodes.Status403Forbidden, new { error = "ip_not_allowed" }));
        }

        // Optional HMAC-SHA256 signature + replay window (±5 min) check
        if (!string.IsNullOrWhiteSpace(cfg.HmacSecretEnc))
        {
            var tsHeader = Request.Headers["X-Timestamp"].FirstOrDefault();
            var sigHeader = Request.Headers["X-Signature"].FirstOrDefault();
            if (!long.TryParse(tsHeader, out var unixTs) || string.IsNullOrWhiteSpace(sigHeader))
                return (null, Unauthorized(new { error = "missing_hmac_signature" }));

            var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (Math.Abs(nowUnix - unixTs) > 300)
                return (null, Unauthorized(new { error = "timestamp_expired" }));

            Request.EnableBuffering();
            string rawBody = "";
            if (Request.Body.CanSeek)
            {
                Request.Body.Position = 0;
                using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
                rawBody = await reader.ReadToEndAsync();
                Request.Body.Position = 0;
            }
            var expectedSig = ComputeHmacSha256Hex(cfg.HmacSecretEnc, $"{unixTs}.{rawBody}");
            if (!FixedTimeEqualsHex(expectedSig, sigHeader.Trim()))
                return (null, Unauthorized(new { error = "invalid_hmac_signature" }));
        }

        cfg.LastHeartbeatAt = DateTime.Now;
        try { await _context.SaveChangesAsync(); } catch { }
        return (cfg, null);
    }

    private string? GetIdempotencyKey()
    {
        var k = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        return string.IsNullOrWhiteSpace(k) ? null : k.Trim();
    }

    private async Task<bool> IsAlreadyProcessedAsync(string? idemKey)
    {
        if (string.IsNullOrWhiteSpace(idemKey)) return false;
        return await _context.ErpSyncLogs.AsNoTracking()
            .AnyAsync(l => l.IdempotencyKey == idemKey && l.Status == "Success");
    }

    private async Task LogSyncAsync(string? idemKey, string direction, string entityType, string? entityId, string? erpRefId, string status, string? error)
    {
        try
        {
            _context.ErpSyncLogs.Add(new ErpSyncLog
            {
                IdempotencyKey = idemKey,
                Direction = direction,
                EntityType = entityType,
                EntityId = entityId,
                ErpRefId = erpRefId,
                Status = status,
                ErrorMessage = error,
                CreatedAt = DateTime.Now,
                ProcessedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ErpSyncLog write failed for {EntityType}/{EntityId}", entityType, entityId);
        }
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string ComputeHmacSha256Hex(string secret, string payload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var bytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool FixedTimeEqualsHex(string a, string b)
    {
        var ba = Encoding.UTF8.GetBytes(a.ToLowerInvariant());
        var bb = Encoding.UTF8.GetBytes(b.ToLowerInvariant());
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }

    // =========================================================================
    // DTOs
    // =========================================================================

    public class ErpProductMapDto
    {
        public string? ProductKey { get; set; }
        public string? ErpItemCode { get; set; }
        public string? ErpBarcode { get; set; }
        public string? ErpBrandCode { get; set; }
        public string? ErpUnitCode { get; set; }
        public decimal? ErpVatRate { get; set; }
        public string? ErpVatCode { get; set; }
        public bool? IsActive { get; set; }
    }

    public class ErpStockUpdateDto
    {
        public string? ProductKey { get; set; }
        public string? ErpItemCode { get; set; }
        public int? WarehouseId { get; set; }
        public string? ErpWarehouseCode { get; set; }
        public int StockQuantity { get; set; }
    }

    public class ErpPriceUpdateDto
    {
        public string? ProductKey { get; set; }
        public string? ErpItemCode { get; set; }
        public decimal? BasePrice { get; set; }
        public decimal? CostPrice { get; set; }
        public string? Currency { get; set; }
    }

    public class ErpCustomerDto
    {
        public string? ErpCustomerCode { get; set; }
        public string? ErpRefId { get; set; }
        public string? CompanyName { get; set; }
        public string? TaxNumber { get; set; }
        public string? TaxOffice { get; set; }
        public decimal? CreditLimit { get; set; }
        public decimal? CurrentBalance { get; set; }
        public string? Currency { get; set; }
        public bool? IsActive { get; set; }
    }

    public class ErpOrderAckDto
    {
        public string? ErpOrderNo { get; set; }
        public string? ErpRefId { get; set; }
        public string? Status { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class ErpInvoiceDto
    {
        public string? ErpInvoiceNo { get; set; }
        public string? ErpRefId { get; set; }
        public string? EttnUuid { get; set; }
        public int? OrderId { get; set; }
        public DateOnly? IssueDate { get; set; }
        public DateOnly? DueDate { get; set; }
        public decimal? SubtotalAmount { get; set; }
        public decimal? TaxAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public string? Currency { get; set; }
        public decimal? ExchangeRate { get; set; }
        public string? Status { get; set; }
    }

    public class ErpTransactionDto
    {
        public string? ErpCustomerCode { get; set; }
        public string? ErpRefId { get; set; }
        public string? ErpDocNo { get; set; }
        public string? TransactionType { get; set; }
        public decimal Amount { get; set; }
        public string? Currency { get; set; }
        public string? Description { get; set; }
        public DateTime? TransactionDate { get; set; }
    }
}
