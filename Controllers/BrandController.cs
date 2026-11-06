using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using EMP.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EMP.Controllers;

[Authorize(Roles = "SuperAdmin,Admin")]
[Route("yoneticim")]
[Route("Admin")]
public class BrandController : Controller
{
    private readonly ApplicationDbContext _context;

    public BrandController(ApplicationDbContext context)
    {
        _context = context;
    }

    private async Task<List<Manufacturer>> GetVisibleManufacturersAsync()
    {
        var query = _context.Manufacturers.AsQueryable();
        if (!User.IsInRole("SuperAdmin"))
        {
            query = query.Where(m => m.IsActive == true);
        }
        return await query.OrderBy(m => m.CompanyName).ToListAsync();
    }

    // ==========================================
    // VEHICLE MODELS (ARAÇ MODELLERİ)
    // ==========================================

    [HttpGet]
    [Route("Modeller")]
    public async Task<IActionResult> VehicleModels()
    {
        var query = _context.VehicleModels.Include(m => m.Manufacturer).AsQueryable();
        
        if (!User.IsInRole("SuperAdmin"))
        {
            query = query.Where(m => m.Manufacturer != null && m.Manufacturer.IsActive == true);
        }

        var models = await query
            .OrderBy(m => m.Manufacturer != null ? m.Manufacturer.CompanyName : "")
            .ThenBy(m => m.ModelName)
            .ToListAsync();

        return View(models);
    }

