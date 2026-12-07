using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using EMP.Data;
using EMP.Models;

namespace EMP.Services;

public class PriceCalculationService : IPriceCalculationService
{
    private readonly ApplicationDbContext _context;
    private readonly IMemoryCache _cache;

    public PriceCalculationService(ApplicationDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<PriceResult> CalculatePriceAsync(string productKey, int userId)
    {
        var groupCacheKey = $"price_user_grp_{userId}";
        int groupId = await _cache.GetOrCreateAsync(groupCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            var userProfile = await _context.Users
                .AsNoTracking()
                .Include(u => u.Customer)
                .FirstOrDefaultAsync(u => u.IdentityUserId == userId);
            return userProfile?.Customer?.GroupId ?? 0;
        });

        return await CalculatePriceForGroupAsync(productKey, groupId);
    }

    public async Task<PriceResult> CalculatePriceForGroupAsync(string productKey, int groupId)
    {
        var product = await _context.Products
            .AsNoTracking()
            .Include(p => p.TaxRate)
            .FirstOrDefaultAsync(p => p.ProductKey == productKey);

        if (product == null)
        {
            product = await _context.Products
                .FromSqlRaw("SELECT * FROM dbo.\"Products\"")
                .AsNoTracking()
                .Include(p => p.TaxRate)
                .FirstOrDefaultAsync(p => p.ProductKey == productKey);
        }

        if (product == null) throw new Exception("Ürün bulunamadı.");

        decimal basePrice = product.BasePrice ?? 0;
        decimal discountedPrice = basePrice;
        string source = "BasePrice";

        // 1. Check Special Group Pricing (Priority 1)
        var specialPrice = await _context.CustomerGroupPricings
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProductKey == productKey &&
                                     p.GroupId == groupId &&
                                     p.IsActive == true &&
                                     p.ValidFrom <= DateTime.Now &&
                                     (p.ValidTo == null || p.ValidTo >= DateTime.Now));

        if (specialPrice != null && specialPrice.Price.HasValue)
        {
            discountedPrice = specialPrice.Price.Value;
            source = "SpecialGroupPricing";
        }
        else
        {
            // 2. Check Group Discount Rate (Cached 2 min)
            var group = await _cache.GetOrCreateAsync($"price_cust_grp_{groupId}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
                return await _context.CustomerGroups.AsNoTracking().FirstOrDefaultAsync(g => g.GroupId == groupId);
            });
            if (group != null && (group.DiscountRate ?? 0) > 0)
            {
                discountedPrice = basePrice * (1m - ((group.DiscountRate ?? 0) / 100m));
                source = $"GroupDiscount ({group.GroupName})";
            }

            // 3. Check Active Campaigns (Cached 2 min — avoids 14-25x redundant 3-JOIN queries per search page!)
            try
            {
                var activeCampaigns = await _cache.GetOrCreateAsync("price_active_campaigns", async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
                    var now = DateTime.Now;
                    return await _context.Discounts
                        .AsNoTracking()
                        .Include(d => d.DiscountCategories)
                        .Include(d => d.DiscountBrands)
                        .Include(d => d.DiscountCustomerGroups)
                        .Where(d => d.IsActive == true &&
                                    (d.IsAutoApply == null || d.IsAutoApply == true) &&
                                    (d.ValidFrom == null || d.ValidFrom <= now) &&
                                    (d.ValidTo == null || d.ValidTo >= now) &&
                                    (d.UsageLimit == null || (d.UsedCount ?? 0) < d.UsageLimit))
                        .OrderByDescending(d => d.DiscountPriority)
                        .ToListAsync();
                }) ?? new List<Discount>();

