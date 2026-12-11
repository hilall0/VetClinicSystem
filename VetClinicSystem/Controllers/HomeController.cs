using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.Models;

namespace VetClinicSystem.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        
        public HomeController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }
        public async Task<IActionResult> Index()
        {
            var model = new DashboardViewModel
            {
                IsAuthenticated = User.Identity?.IsAuthenticated == true,
                ClinicServices = await _context.Services.OrderBy(s => s.Name).ToListAsync()
            };

            if (!model.IsAuthenticated)
            {
                model.TotalVeterinarians = await _context.Veterinarians.CountAsync();
                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);
            model.FullName = user?.FullName ?? User.Identity?.Name ?? "Kullanıcı";
            model.IsStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            DateTime nowUtc = DateTime.UtcNow;

            if (model.IsStaff)
            {
                model.TotalPets = await _context.Pets.CountAsync();
                model.TotalVeterinarians = await _context.Veterinarians.CountAsync();
                model.PendingAppointmentsCount = await _context.Appointments
                    .CountAsync(a => a.Status == AppointmentStatus.Beklemede);

                model.UpcomingAppointments = await _context.Appointments
                    .Include(a => a.Pet).ThenInclude(p => p!.Owner)
                    .Include(a => a.Veterinarian)
                    .Include(a => a.Service)
                    .Where(a => a.StartTime >= nowUtc.Date && a.Status != AppointmentStatus.IptalEdildi)
                    .OrderBy(a => a.StartTime)
                    .Take(8)
                    .ToListAsync();

                model.UpcomingAppointmentsCount = model.UpcomingAppointments.Count;
            }
            else if (user != null)
            {
                model.TotalPets = await _context.Pets.CountAsync(p => p.OwnerId == user.Id);

                model.UpcomingAppointments = await _context.Appointments
                    .Include(a => a.Pet)
                    .Include(a => a.Veterinarian)
                    .Include(a => a.Service)
                    .Where(a => a.Pet!.OwnerId == user.Id
                            && a.StartTime >= nowUtc
                            && a.Status != AppointmentStatus.IptalEdildi)
                    .OrderBy(a => a.StartTime)
                    .Take(5)
                    .ToListAsync();

                model.UpcomingAppointmentsCount = model.UpcomingAppointments.Count;

                model.UpcomingVaccines = await _context.VaccineRecords
                    .Include(v => v.Pet)
                    .Where(v => v.Pet!.OwnerId == user.Id
                                && v.NextDueDate != null
                                && v.NextDueDate >= nowUtc.Date)
                    .OrderBy(v => v.NextDueDate)
                    .Take(5)
                    .ToListAsync();
            }
            return View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