    [HttpGet]
    [Route("ModelEkle")]
    public async Task<IActionResult> CreateVehicleModel()
    {
        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        return View("VehicleModelForm", new VehicleModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("ModelEkle")]
    public async Task<IActionResult> CreateVehicleModel(VehicleModel model)
    {
        if (ModelState.IsValid)
        {
            _context.VehicleModels.Add(model);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Araç modeli başarıyla eklendi.";
            return RedirectToAction(nameof(VehicleModels));
        }

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        return View("VehicleModelForm", model);
    }

    [HttpGet]
    [Route("ModelDuzenle/{id}")]
    public async Task<IActionResult> EditVehicleModel(int id)
    {
        var model = await _context.VehicleModels.FindAsync(id);
        if (model == null) return NotFound();

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        return View("VehicleModelForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("ModelDuzenle/{id}")]
    public async Task<IActionResult> EditVehicleModel(int id, VehicleModel model)
    {
        if (id != model.ModelId) return NotFound();

        if (ModelState.IsValid)
        {
            _context.Entry(model).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Araç modeli başarıyla güncellendi.";
            return RedirectToAction(nameof(VehicleModels));
        }

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        return View("VehicleModelForm", model);
    }

    // ==========================================
    // VEHICLES (ARAÇLAR)
    // ==========================================

    [HttpGet]
    [Route("Araclar")]
    public async Task<IActionResult> Vehicles()
    {
        var query = _context.Vehicles
            .Include(v => v.Manufacturer)
            .Include(v => v.Model)
            .AsQueryable();

        if (!User.IsInRole("SuperAdmin"))
        {
            query = query.Where(v => v.Manufacturer != null && v.Manufacturer.IsActive == true);
        }

        var vehicles = await query
            .OrderBy(v => v.Manufacturer != null ? v.Manufacturer.CompanyName : "")
            .ThenBy(v => v.Model != null ? v.Model.ModelName : "")
            .ThenBy(v => v.EShortName)
            .Take(1000) // Sınırlandıralım ki performans sorunu olmasın
            .ToListAsync();

        return View(vehicles);
    }

    [HttpGet]
    [Route("AracEkle")]
    public async Task<IActionResult> CreateVehicle()
    {
        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        ViewBag.Models = await _context.VehicleModels.OrderBy(m => m.ModelName).ToListAsync();
        ViewBag.Engines = await _context.Engines.OrderBy(e => e.EngineCode).ToListAsync();
        return View("VehicleForm", new Vehicle());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("AracEkle")]
    public async Task<IActionResult> CreateVehicle(Vehicle vehicle)
    {
        if (ModelState.IsValid)
        {
            _context.Vehicles.Add(vehicle);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Araç başarıyla eklendi.";
            return RedirectToAction(nameof(Vehicles));
        }

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        ViewBag.Models = await _context.VehicleModels.OrderBy(m => m.ModelName).ToListAsync();
        ViewBag.Engines = await _context.Engines.OrderBy(e => e.EngineCode).ToListAsync();
        return View("VehicleForm", vehicle);
    }

    [HttpGet]
    [Route("AracDuzenle/{id}")]
    public async Task<IActionResult> EditVehicle(int id)
    {
        var vehicle = await _context.Vehicles.FindAsync(id);
        if (vehicle == null) return NotFound();

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        ViewBag.Models = await _context.VehicleModels.OrderBy(m => m.ModelName).ToListAsync();
        ViewBag.Engines = await _context.Engines.OrderBy(e => e.EngineCode).ToListAsync();
        return View("VehicleForm", vehicle);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("AracDuzenle/{id}")]
    public async Task<IActionResult> EditVehicle(int id, Vehicle vehicle)
    {
        if (id != vehicle.VehicleId) return NotFound();

        if (ModelState.IsValid)
        {
            _context.Entry(vehicle).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Araç bilgileri başarıyla güncellendi.";
            return RedirectToAction(nameof(Vehicles));
        }

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        ViewBag.Models = await _context.VehicleModels.OrderBy(m => m.ModelName).ToListAsync();
        ViewBag.Engines = await _context.Engines.OrderBy(e => e.EngineCode).ToListAsync();
        return View("VehicleForm", vehicle);
    }

    // ==========================================
    // ENGINES (MOTORLAR)
    // ==========================================

    [HttpGet]
    [Route("Motorlar")]
    public async Task<IActionResult> Engines()
    {
        var query = _context.Engines.Include(e => e.Manufacturer).AsQueryable();

        if (!User.IsInRole("SuperAdmin"))
        {
            query = query.Where(e => e.Manufacturer != null && e.Manufacturer.IsActive == true);
        }

        var engines = await query
            .OrderBy(e => e.Manufacturer != null ? e.Manufacturer.CompanyName : "")
            .ThenBy(e => e.EngineCode)
            .Take(1000)
            .ToListAsync();

        return View(engines);
    }

    [HttpGet]
    [Route("MotorEkle")]
    public async Task<IActionResult> CreateEngine()
    {
        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        return View("EngineForm", new Engine());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MotorEkle")]
    public async Task<IActionResult> CreateEngine(Engine engine)
    {
        if (ModelState.IsValid)
        {
            _context.Engines.Add(engine);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Motor başarıyla eklendi.";
            return RedirectToAction(nameof(Engines));
        }

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        return View("EngineForm", engine);
    }

    [HttpGet]
    [Route("MotorDuzenle/{id}")]
    public async Task<IActionResult> EditEngine(int id)
    {
        var engine = await _context.Engines.FindAsync(id);
        if (engine == null) return NotFound();

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        return View("EngineForm", engine);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("MotorDuzenle/{id}")]
    public async Task<IActionResult> EditEngine(int id, Engine engine)
    {
        if (id != engine.EngineId) return NotFound();

        if (ModelState.IsValid)
        {
            _context.Entry(engine).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Motor bilgileri başarıyla güncellendi.";
            return RedirectToAction(nameof(Engines));
        }

        ViewBag.Manufacturers = await GetVisibleManufacturersAsync();
        return View("EngineForm", engine);
    }

    [HttpGet]
    [Route("GetModelsByManufacturer/{manufacturerId}")]
    public async Task<IActionResult> GetModelsByManufacturer(int manufacturerId)
    {
        var models = await _context.VehicleModels
            .Where(m => m.ManufacturerId == manufacturerId && m.IsActive)
            .OrderBy(m => m.ModelName)
            .Select(m => new { id = m.ModelId, name = m.ModelName })
            .ToListAsync();
        return Json(models);
    }

    [HttpGet]
    [Route("GetEnginesByManufacturer/{manufacturerId}")]
    public async Task<IActionResult> GetEnginesByManufacturer(int manufacturerId)
    {
        var engines = await _context.Engines
            .Where(e => e.ManufacturerId == manufacturerId)
            .OrderBy(e => e.EngineCode)
            .Select(e => new { id = e.EngineId, name = e.EngineCode })
            .ToListAsync();
        return Json(engines);
    }
}
