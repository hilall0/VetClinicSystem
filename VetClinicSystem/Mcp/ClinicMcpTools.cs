using System.ComponentModel;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetClinicSystem.ApplicationServices;
using VetClinicSystem.Data;

namespace VetClinicSystem.Mcp
{
    [McpServerToolType]
    public class ClinicMcpTools
    {
        private readonly IClinicService _clinicService;
        private readonly ApplicationDbContext _context;

        public ClinicMcpTools(IClinicService clinicService, ApplicationDbContext context)
        {
            _clinicService = clinicService;
            _context = context;
        }

        [McpServerTool, Description("Belirli bir klinik hizmeti ve tarih için uygun veteriner randevu saatlerini getirir.")]
        public async Task<string> GetAvailableSlots(
            [Description("Hizmet ID'si (örneğin 1)")] int serviceId,
            [Description("Tarih (YYYY-AA-GG formatında, örneğin 2026-12-20)")] string date)
        {
            if (!DateTime.TryParse(date, out var parsedDate))
            {
                return JsonSerializer.Serialize(new { error = "Geçersiz tarih formatı. YYYY-AA-GG kullanın." });
            }

            var slots = await _clinicService.GetAvailableSlotsAsync(serviceId, parsedDate);
            return JsonSerializer.Serialize(slots, new JsonSerializerOptions { WriteIndented = true });
        }

        [McpServerTool, Description("Evcil hayvan adına göre uygulanmış ve yaklaşan aşı takvimini listeler.")]
        public async Task<string> GetVaccineSchedule(
            [Description("Evcil hayvanın adı (örneğin Pamuk)")] string petName)
        {
            var summary = await _clinicService.GetVaccineScheduleAsync(petName, userId: null, isStaff: true);
            if (summary == null)
            {
                return JsonSerializer.Serialize(new { message = $"'{petName}' adına kayıtlı evcil hayvan bulunamadı." });
            }

            var payload = new
            {
                summary.PetId,
                summary.PetName,
                summary.Species,
                PastVaccines = summary.PastVaccines.Select(v => new
                {
                    v.Id,
                    v.VaccineName,
                    AdministeredDate = v.AdministeredDate.ToString("yyyy-MM-dd"),
                    NextDueDate = v.NextDueDate?.ToString("yyyy-MM-dd")
                }),
                UpcomingVaccines = summary.UpcomingVaccines.Select(v => new
                {
                    v.Id,
                    v.VaccineName,
                    AdministeredDate = v.AdministeredDate.ToString("yyyy-MM-dd"),
                    NextDueDate = v.NextDueDate?.ToString("yyyy-MM-dd")
                })
            };

            return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        }

        [McpServerTool, Description("Ortak klinik iş kurallarına göre (çakışma ve mesai saati kontrolüyle) yeni randevu oluşturur.")]
        public async Task<string> CreateClinicAppointment(
            [Description("Evcil hayvan ID'si")] int petId,
            [Description("Veteriner hekim ID'si")] int veterinarianId,
            [Description("Hizmet ID'si")] int serviceId,
            [Description("Başlangıç tarih ve saati (örneğin 2026-12-20T10:30:00)")] string startTime,
            [Description("İsteğe bağlı randevu/muayene notu")] string? notes = null)
        {
            if (!DateTime.TryParse(startTime, out var parsedStart))
            {
                return JsonSerializer.Serialize(new { success = false, message = "Geçersiz tarih/saat formatı." });
            }

            var result = await _clinicService.CreateAppointmentAsync(
                petId,
                veterinarianId,
                serviceId,
                parsedStart,
                requestingUserId: null,
                isStaff: true,
                notes: notes);

            return JsonSerializer.Serialize(new
            {
                result.Success,
                result.Message,
                AppointmentId = result.Data?.Id,
                StartTime = result.Data?.StartTime,
                EndTime = result.Data?.EndTime,
                Status = result.Data?.Status.ToString()
            }, new JsonSerializerOptions { WriteIndented = true });
        }
    }
}