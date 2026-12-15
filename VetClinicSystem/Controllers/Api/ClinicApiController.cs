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

        [HttpGet("pets")]
        public async Task<IActionResult<IEnumerable<PetDto>>> GetPets(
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

        [HttpGet("pets/{id:int}")]
        public async Task<IActionResult<PetDto>> GetPetById(int id)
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

        [HttpGet("appointments")]
        public async Task<IActionResult<IEnumerable<AppointmentDto>>> GetAppointments(
            [FromQuery] AppointmentStatus? status = null,
            [FromQuery] int? veterinarianId = null,
            [FromQuery] int? petId = null,
            [FromQuery] DateTime? date = null
        )
        {
            var query = _context.Appointments
                .Include(a => a.Pet)
                .Include(a => a.Veterinarian)
                .Include(a => a.Service)
                .AsQueryable();

            if (status.HasValue)
                query = query.Where(a => a.Status == status.Value);

            if(veterinarianId.HasValue)
                query = query.Where(a => a.VeterinarianId == veterinarianId.Value);

            if (petId.HasValue)
                query = query.Where(a => a.PetId == petId.Value);

            if (date.HasValue)
            {
                var startUtc = DateTime.SpecifyKind(date.Value.Date, DateTimeKind.Utc);
                var endUtc = startUtc.AddDays(1)
            }
        }
    }
}
