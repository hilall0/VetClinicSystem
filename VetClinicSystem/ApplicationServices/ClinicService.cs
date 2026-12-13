using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.Models;

namespace VetClinicSystem.ApplicationServices
{
    public class ClinicService : IClinicService
    {
        private readonly ApplicationDbContext _context;

        public ClinicService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<AvailableSlotDto>> GetAvailableSlotsAsync(int serviceId, DateTime date)
        {
            var service = await _context.Services
                .Include(s => s.Veterinarians)
                .FirstOrDefaultAsync(s => s.Id == serviceId);

            if (service == null)
                return new List<AvailableSlotDto>();

            var eligibleVets = service.Veterinarians.Any()
                ? service.Veterinarians.ToList()
                : await _context.Veterinarians.ToListAsync();

            var dayStartUtc = DateTime.SpecifyKind(date.Date, DateTimeKind.Utc);
            var dayEndUtc = dayStartUtc.AddDays(1);

            var vetIds = eligibleVets.Select(v => v.Id).ToList();
            var existingAppointments = await _context.Appointments
                .Where(a => vetIds.Contains(a.VeterinarianId) &&
                            a.Status != AppointmentStatus.IptalEdildi &&
                            a.Status != AppointmentStatus.Reddedildi &&
                            a.StartTime < dayEndUtc &&
                            a.EndTime > dayStartUtc)
                .ToListAsync();

            var slots = new List<AvailableSlotDto>();
            var step = TimeSpan.FromMinutes(30);
            var duration = TimeSpan.FromMinutes(service.DurationMinutes);

            foreach (var vet in eligibleVets.OrderBy(v => v.FullName))
            {
                var current = dayStartUtc.Add(vet.WorkStartTime);
                var workEnd = dayStartUtc.Add(vet.WorkEndTime);

                while (current.Add(duration) <= workEnd)
                {
                    var slotEnd = current.Add(duration);

                    bool overlaps = existingAppointments.Any(a =>
                        a.VeterinarianId == vet.Id &&
                        a.StartTime < slotEnd &&
                        a.EndTime > current);

                    if (!overlaps && current > DateTime.Now)
                    {
                        slots.Add(new AvailableSlotDto(
                            vet.Id,
                            vet.FullName,
                            vet.Specialty,
                            current,
                            slotEnd
                        ));
                    }

                    current = current.Add(step);
                }
            }

            return slots;
        }

        public async Task<PetVaccineSummaryDto?> GetVaccineScheduleAsync(string petName, string? userId = null, bool isStaff = false)
        {
            if (string.IsNullOrWhiteSpace(petName))
                return null;

            var query = _context.Pets
                .Include(p => p.VaccineRecords)
                .Where(p => EF.Functions.ILike(p.Name, $"%{petName.Trim()}%"));

            if (!isStaff && !string.IsNullOrWhiteSpace(userId))
            {
                query = query.Where(p => p.OwnerId == userId);
            }

            var pet = await query.FirstOrDefaultAsync();
            if (pet == null)
                return null;

            var now = DateTime.UtcNow;
            var past = pet.VaccineRecords
                .Where(v => v.AdministeredDate <= now)
                .OrderByDescending(v => v.AdministeredDate)
                .ToList();

            var upcoming = pet.VaccineRecords
                .Where(v => v.NextDueDate.HasValue && v.NextDueDate.Value >= now.Date)
                .OrderBy(v => v.NextDueDate)
                .ToList();

            return new PetVaccineSummaryDto(pet.Id, pet.Name, pet.Species, past, upcoming);
        }