                foreach (var camp in activeCampaigns)
                {
                    if (!DoesCampaignMatchProductAndGroup(camp, product, groupId))
                        continue;

                    decimal baseForCampaign = (camp.CanCombine == true) ? discountedPrice : basePrice;
                    decimal candidatePrice = ApplyCampaignMechanic(camp, baseForCampaign);

                    if (candidatePrice > 0 && candidatePrice < discountedPrice)
                    {
                        discountedPrice = candidatePrice;
                        source = $"Campaign ({camp.CampaignName ?? camp.DiscountCode})";
                        if (camp.CanCombine != true)
                            break;
                    }
                }
            }
            catch
            {
                // Keep base/group price if campaign table evaluation encounters any schema edge case
            }
        }

        // 4. Tax Calculation
        decimal taxRate = product.TaxRate?.TaxRate1 ?? 0;
        decimal taxAmount = discountedPrice * (taxRate / 100);
        decimal finalPrice = discountedPrice + taxAmount;

        return new PriceResult
        {
            BasePrice = basePrice,
            DiscountedPrice = discountedPrice,
            DiscountAmount = Math.Max(0, basePrice - discountedPrice),
            DiscountSource = source,
            TaxRate = taxRate,
            TaxAmount = taxAmount,
            FinalTotalPrice = finalPrice,
            Currency = product.BaseCurrency ?? "TRY"
        };
    }

    public static bool DoesCampaignMatchProductAndGroup(Discount camp, Product product, int groupId)
    {
        // 1. If product is out of stock and AutoEndOnStockOut is enabled, campaign is not applicable
        if ((camp.AutoEndOnStockOut ?? true) && (product.QuantityInStock ?? 0) <= 0)
            return false;

        // 2. Check per-product campaign unit quota (e.g. 250 in stock, 100 allocated to campaign; once 100 sold, product exits campaign)
        if (!string.IsNullOrWhiteSpace(camp.ProductQuotasJson) && !string.IsNullOrWhiteSpace(product.ProductKey))
        {
            var quotas = CampaignQuotaHelper.Parse(camp.ProductQuotasJson);
            if (quotas.TryGetValue(product.ProductKey, out var qEntry) && qEntry.Quota > 0 && qEntry.Sold >= qEntry.Quota)
            {
                return false;
            }
        }

        // Customer group restriction (if any customer groups are attached to this campaign)
        if (camp.DiscountCustomerGroups.Any())
        {
            if (groupId <= 0 || !camp.DiscountCustomerGroups.Any(g => g.GroupId == groupId))
                return false;
        }

        string scope = (camp.DiscountScope ?? "global").ToLowerInvariant();
        switch (scope)
        {
            case "product":
                if (string.IsNullOrWhiteSpace(camp.ApplicableProducts) || string.IsNullOrWhiteSpace(product.ProductKey))
                    return false;
                var keys = camp.ApplicableProducts.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(k => k.Trim());
                return keys.Contains(product.ProductKey, StringComparer.OrdinalIgnoreCase);

            case "product_group":
                if (string.IsNullOrWhiteSpace(camp.ApplicableProductGroups) || string.IsNullOrWhiteSpace(product.ProductGroup))
                    return false;
                return camp.ApplicableProductGroups.Contains(product.ProductGroup, StringComparison.OrdinalIgnoreCase);

            case "category":
                if (string.IsNullOrWhiteSpace(product.CategoryIds))
                    return false;
                var prodCats = product.CategoryIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => int.TryParse(s.Trim(), out int cid) ? cid : 0)
                    .Where(cid => cid > 0)
                    .ToHashSet();
                return camp.DiscountCategories.Any(dc => dc.CategoryId.HasValue && prodCats.Contains(dc.CategoryId.Value));

            case "brand":
                if (!product.ManufacturerId.HasValue)
                    return false;
                return camp.DiscountBrands.Any(db => db.ManufacturerId == product.ManufacturerId);

            case "customer_group":
                return groupId > 0 && (!camp.DiscountCustomerGroups.Any() || camp.DiscountCustomerGroups.Any(g => g.GroupId == groupId));

            case "global":
            default:
                return (camp.MinOrderAmount ?? 0) <= (product.BasePrice ?? 0) || (camp.MinOrderAmount ?? 0) == 0;
        }
    }

    private static decimal ApplyCampaignMechanic(Discount camp, decimal currentPrice)
    {
        if (currentPrice <= 0) return currentPrice;
        string type = (camp.DiscountType ?? "yüzde").ToLowerInvariant();

        if (type.Contains("yüz") || type.Contains("yuz") || type == "cok_al_az_ode" || type == "odeme_iskontosu")
        {
            decimal afterFirst = currentPrice * (1m - (camp.DiscountValue / 100m));
            if ((camp.SecondaryDiscountValue ?? 0) > 0)
            {
                afterFirst *= (1m - (camp.SecondaryDiscountValue!.Value / 100m));
            }
            if (camp.MaxDiscountAmount.HasValue && camp.MaxDiscountAmount.Value > 0)
            {
                decimal maxOff = camp.MaxDiscountAmount.Value;
                if (currentPrice - afterFirst > maxOff)
                    afterFirst = currentPrice - maxOff;
            }
            return Math.Max(0, Math.Round(afterFirst, 2));
        }

        if (type == "sabit")
        {
            return Math.Max(0, currentPrice - camp.DiscountValue);
        }

        if (type == "ozel_fiyat" && camp.DiscountValue > 0)
        {
            return camp.DiscountValue;
        }

        return currentPrice;
    }
}
