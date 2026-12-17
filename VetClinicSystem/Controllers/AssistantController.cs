using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.ApplicationServices;
using VetClinicSystem.Data;
using VetClinicSystem.Models;

namespace VetClinicSystem.Controllers
{
    [Authorize]
    public class AssistantController : Controller
    {
        private readonly IClinicService _clinicService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AssistantController(
            IClinicService clinicService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _clinicService = clinicService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public IActionResult Index()
        {
            ViewBag.CurrentRole = User.IsInRole("Admin")
                ? "Admin"
                : User.IsInRole("Veteriner")
                    ? "Veteriner"
                    : "Üye";
            ViewBag.CurrentUserEmail = User.Identity?.Name ?? "";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ask(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return Json(new { reply = "Lütfen bir soru yazın. Örnek: 'Pamuk'un aşı takvimi nedir?' veya 'Yarın boş saatler neler?'" });
            }

            var userId = _userManager.GetUserId(User);
            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");
            var trCulture = new CultureInfo("tr-TR");
            var lower = message.ToLower(trCulture);

            // 1. Aşı takvimi sorgusu
            if (lower.Contains("aşı") || lower.Contains("asi") || lower.Contains("karne"))
            {
                var petsQuery = _context.Pets
                    .Include(p => p.VaccineRecords)
                    .AsQueryable();

                if (!isStaff)
                {
                    petsQuery = petsQuery.Where(p => p.OwnerId == userId);
                }

                var userPets = await petsQuery.ToListAsync();
                var matchedPet = userPets.FirstOrDefault(p => lower.Contains(p.Name.ToLower(trCulture)));

                if (matchedPet == null)
                {
                    var petNames = userPets.Any()
                        ? string.Join(", ", userPets.Select(p => p.Name))
                        : "kayıtlı evcil hayvanınız yok";
                    return Json(new { reply = $"Hangi evcil hayvanın aşılarını görmek istediğinizi anlayamadım. Erişebildiğiniz hayvanlar: {petNames}. Örn: 'Pamuk aşı takvimi'" });
                }

                var schedule = await _clinicService.GetVaccineScheduleAsync(matchedPet.Name, userId, isStaff);
                var sb = new StringBuilder();
                sb.AppendLine($"🐾 <strong>{matchedPet.Name} ({matchedPet.Species}) Aşı Durumu</strong><br/>");

                bool mentionsTomorrow = lower.Contains("yarın") || lower.Contains("yarin");
                DateTime tomorrowDate = DateTime.Today.AddDays(1);

                if (mentionsTomorrow)
                {
                    var tomorrowVaccines = matchedPet.VaccineRecords
                        .Where(v =>
                            v.AdministeredDate.ToLocalTime().Date == tomorrowDate ||
                            (v.NextDueDate.HasValue && v.NextDueDate.Value.ToLocalTime().Date == tomorrowDate))
                        .ToList();

                    if (tomorrowVaccines.Any())
                    {
                        sb.AppendLine($"<strong>Yarın ({tomorrowDate:dd.MM.yyyy}) Tarihli Aşı Kayıtları:</strong><ul>");
                        foreach (var tv in tomorrowVaccines)
                        {
                            sb.AppendLine($"<li>{tv.VaccineName} — Uygulama: {tv.AdministeredDate.ToLocalTime():dd.MM.yyyy}" +
                                          (tv.NextDueDate.HasValue ? $", Sonraki Doz: {tv.NextDueDate.Value.ToLocalTime():dd.MM.yyyy}" : "") +
                                          "</li>");
                        }
                        sb.AppendLine("</ul>");
                    }
                    else
                    {
                        sb.AppendLine($"Yarın ({tomorrowDate:dd.MM.yyyy}) için kayıtlı aşı bulunamadı.<br/>");
                    }
                }

                if (schedule != null && schedule.UpcomingVaccines.Any())
                {
                    sb.AppendLine("<strong>Yaklaşan Aşılar:</strong><ul>");
                    foreach (var v in schedule.UpcomingVaccines)
                    {
                        sb.AppendLine($"<li>{v.VaccineName} — Hatırlatma: {v.NextDueDate:dd.MM.yyyy}</li>");
                    }
                    sb.AppendLine("</ul>");
                }
                else if (!mentionsTomorrow)
                {
                    sb.AppendLine("Yaklaşan planlı bir aşı kaydı yok.<br/>");
                }

                if (schedule != null && schedule.PastVaccines.Any())
                {
                    sb.AppendLine("<strong>Kayıtlı / Geçmiş Aşılar:</strong><ul>");
                    foreach (var v in schedule.PastVaccines)
                    {
                        sb.AppendLine($"<li>{v.VaccineName} — Tarih: {v.AdministeredDate:dd.MM.yyyy}</li>");
                    }
                    sb.AppendLine("</ul>");
                }

                return Json(new { reply = sb.ToString() });
            }

            // 2. Müsait saatler / Randevu sorgusu
            if (lower.Contains("boş") || lower.Contains("müsait") || lower.Contains("saat") || lower.Contains("randevu"))
            {
                var service = await _context.Services.OrderBy(s => s.Id).FirstOrDefaultAsync();
                if (service == null)
                {
                    return Json(new { reply = "Sistemde henüz tanımlı bir klinik hizmeti bulunmuyor." });
                }

                var targetDate = (lower.Contains("yarın") || lower.Contains("yarin"))
                    ? DateTime.Today.AddDays(1)
                    : DateTime.Today;

                var slots = await _clinicService.GetAvailableSlotsAsync(service.Id, targetDate);

                if (!slots.Any())
                {
                    return Json(new { reply = $"{targetDate:dd.MM.yyyy} tarihinde '{service.Name}' hizmeti için uygun boş saat bulunamadı." });
                }

                var sb = new StringBuilder();
                sb.AppendLine($"📅 <strong>{targetDate:dd.MM.yyyy}</strong> için <strong>{service.Name}</strong> uygun saatleri (ilk 6 sonuç):<ul>");
                foreach (var s in slots.Take(6))
                {
                    sb.AppendLine($"<li>{s.VeterinarianName}: {s.StartTime:HH:mm} - {s.EndTime:HH:mm}</li>");
                }
                sb.AppendLine("</ul><small>Randevu almak için 'Randevular' menüsünü kullanabilirsiniz.</small>");

                return Json(new { reply = sb.ToString() });
            }

            // 3. Genel yardım
            return Json(new
            {
                reply = "Size şu konularda yardımcı olabilirim:<br/>• <strong>Aşı takvimi:</strong> <em>'Pamuk yarın aşısı var mı?'</em> veya <em>'Pamuk aşı takvimi'</em><br/>• <strong>Müsait saatler:</strong> <em>'Yarın boş saatler neler?'</em>"
            });
        }
    }
}