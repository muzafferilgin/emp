using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using EMP.Data;
using EMP.Models;
using EMP.Services;

namespace EMP.ViewComponents;

public class B2BHeaderViewModel
{
    public bool IsAuthenticated { get; set; }
    public bool IsAdmin { get; set; }
    public bool IsSuperAdmin { get; set; }
    public string UserName { get; set; } = "";
    public string UserEmail { get; set; } = "";
    public string RoleDisplayName { get; set; } = "Kullanıcı";
    public List<string> UserRoles { get; set; } = new();

    public string CustomerNo { get; set; } = "S001673";
    public string CompanyName { get; set; } = "Örnek Bayi / Müşteri";
    public decimal CurrentBalance { get; set; } = 0m;
    public decimal CreditLimit { get; set; } = 50000m;
    public string Currency { get; set; } = "₺";
    public string AdvisorName { get; set; } = "Emre KARACA";
    public string AdvisorPhone { get; set; } = "444 7 965";
    public string AdvisorInternal { get; set; } = "1172";
    public string SalesSupportPhone { get; set; } = "444 7 965";
    public decimal UsdRate { get; set; } = 34.35m;
    public decimal EurRate { get; set; } = 37.45m;
    public string TenantName { get; set; } = "Global Velo";
    public string TenantLogo { get; set; } = "/img/logos/logo-globalvelo-dark.png";
    public List<AccountTransactionItemViewModel> RecentTransactions { get; set; } = new();
}

public class AccountTransactionItemViewModel
{
    public DateTime? Date { get; set; }
    public string Type { get; set; } = "";
    public string DocumentNo { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal Balance { get; set; }
}

public class B2BHeaderViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _context;
    private readonly ITenantService _tenantService;
    private readonly IMemoryCache _cache;

    public B2BHeaderViewComponent(ApplicationDbContext context, ITenantService tenantService, IMemoryCache cache)
    {
        _context = context;
        _tenantService = tenantService;
        _cache = cache;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var model = new B2BHeaderViewModel();

        // 1. Current Tenant
        var tenant = _tenantService.GetCurrentTenant();
        if (tenant != null && !string.IsNullOrWhiteSpace(tenant.Name))
        {
            model.TenantName = tenant.Name;
        }

        // 2. Active Exchange Rates (Cached 15 min per tenant to reduce DB load)
        try
        {
            var rateCacheKey = $"b2b_fx_rates_{tenant?.TenantId ?? "default"}";
            var cachedRates = await _cache.GetOrCreateAsync(rateCacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15);
                var rates = await _context.ExchangeRates
                    .AsNoTracking()
                    .Where(r => r.IsActive != false)
                    .OrderByDescending(r => r.RateDate)
                    .Select(r => new { r.CurrencyCode, r.RateValue })
                    .Take(20)
                    .ToListAsync();

                var usd = rates.FirstOrDefault(r => r.CurrencyCode != null && r.CurrencyCode.Equals("USD", StringComparison.OrdinalIgnoreCase));
                var eur = rates.FirstOrDefault(r => r.CurrencyCode != null && r.CurrencyCode.Equals("EUR", StringComparison.OrdinalIgnoreCase));

                return (Usd: usd != null && usd.RateValue > 0 ? usd.RateValue : 34.35m,
                        Eur: eur != null && eur.RateValue > 0 ? eur.RateValue : 37.45m);
            });

