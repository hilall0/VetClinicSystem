using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.Models;

namespace VetClinicSystem.Controllers
{
    [Authorize]
    public class AppointmentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AppointmentsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var currentUserId = _userManager.GetUserId(User);
            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            var query = _context.Appointments
                .Include(a => a.Pet)
                    .ThenInclude(p => p!.Owner)
                .Include(a => a.Veterinarian)
                .Include(a => a.Service)
                .AsQueryable();

            if (!isStaff)
            {
                query = query.Where(a => a.Pet!.OwnerId == currentUserId);
            }

            var appointments = await query
                .OrderByDescending(a => a.StartTime)
                .ToListAsync();

            return View(appointments);
        }

        public async Task<IActionResult> Create()
        {
            await PopulateDropdownsAsync();

            var defaultModel = new Appointment
            {
                StartTime = DateTime.Today.AddDays(1).AddHours(10)
            };

            return View(defaultModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Appointment appointment)
        {
            var currentUserId = _userManager.GetUserId(User);
            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            var pet = await _context.Pets.FindAsync(appointment.PetId);
            var vet = await _context.Veterinarians.FindAsync(appointment.VeterinarianId);
            var service = await _context.Services.FindAsync(appointment.ServiceId);

            if (pet == null || vet == null || service == null)
            {
                ModelState.AddModelError(string.Empty, "Lütfen geçerli bir hasta, veteriner hekim ve hizmet seçiniz.");
                await PopulateDropdownsAsync(appointment);
                return View(appointment);
            }

            if (!isStaff && pet.OwnerId != currentUserId)
            {
                return Forbid();
            }

            if (appointment.StartTime <= DateTime.Now)
            {
                ModelState.AddModelError("StartTime", "Geçmiş bir tarih ve saate randevu oluşturulamaz.");
            }

            TimeSpan requestedStart = appointment.StartTime.TimeOfDay;
            TimeSpan requestedEnd = requestedStart.Add(TimeSpan.FromMinutes(service.DurationMinutes));

            if (requestedStart < vet.WorkStartTime || requestedEnd > vet.WorkEndTime)
            {
                ModelState.AddModelError("StartTime",
                    $"{vet.FullName} yalnızca {vet.WorkStartTime:hh\\:mm} - {vet.WorkEndTime:hh\\:mm} saatleri arasında çalışmaktadır (Hizmet süresi: {service.DurationMinutes} dk).");
            }

            DateTime newStartUtc = DateTime.SpecifyKind(appointment.StartTime, DateTimeKind.Utc);
            DateTime newEndUtc = newStartUtc.AddMinutes(service.DurationMinutes);

            bool hasConflict = await _context.Appointments.AnyAsync(existing =>
                existing.VeterinarianId == vet.Id &&
                existing.Status != AppointmentStatus.IptalEdildi &&
                existing.StartTime < newEndUtc &&
                existing.EndTime > newStartUtc);

            if (hasConflict)
            {
                ModelState.AddModelError("StartTime",
                    $"{vet.FullName} için seçilen tarih ve saat aralığında başka bir randevu bulunmaktadır. Lütfen farklı bir saat seçiniz.");
            }

            if (ModelState.IsValid)
            {
                appointment.StartTime = newStartUtc;
                appointment.EndTime = newEndUtc;
                appointment.Status = AppointmentStatus.Beklemede;

                _context.Appointments.Add(appointment);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Randevunuz başarıyla oluşturuldu.";
                return RedirectToAction(nameof(Index));
            }

            await PopulateDropdownsAsync(appointment);
            return View(appointment);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, AppointmentStatus status, string? notes = null)
        {
            var appointment = await _context.Appointments
                .Include(a => a.Pet)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (appointment == null) return NotFound();

            var currentUserId = _userManager.GetUserId(User);
            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            if (!isStaff)
            {
                if (appointment.Pet?.OwnerId != currentUserId || status != AppointmentStatus.IptalEdildi)
                {
                    return Forbid();
                }
            }

            appointment.Status = status;
            if (!string.IsNullOrWhiteSpace(notes))
            {
                appointment.Notes = notes.Trim();
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Randevu durumu güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        private async Task PopulateDropdownsAsync(Appointment? selected = null)
        {
            var currentUserId = _userManager.GetUserId(User);
            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            var petsQuery = _context.Pets.Include(p => p.Owner).AsQueryable();
            if (!isStaff)
            {
                petsQuery = petsQuery.Where(p => p.OwnerId == currentUserId);
            }

            var pets = await petsQuery.OrderBy(p => p.Name).ToListAsync();
            var vets = await _context.Veterinarians.OrderBy(v => v.FullName).ToListAsync();
            var services = await _context.Services.OrderBy(s => s.Name).ToListAsync();

            ViewBag.PetId = new SelectList(
                pets.Select(p => new { p.Id, Display = isStaff ? $"{p.Name} ({p.Species}) - {p.Owner?.FullName}" : $"{p.Name} ({p.Species})" }),
                "Id", "Display", selected?.PetId);

            ViewBag.VeterinarianId = new SelectList(
                vets.Select(v => new { v.Id, Display = $"{v.FullName} ({v.Specialty} | {v.WorkStartTime:hh\\:mm}-{v.WorkEndTime:hh\\:mm})" }),
                "Id", "Display", selected?.VeterinarianId);

            ViewBag.ServiceId = new SelectList(
                services.Select(s => new { s.Id, Display = $"{s.Name} ({s.DurationMinutes} dk - {s.Price:N0} ₺)" }),
                "Id", "Display", selected?.ServiceId);
        }
    }
}