        public async Task<ServiceResult<Appointment>> CreateAppointmentAsync(
            int petId,
            int veterinarianId,
            int serviceId,
            DateTime startTime,
            string? requestingUserId = null,
            bool isStaff = false,
            string? notes = null)
        {
            var pet = await _context.Pets.FindAsync(petId);
            var vet = await _context.Veterinarians
                .Include(v => v.Services)
                .FirstOrDefaultAsync(v => v.Id == veterinarianId);
            var service = await _context.Services.FindAsync(serviceId);

            if (pet == null || vet == null || service == null)
            {
                return new ServiceResult<Appointment>(false, "Geçerli bir evcil hayvan, veteriner hekim ve hizmet seçilmelidir.");
            }

            if (!isStaff && !string.IsNullOrWhiteSpace(requestingUserId) && pet.OwnerId != requestingUserId)
            {
                return new ServiceResult<Appointment>(false, "Başka bir kullanıcıya ait evcil hayvan için randevu oluşturamazsınız.");
            }

            if (vet.Services.Any() && vet.Services.All(s => s.Id != serviceId))
            {
                return new ServiceResult<Appointment>(false, $"{vet.FullName} seçilen '{service.Name}' hizmetini sunmamaktadır.");
            }

            if (startTime <= DateTime.Now)
            {
                return new ServiceResult<Appointment>(false, "Geçmiş bir tarih ve saate randevu oluşturulamaz.");
            }

            TimeSpan requestedStart = startTime.TimeOfDay;
            TimeSpan requestedEnd = requestedStart.Add(TimeSpan.FromMinutes(service.DurationMinutes));

            if (requestedStart < vet.WorkStartTime || requestedEnd > vet.WorkEndTime)
            {
                return new ServiceResult<Appointment>(
                    false,
                    $"{vet.FullName} yalnızca {vet.WorkStartTime:hh\\:mm} - {vet.WorkEndTime:hh\\:mm} saatleri arasında çalışmaktadır (Hizmet süresi: {service.DurationMinutes} dk)."
                );
            }

            var newStartUtc = DateTime.SpecifyKind(startTime, DateTimeKind.Utc);
            var newEndUtc = newStartUtc.AddMinutes(service.DurationMinutes);

            bool hasConflict = await _context.Appointments.AnyAsync(existing =>
                existing.VeterinarianId == vet.Id &&
                existing.Status != AppointmentStatus.IptalEdildi &&
                existing.Status != AppointmentStatus.Reddedildi &&
                existing.StartTime < newEndUtc &&
                existing.EndTime > newStartUtc);

            if (hasConflict)
            {
                return new ServiceResult<Appointment>(
                    false,
                    $"{vet.FullName} için seçilen tarih ve saat aralığında ({startTime:HH:mm} - {startTime.AddMinutes(service.DurationMinutes):HH:mm}) başka bir randevu bulunmaktadır."
                );
            }

            var appointment = new Appointment
            {
                PetId = pet.Id,
                VeterinarianId = vet.Id,
                ServiceId = service.Id,
                StartTime = newStartUtc,
                EndTime = newEndUtc,
                Status = AppointmentStatus.Beklemede,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
            };

            _context.Appointments.Add(appointment);
            await _context.SaveChangesAsync();

            return new ServiceResult<Appointment>(true, "Randevu 'Beklemede' durumunda başarıyla oluşturuldu.", appointment);
        }

        public async Task<ServiceResult<Appointment>> UpdateAppointmentStatusAsync(
            int appointmentId,
            AppointmentStatus newStatus,
            string? notes = null,
            string? requestingUserId = null,
            bool isStaff = false)
        {
            var appointment = await _context.Appointments
                .Include(a => a.Pet)
                .FirstOrDefaultAsync(a => a.Id == appointmentId);

            if (appointment == null)
                return new ServiceResult<Appointment>(false, "Randevu bulunamadı.");

            if (!isStaff)
            {
                if (appointment.Pet?.OwnerId != requestingUserId || newStatus != AppointmentStatus.IptalEdildi)
                {
                    return new ServiceResult<Appointment>(false, "Bu işlem için yetkiniz bulunmamaktadır.");
                }
            }

            appointment.Status = newStatus;
            if (!string.IsNullOrWhiteSpace(notes))
            {
                appointment.Notes = notes.Trim();
            }

            await _context.SaveChangesAsync();
            return new ServiceResult<Appointment>(true, "Randevu durumu güncellendi.", appointment);
        }
    }
}