using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.ApplicationServices;
using VetClinicSystem.Data;
using VetClinicSystem.Models;

namespace VetClinicSystem.Controllers
{
    [Authorize]
    public class AppointmentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IClinicService _clinicService;

        public AppointmentsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IClinicService clinicService)
        {
            _context = context;
            _userManager = userManager;
            _clinicService = clinicService;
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

            ModelState.Remove(nameof(Appointment.EndTime));
            ModelState.Remove(nameof(Appointment.Status));

            if (!ModelState.IsValid)
            {
                await PopulateDropdownsAsync(appointment);
                return View(appointment);
            }

            var result = await _clinicService.CreateAppointmentAsync(
                appointment.PetId,
                appointment.VeterinarianId,
                appointment.ServiceId,
                appointment.StartTime,
                currentUserId,
                isStaff,
                appointment.Notes);

            if (!result.Success)
            {
                ModelState.AddModelError("StartTime", result.Message);
                await PopulateDropdownsAsync(appointment);
                return View(appointment);
            }

            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, AppointmentStatus status, string? notes = null)
        {
            var currentUserId = _userManager.GetUserId(User);
            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            var result = await _clinicService.UpdateAppointmentStatusAsync(id, status, notes, currentUserId, isStaff);
            if (!result.Success)
            {
                return Forbid();
            }

            TempData["Success"] = result.Message;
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