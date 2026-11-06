using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using EMP.Services;

namespace EMP.Controllers;

[Authorize(Roles = "SuperAdmin,Admin")]
public class FinanceController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IFinanceService _financeService;

    public FinanceController(ApplicationDbContext context, IFinanceService financeService)
    {
        _context = context;
        _financeService = financeService;
    }

    [Route("Finans/Mutabakat")]
    public async Task<IActionResult> Reconciliation()
    {
        var results = await _financeService.CheckAllAccountsAsync();
        return View(results);
    }

    [HttpPost]
    [Route("Finans/BakiyeDuzelt/{id}")]
    public async Task<IActionResult> SyncBalance(int id)
    {
        await _financeService.SyncBalanceAsync(id);
        TempData["Success"] = "Hesap bakiyesi hareketlerle senkronize edildi.";
        return RedirectToAction(nameof(Reconciliation));
    }

    // --- Cash Desk Management (Kasalar) ---

    [Route("Finans/Kasalar")]
    public async Task<IActionResult> CashDesks()
    {
        var desks = await _context.CashDesks.OrderBy(d => d.CashDeskName).ToListAsync();
        return View(desks);
    }

    [HttpGet]
    public IActionResult CreateCashDesk() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCashDesk(CashDesk model)
    {
        if (ModelState.IsValid)
        {
            model.CurrentBalance = model.OpeningBalance;
            _context.CashDesks.Add(model);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(CashDesks));
        }
        return View(model);
    }

    // --- Cash Transactions (Kasa Hareketleri) ---

    [Route("Finans/KasaHareketleri/{cashDeskId?}")]
    public async Task<IActionResult> CashTransactions(int? cashDeskId)
    {
        var query = _context.CashTransactions
            .Include(t => t.CashDesk)
            .AsQueryable();

        if (cashDeskId.HasValue)
        {
            query = query.Where(t => t.CashDeskId == cashDeskId.Value);
            ViewBag.SelectedDesk = await _context.CashDesks.FindAsync(cashDeskId.Value);
        }

        var transactions = await query.OrderByDescending(t => t.TransactionDate).ToListAsync();
        ViewBag.CashDesks = await _context.CashDesks.ToListAsync();
        
        return View(transactions);
    }

    [HttpGet]
    public async Task<IActionResult> AddTransaction(string type) // In or Out
    {
        ViewBag.Type = type;
        ViewBag.CashDesks = await _context.CashDesks.Where(d => d.IsActive).ToListAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTransaction(CashTransaction model)
    {
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var desk = await _context.CashDesks.FindAsync(model.CashDeskId);
            if (desk == null) return NotFound();

            // Update Balance
            if (model.TransactionType == "In")
                desk.CurrentBalance += model.Amount;
            else
                desk.CurrentBalance -= model.Amount;

            _context.CashTransactions.Add(model);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return RedirectToAction(nameof(CashTransactions), new { cashDeskId = model.CashDeskId });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError("", "Hata: " + ex.Message);
        }

        ViewBag.CashDesks = await _context.CashDesks.Where(d => d.IsActive).ToListAsync();
        return View(model);
    }
}
