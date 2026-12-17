using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.ApplicationServices;
using VetClinicSystem.Data;
using VetClinicSystem.Dtos;
using VetClinicSystem.Models;

namespace VetClinicSystem.Controllers.Api
{
    [ApiController]
    [Route("api/[controller]")]
    public class ClinicApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IClinicService _clinicService;

        public ClinicApiController(ApplicationDbContext context, IClinicService clinicService)
        {
            _context = context;
            _clinicService = clinicService;
        }

        // GET: api/ClinicApi/pets?species=Kedi&name=Pamuk&minWeight=2
        [HttpGet("pets")]
        public async Task<ActionResult<IEnumerable<PetDto>>> GetPets(
            [FromQuery] string? species = null,
            [FromQuery] string? name = null,
            [FromQuery] double? minWeight = null)
        {
            var query = _context.Pets
                .Include(p => p.Owner)
                .Include(p => p.VaccineRecords)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(species))
            {
                query = query.Where(p => EF.Functions.ILike(p.Species, $"%{species.Trim()}%"));
            }

            if (!string.IsNullOrWhiteSpace(name))
            {
                query = query.Where(p => EF.Functions.ILike(p.Name, $"%{name.Trim()}%"));
            }

            if (minWeight.HasValue)
            {
                query = query.Where(p => p.Weight.HasValue && p.Weight.Value >= minWeight.Value);
            }

            var result = await query
                .OrderBy(p => p.Name)
                .Select(p => new PetDto(
                    p.Id,
                    p.Name,
                    p.Species,
                    p.Breed,
                    p.Weight,
                    p.PhotoUrl,
                    p.BirthDate,
                    p.Owner != null ? p.Owner.FullName : null,
                    p.VaccineRecords.Count
                ))
                .ToListAsync();

