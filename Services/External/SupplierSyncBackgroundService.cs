using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using EMP.Data;
using EMP.Models;

namespace EMP.Services.External;

public class SupplierSyncBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SupplierSyncBackgroundService> _logger;

    public SupplierSyncBackgroundService(IServiceScopeFactory scopeFactory, ILogger<SupplierSyncBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SupplierSyncBackgroundService started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var catalogService = scope.ServiceProvider.GetRequiredService<ICatalogService>();

                // Get next unsynced item from queue
                var item = await dbContext.SupplierSyncQueues
                    .Where(q => !q.IsSynced)
                    .OrderBy(q => q.QueueId)
                    .FirstOrDefaultAsync(stoppingToken);

                if (item == null)
                {
                    // No items to process, wait 10 seconds
                    await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                    continue;
                }

                _logger.LogInformation("Processing sync queue item {QueueId}: Brand {BrandName}, Part {PartNumber}", 
                    item.QueueId, item.BrandName, item.PartNumber);

                try
                {
                    var res = await catalogService.GetArticleDetailsByNoAsync(item.PartNumber.Trim());
                    
                    if (res?.Articles != null && res.Articles.Any())
                    {
                        var mapped = res.Articles.Select(d => new RapidApiArticleDto
                        {
                            ArticleId = d.ArticleId,
                            ArticleNumber = d.ArticleNo ?? "",
                            ArticleNo = d.ArticleNo,
                            BrandName = d.SupplierName ?? "",
                            SupplierName = d.SupplierName,
                            SupplierId = d.SupplierId,
                            GenericArticleName = d.ArticleProductName ?? "Bilinmeyen Ürün",
                            ArticleProductName = d.ArticleProductName,
                            ArticleMediaType = d.ArticleMediaType,
                            ArticleMediaFileName = d.ArticleMediaFileName,
                            S3Image = d.S3Image,
                            EanNo = null,
                            OemNo = d.OemNo?.Select(o => new RapidApiOemDto 
                            { 
                                OemBrand = o.OemBrand, 
                                OemDisplayNo = o.OemDisplayNo 
                            }).ToList()
                        }).ToList();

                        var cleanNo = item.PartNumber.Replace(" ", "").Replace("-", "").Replace(".", "").ToUpper();
                        await catalogService.SyncArticlesAndOemsToDbAsync(mapped, cleanNo);
                        _logger.LogInformation("Successfully synced queue item {QueueId}", item.QueueId);
                    }
                    else
                    {
                        _logger.LogWarning("No articles found on API for queue item {QueueId} ({PartNumber})", item.QueueId, item.PartNumber);
                    }

                    item.IsSynced = true;
                    item.SyncedAt = DateTime.UtcNow;
                    item.ErrorMessage = null;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing sync queue item {QueueId}", item.QueueId);
                    item.IsSynced = true; // Mark as processed to avoid infinite loop on bad inputs
                    item.SyncedAt = DateTime.UtcNow;
                    item.ErrorMessage = $"{ex.Message} (Stack: {ex.StackTrace})";
                }

                await dbContext.SaveChangesAsync(stoppingToken);

                // Rate limiting delay (1.5 seconds)
                await Task.Delay(1500, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "SupplierSyncBackgroundService loop error.");
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
        }

        _logger.LogInformation("SupplierSyncBackgroundService stopped.");
    }
}
