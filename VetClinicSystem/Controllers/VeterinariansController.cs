using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.Models;

namespace VetClinicSystem.Controllers
{
    [Authorize(Roles="Admin")]
    public class VeterinariansController : Controller
    {
        private readonly ApplicationDbContext _context;
        public VeterinariansController(ApplicationDbContext context)
        {
            _context = context;
        }
        public async Task<IActionResult> Index()
        {
            var vets = await _context.Veterinarians.OrderBy(vets => vets.FullName).ToListAsync();
            return View(vets);
        }
        public IActionResult Create()
        {
            return View(new Veterinarian());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Veterinarian veterinarian)
        {
            if (veterinarian.WorkEndTime <= veterinarian.WorkStartTime)
            {
                ModelState.AddModelError("WorkEndTime", "Mesai bitiş saati, başlangıç saatinden sonra olmalıdır.");
            }
            if (ModelState.IsValid)
            {
                _context.Add(veterinarian);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Yeni veteriner hekim başarıyla eklendi.";
                return RedirectToAction(nameof(Index));
            }
            return View(veterinarian);
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var veterinarian = await _context.Veterinarians.FindAsync(id);
            if (veterinarian == null) return NotFound();

            return View(veterinarian);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Veterinarian veterinarian)
        {
            if (id != veterinarian.Id) return NotFound();
            if(veterinarian.WorkEndTime <= veterinarian.WorkStartTime)
            {
                ModelState.AddModelError("WorkEndTime", "Mesai bitiş saati, başlangıç saatinden sonra olmalıdır.");
            }
            if (ModelState.IsValid)
            {
                _context.Update(veterinarian);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Veteriner hekim bilgileri güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            return View(veterinarian);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var veterinarian = await _context.Veterinarians.FindAsync(id);
            if (veterinarian == null)
            {
                return RedirectToAction(nameof(Index));
            }

            bool hasAppointments = await _context.Appointments.AnyAsync(a => a.VeterinarianId == id);
            if (hasAppointments)
            {
                TempData["Error"] = "Bu veteriner hekime ait randevu kayıtları bulunduğu için silme işlemi yapılamadı.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.Veterinarians.Remove(veterinarian);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Veteriner hekim kaydı silindi.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] = "Bu veteriner hekime ait ilişkili kayıtlar bulunduğu için silme işlemi yapılamadı.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
