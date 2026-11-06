using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using System.Security.Claims;

namespace EMP.Controllers;

[Authorize]
public class AddressController : Controller
{
    private readonly ApplicationDbContext _context;

    public AddressController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var customerId = int.Parse(User.FindFirst("CustomerId")?.Value ?? "0");
        var addresses = await _context.Addresses
            .Where(a => a.CustomerId == customerId)
            .ToListAsync();
        return View(addresses);
    }

    [HttpGet]
    public IActionResult Create() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Address model)
    {
        var customerId = int.Parse(User.FindFirst("CustomerId")?.Value ?? "0");
        model.CustomerId = customerId;

        if (ModelState.IsValid)
        {
            if (model.IsDefault == true)
            {
                // Unset other defaults
                var others = await _context.Addresses.Where(a => a.CustomerId == customerId).ToListAsync();
                others.ForEach(a => a.IsDefault = false);
            }

            _context.Addresses.Add(model);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var customerId = int.Parse(User.FindFirst("CustomerId")?.Value ?? "0");
        var address = await _context.Addresses.FirstOrDefaultAsync(a => a.AddressId == id && a.CustomerId == customerId);
        if (address == null) return NotFound();
        return View(address);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Address model)
    {
        var customerId = int.Parse(User.FindFirst("CustomerId")?.Value ?? "0");
        if (model.CustomerId != customerId) return Unauthorized();

        if (ModelState.IsValid)
        {
            if (model.IsDefault == true)
            {
                var others = await _context.Addresses.Where(a => a.CustomerId == customerId && a.AddressId != model.AddressId).ToListAsync();
                others.ForEach(a => a.IsDefault = false);
            }

            _context.Update(model);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var customerId = int.Parse(User.FindFirst("CustomerId")?.Value ?? "0");
        var address = await _context.Addresses.FirstOrDefaultAsync(a => a.AddressId == id && a.CustomerId == customerId);
        if (address != null)
        {
            _context.Addresses.Remove(address);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
