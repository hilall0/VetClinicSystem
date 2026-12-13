using VetClinicSystem.Models;

namespace VetClinicSystem.ApplicationServices
{
    public record ServiceResult<T>(bool Success, string Message, T? Data = default);

    public record AvailableSlotDto(
        int VeterinarianId,
        string VeterinarianName,
        string Specialty,
        DateTime StartTime,
        DateTime EndTime
    );

    public record PetVaccineSummaryDto(
        int PetId,
        string PetName,
        string Species,
        List<VaccineRecord> PastVaccines,
        List<VaccineRecord> UpcomingVaccines
    );
    public interface IClinicService
    {
        Task<List<AvailableSlotDto>> GetAvailableSlotsAsync(int serviceId, DateTime date);
        Task<PetVaccineSummaryDto?> GetVaccineScheduleAsync(string petName, string? userId = null, bool isStaff = false);
        Task<ServiceResult<Appointment>> CreateAppointmentAsync(
            int petId,
            int veterinarianId,
            int serviceId,
            DateTime startTime,
            string? requestingUserId = null,
            bool isStaff = false,
            string? notes = null);
        Task<ServiceResult<Appointment>> UpdateAppointmentStatusAsync(
             int appointmentId,
             AppointmentStatus newStatus,
             string? notes = null,
             string? requestingUserId = null,
             bool isStaff = false);
        
    }
}