            return Ok(result);
        }

        // GET: api/ClinicApi/pets/5
        [HttpGet("pets/{id:int}")]
        public async Task<ActionResult<PetDto>> GetPetById(int id)
        {
            var pet = await _context.Pets
                .Include(p => p.Owner)
                .Include(p => p.VaccineRecords)
                .Where(p => p.Id == id)
                .Select(p => new PetDto(
                    p.Id,
                    p.Name,
                    p.Species,
                    p.Breed,
                    p.Weight,
                    p.PhotoUrl,
                    p.BirthDate,
                    p.Owner != null ? p.Owner.FullName : null,
                    p.VaccineRecords.Count
                ))
                .FirstOrDefaultAsync();

            if (pet == null)
                return NotFound(new { message = $"Id={id} olan evcil hayvan bulunamadı." });

            return Ok(pet);
        }

        // GET: api/ClinicApi/appointments?status=Beklemede&veterinarianId=1&date=2026-12-15
        [HttpGet("appointments")]
        public async Task<ActionResult<IEnumerable<AppointmentDto>>> GetAppointments(
            [FromQuery] AppointmentStatus? status = null,
            [FromQuery] int? veterinarianId = null,
            [FromQuery] int? petId = null,
            [FromQuery] DateTime? date = null)
        {
            var query = _context.Appointments
                .Include(a => a.Pet)
                .Include(a => a.Veterinarian)
                .Include(a => a.Service)
                .AsQueryable();

            if (status.HasValue)
                query = query.Where(a => a.Status == status.Value);

            if (veterinarianId.HasValue)
                query = query.Where(a => a.VeterinarianId == veterinarianId.Value);

            if (petId.HasValue)
                query = query.Where(a => a.PetId == petId.Value);

            if (date.HasValue)
            {
                var startUtc = DateTime.SpecifyKind(date.Value.Date, DateTimeKind.Utc);
                var endUtc = startUtc.AddDays(1);
                query = query.Where(a => a.StartTime >= startUtc && a.StartTime < endUtc);
            }

            var list = await query
                .OrderByDescending(a => a.StartTime)
                .Select(a => new AppointmentDto(
                    a.Id,
                    a.StartTime,
                    a.EndTime,
                    a.Status.ToString(),
                    a.Notes,
                    a.PetId,
                    a.Pet != null ? a.Pet.Name : string.Empty,
                    a.Pet != null ? a.Pet.Species : string.Empty,
                    a.VeterinarianId,
                    a.Veterinarian != null ? a.Veterinarian.FullName : string.Empty,
                    a.ServiceId,
                    a.Service != null ? a.Service.Name : string.Empty,
                    a.Service != null ? a.Service.Price : 0m
                ))
                .ToListAsync();

            return Ok(list);
        }

        // GET: api/ClinicApi/available-slots?serviceId=1&date=2026-12-15
        [HttpGet("available-slots")]
        public async Task<ActionResult<IEnumerable<AvailableSlotDto>>> GetAvailableSlots(
            [FromQuery] int serviceId,
            [FromQuery] DateTime? date = null)
        {
            if (serviceId <= 0)
                return BadRequest(new { message = "Geçerli bir serviceId parametresi zorunludur." });

            var targetDate = date ?? DateTime.Today.AddDays(1);
            var slots = await _clinicService.GetAvailableSlotsAsync(serviceId, targetDate);
            return Ok(slots);
        }

        [HttpGet("reports/service-revenue")]
        public async Task<ActionResult<IEnumerable<ServiceRevenueReportDto>>> GetServiceRevenueReport()
        {
            var report = await _context.Appointments
                .Include(a => a.Service)
                .Where(a => a.Service != null && a.Status != AppointmentStatus.Reddedildi)
                .GroupBy(a => new
                {
                    a.ServiceId,
                    ServiceName = a.Service!.Name,
                    a.Service.Price
                })
                .Select(g => new ServiceRevenueReportDto
                {
                    ServiceId = g.Key.ServiceId,
                    ServiceName = g.Key.ServiceName,
                    AppointmentCount = g.Count(),
                    TotalRevenue = g.Count() * g.Key.Price
                })
                .OrderByDescending(r => r.TotalRevenue)
                .ToListAsync();

            return Ok(report);
        }

        // POST: api/ClinicApi/appointments
        [HttpPost("appointments")]
        public async Task<ActionResult<AppointmentDto>> CreateAppointment([FromBody] CreateAppointmentApiRequest request)
        {
            if (request.PetId <= 0 || request.VeterinarianId <= 0 || request.ServiceId <= 0)
                return BadRequest(new { message = "PetId, VeterinarianId ve ServiceId alanları pozitif tam sayı olmalıdır." });

            var result = await _clinicService.CreateAppointmentAsync(
                request.PetId,
                request.VeterinarianId,
                request.ServiceId,
                request.StartTime,
                requestingUserId: null,
                isStaff: true,
                notes: request.Notes);

            if (!result.Success || result.Data == null)
                return BadRequest(new { message = result.Message });

            var created = await _context.Appointments
                .Include(a => a.Pet)
                .Include(a => a.Veterinarian)
                .Include(a => a.Service)
                .FirstAsync(a => a.Id == result.Data.Id);

            var dto = new AppointmentDto(
                created.Id,
                created.StartTime,
                created.EndTime,
                created.Status.ToString(),
                created.Notes,
                created.PetId,
                created.Pet?.Name ?? string.Empty,
                created.Pet?.Species ?? string.Empty,
                created.VeterinarianId,
                created.Veterinarian?.FullName ?? string.Empty,
                created.ServiceId,
                created.Service?.Name ?? string.Empty,
                created.Service?.Price ?? 0m
            );

            return CreatedAtAction(nameof(GetAppointments), new { id = dto.Id }, dto);
        }

        // PATCH: api/ClinicApi/appointments/5/status
        [HttpPatch("appointments/{id:int}/status")]
        public async Task<ActionResult<AppointmentDto>> UpdateAppointmentStatus(
            int id,
            [FromBody] UpdateAppointmentStatusApiRequest request)
        {
            var result = await _clinicService.UpdateAppointmentStatusAsync(
                id,
                request.Status,
                request.Notes,
                requestingUserId: null,
                isStaff: true);

            if (!result.Success)
            {
                if (result.Message.Contains("bulunamadı", StringComparison.OrdinalIgnoreCase))
                    return NotFound(new { message = result.Message });

                return BadRequest(new { message = result.Message });
            }

            var updated = await _context.Appointments
                .Include(a => a.Pet)
                .Include(a => a.Veterinarian)
                .Include(a => a.Service)
                .FirstAsync(a => a.Id == id);

            var dto = new AppointmentDto(
                updated.Id,
                updated.StartTime,
                updated.EndTime,
                updated.Status.ToString(),
                updated.Notes,
                updated.PetId,
                updated.Pet?.Name ?? string.Empty,
                updated.Pet?.Species ?? string.Empty,
                updated.VeterinarianId,
                updated.Veterinarian?.FullName ?? string.Empty,
                updated.ServiceId,
                updated.Service?.Name ?? string.Empty,
                updated.Service?.Price ?? 0m
            );

            return Ok(dto);
        }
    }
}