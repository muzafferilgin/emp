using System.Collections.Generic;
using System.Threading.Tasks;

namespace EMP.Services;

public class ReconciliationResult
{
    public int AccountId { get; set; }
    public string CustomerName { get; set; } = "";
    public decimal StoredBalance { get; set; } // Veritabanında yazan
    public decimal CalculatedBalance { get; set; } // Hareketlerden hesaplanan
    public decimal Difference => CalculatedBalance - StoredBalance;
    public bool IsInSync => Difference == 0;
}

public interface IFinanceService
{
    Task<List<ReconciliationResult>> CheckAllAccountsAsync();
    Task<ReconciliationResult> CheckAccountAsync(int accountId);
    Task<bool> SyncBalanceAsync(int accountId);
}
