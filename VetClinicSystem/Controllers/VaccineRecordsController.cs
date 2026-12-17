using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.Models;

namespace VetClinicSystem.Controllers
{
    [Authorize(Roles = "Admin,Veteriner")]
    public class VaccineRecordsController : Controller
    {
        private readonly ApplicationDbContext _context;
        public VaccineRecordsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Create(int? petId)
        {
            if (petId == null) return NotFound();

            var pet = await _context.Pets
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(p => p.Id == petId);

            if (pet == null) return NotFound();

            ViewBag.Pet = pet;

            var model = new VaccineRecord
            {
                PetId = pet.Id,
                AdministeredDate = DateTime.Today
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(VaccineRecord record)
        {
            var pet = await _context.Pets
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(p => p.Id == record.PetId);

            if (pet == null) return NotFound();
            if (record.NextDueDate.HasValue && record.NextDueDate.Value < record.AdministeredDate)
            {
                ModelState.AddModelError("NextDueDate", "Sonraki hatırlatma tarihi, uygulama tarihinden önce olamaz.");
            }
            if (ModelState.IsValid)
            {
                record.AdministeredDate = DateTime.SpecifyKind(record.AdministeredDate, DateTimeKind.Utc);
                if (record.NextDueDate.HasValue)
                {
                    record.NextDueDate = DateTime.SpecifyKind(record.NextDueDate.Value, DateTimeKind.Utc);
                }

                _context.VaccineRecords.Add(record);
                await _context.SaveChangesAsync();

                TempData["Success"] = $"{pet.Name} için '{record.VaccineName}' aşı kaydı eklendi.";
                return RedirectToAction("Details", "Pets", new { id = pet.Id });
            }

            ViewBag.Pet = pet;
            return View(record);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var record = await _context.VaccineRecords.FindAsync(id);
            if (record == null) return NotFound();

            int petId = record.PetId;
            _context.VaccineRecords.Remove(record);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Aşı kaydı silindi.";
            return RedirectToAction("Details", "Pets", new { id = petId });
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var record = await _context.VaccineRecords
                .Include(v => v.Pet)
                    .ThenInclude(p => p!.Owner)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (record == null) return NotFound();

            ViewBag.Pet = record.Pet;
            return View(record);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, VaccineRecord updatedRecord)
        {
            if (id != updatedRecord.Id) return NotFound();

            var existingRecord = await _context.VaccineRecords
                .Include(v => v.Pet)
                    .ThenInclude(p => p!.Owner)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (existingRecord == null) return NotFound();

            if (updatedRecord.NextDueDate.HasValue && updatedRecord.NextDueDate.Value < updatedRecord.AdministeredDate)
            {
                ModelState.AddModelError("NextDueDate", "Sonraki hatırlatma tarihi, uygulama tarihinden önce olamaz.");
            }

            if (ModelState.IsValid)
            {
                existingRecord.VaccineName = updatedRecord.VaccineName;
                existingRecord.AdministeredDate = DateTime.SpecifyKind(updatedRecord.AdministeredDate, DateTimeKind.Utc);
                existingRecord.NextDueDate = updatedRecord.NextDueDate.HasValue
                    ? DateTime.SpecifyKind(updatedRecord.NextDueDate.Value, DateTimeKind.Utc)
                    : null;

                await _context.SaveChangesAsync();
                TempData["Success"] = "Aşı kaydı güncellendi.";
                return RedirectToAction("Details", "Pets", new { id = existingRecord.PetId });
            }
            ViewBag.Pet = existingRecord.Pet;
            return View(updatedRecord);

        }
    }
}