            model.UsdRate = cachedRates.Usd;
            model.EurRate = cachedRates.Eur;
        }
        catch
        {
            model.UsdRate = 34.35m;
            model.EurRate = 37.45m;
        }

        // 3. User & Customer Cari Data
        if (User.Identity?.IsAuthenticated == true)
        {
            model.IsAuthenticated = true;
            var claimsPrincipal = (ClaimsPrincipal)User;
            model.UserName = User.Identity.Name ?? "";
            model.UserEmail = claimsPrincipal.FindFirst(ClaimTypes.Email)?.Value ?? model.UserName;

            // 3.1. Claim-based Role Check
            bool isSuperAdminClaim = claimsPrincipal.IsInRole("SuperAdmin") || 
                                     claimsPrincipal.Claims.Any(c => c.Type == ClaimTypes.Role && c.Value.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase));
            bool isAdminClaim = isSuperAdminClaim || 
                                claimsPrincipal.IsInRole("Admin") || 
                                claimsPrincipal.Claims.Any(c => c.Type == ClaimTypes.Role && c.Value.Equals("Admin", StringComparison.OrdinalIgnoreCase));

            model.IsSuperAdmin = isSuperAdminClaim;
            model.IsAdmin = isAdminClaim;

            // 3.2. Database-backed Role Check (ensures SuperAdmin/Admin works even if claim is missing)
            try
            {
                var userIdStr = claimsPrincipal.FindFirst("UserId")?.Value;
                AuthUser? authUser = null;
                if (int.TryParse(userIdStr, out int uid))
                {
                    authUser = await _context.AuthUsers
                        .Include(u => u.Roles)
                        .FirstOrDefaultAsync(u => u.Id == uid);
                }

                if (authUser == null && !string.IsNullOrWhiteSpace(model.UserName))
                {
                    authUser = await _context.AuthUsers
                        .Include(u => u.Roles)
                        .FirstOrDefaultAsync(u => u.UserName == model.UserName || u.Email == model.UserName);
                }

                if (authUser != null)
                {
                    if (!string.IsNullOrWhiteSpace(authUser.Email)) model.UserEmail = authUser.Email;
                    var roleNames = authUser.Roles.Select(r => r.RoleName ?? "").ToList();
                    model.UserRoles = roleNames;

                    if (roleNames.Any(r => r.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase)))
                    {
                        model.IsSuperAdmin = true;
                        model.IsAdmin = true;
                    }
                    else if (roleNames.Any(r => r.Equals("Admin", StringComparison.OrdinalIgnoreCase) || r.Equals("Manager", StringComparison.OrdinalIgnoreCase)))
                    {
                        model.IsAdmin = true;
                    }
                }
            }
            catch
            {
                // Fallback to claim check
            }

            model.RoleDisplayName = model.IsSuperAdmin 
                ? "Süper Yönetici (SuperAdmin)" 
                : (model.IsAdmin ? "Yönetici (Admin)" : "Bayi / AltMüşteri");

            // 3.3. Customer Profile & Cari Data
            Customer? customer = null;
            var custIdStr = claimsPrincipal.FindFirst("CustomerId")?.Value;

            if (int.TryParse(custIdStr, out int customerId))
            {
                customer = await _context.Customers
                    .Include(c => c.CustomerAccounts)
                    .FirstOrDefaultAsync(c => c.CustomerId == customerId);
            }

            if (customer == null)
            {
                var userIdStr = claimsPrincipal.FindFirst("UserId")?.Value;
                if (int.TryParse(userIdStr, out int uid))
                {
                    var userEntity = await _context.Users
                        .Include(u => u.Customer)
                        .ThenInclude(c => c!.CustomerAccounts)
                        .FirstOrDefaultAsync(u => u.IdentityUserId == uid || u.UserId == uid);

                    customer = userEntity?.Customer;
                }
            }

            if (customer != null)
            {
                model.CustomerNo = !string.IsNullOrWhiteSpace(customer.CustomerNo) 
                    ? customer.CustomerNo 
                    : $"S{customer.CustomerId:D6}";
                model.CompanyName = customer.CompanyName ?? User.Identity.Name ?? "Değerli Müşterimiz";
                model.CurrentBalance = customer.CurrentBalance ?? 0m;
                model.CreditLimit = customer.CreditLimit ?? 50000m;
                model.Currency = customer.AccountCurrency ?? "₺";

                if (!string.IsNullOrWhiteSpace(customer.AdvisorName))
                {
                    model.AdvisorName = customer.AdvisorName;
                }

                if (!string.IsNullOrWhiteSpace(customer.Phone))
                {
                    model.AdvisorPhone = customer.Phone;
                }

                // Recent Transactions for Cari Ekstre Modal
                try
                {
                    var accountIds = customer.CustomerAccounts.Select(a => a.AccountId).ToList();
                    if (accountIds.Any())
                    {
                        var transactions = await _context.AccountTransactions
                            .Where(t => t.AccountId.HasValue && accountIds.Contains(t.AccountId.Value))
                            .OrderByDescending(t => t.TransactionDate ?? DateTime.MinValue)
                            .Take(10)
                            .ToListAsync();

                        decimal runningBal = model.CurrentBalance;
                        foreach (var tr in transactions)
                        {
                            bool isDebit = (tr.TransactionType ?? "").Contains("Borc", StringComparison.OrdinalIgnoreCase) ||
                                           (tr.TransactionType ?? "").Contains("Invoice", StringComparison.OrdinalIgnoreCase) ||
                                           (tr.TransactionType ?? "").Contains("Satis", StringComparison.OrdinalIgnoreCase);

                            model.RecentTransactions.Add(new AccountTransactionItemViewModel
                            {
                                Date = tr.TransactionDate,
                                Type = tr.TransactionType ?? "Hareket",
                                DocumentNo = tr.InvoiceId?.ToString() ?? tr.PaymentId?.ToString() ?? ("TR-" + tr.TransactionId),
                                Description = tr.Description ?? "Cari Hareket",
                                Debit = isDebit ? tr.Amount : 0,
                                Credit = !isDebit ? tr.Amount : 0,
                                Balance = runningBal
                            });
                        }
                    }
                }
                catch
                {
                    // Ignore transaction load errors
                }
            }
            else
            {
                // Authenticated user without customer profile
                model.CompanyName = User.Identity.Name ?? "Sistem Yöneticisi";
            }
        }

        return View(model);
    }
}
