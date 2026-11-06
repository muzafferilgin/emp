using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EMP.Services;

public class FinanceService : IFinanceService
{
    private readonly ApplicationDbContext _context;

    public FinanceService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<ReconciliationResult>> CheckAllAccountsAsync()
    {
        var accounts = await _context.CustomerAccounts
            .Include(a => a.Customer)
            .ToListAsync();

        var results = new List<ReconciliationResult>();
        foreach (var acc in accounts)
        {
            results.Add(await CheckAccountAsync(acc.AccountId));
        }
        return results;
    }

    public async Task<ReconciliationResult> CheckAccountAsync(int accountId)
    {
        var account = await _context.CustomerAccounts
            .Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.AccountId == accountId);

        if (account == null) throw new System.Exception("Hesap bulunamadı.");

        // Hareketleri topla
        var transactions = await _context.AccountTransactions
            .Where(t => t.AccountId == accountId)
            .ToListAsync();

        decimal calculatedBalance = 0;
        foreach (var t in transactions)
        {
            // Borç (Debit) bakiyeyi düşürür, Alacak (Credit) bakiyeyi artırır
            if (t.TransactionType.ToLower() == "alacak" || t.TransactionType.ToLower() == "credit")
                calculatedBalance += t.Amount;
            else
                calculatedBalance -= t.Amount;
        }

        return new ReconciliationResult
        {
            AccountId = accountId,
            CustomerName = $"{account.Customer?.CompanyName} ({account.Currency})",
            StoredBalance = account.CurrentBalance ?? 0,
            CalculatedBalance = calculatedBalance
        };
    }

    public async Task<bool> SyncBalanceAsync(int accountId)
    {
        var result = await CheckAccountAsync(accountId);
        if (result.IsInSync) return true;

        var account = await _context.CustomerAccounts.FindAsync(accountId);
        if (account != null)
        {
            account.CurrentBalance = result.CalculatedBalance;
            account.LastUpdated = System.DateTime.Now;
            await _context.SaveChangesAsync();
            return true;
        }
        return false;
    }
}
