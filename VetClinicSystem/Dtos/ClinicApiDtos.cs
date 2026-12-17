using VetClinicSystem.Models;

namespace VetClinicSystem.Dtos
{
    public record PetDto(
        int Id,
        string Name,
        string Species,
        string? Breed,
        double? Weight,
        string? PhotoUrl,
        DateTime? BirthDate,
        string? OwnerName,
        int VaccineCount
    );

    public record AppointmentDto(
        int Id,
        DateTime StartTime,
        DateTime EndTime,
        string Status,
        string? Notes,
        int PetId,
        string PetName,
        string PetSpecies,
        int VeterinarianId,
        string VeterinarianName,
        int ServiceId,
        string ServiceName,
        decimal ServicePrice
    );

    public record CreateAppointmentApiRequest(
        int PetId,
        int VeterinarianId,
        int ServiceId,
        DateTime StartTime,
        string? Notes
    );

    public record UpdateAppointmentStatusApiRequest(
        AppointmentStatus Status,
        string? Notes
    );

    public class ServiceRevenueReportDto
    {
        public int ServiceId { get; set; }
        public string ServiceName { get; set; } = string.Empty;
        public int AppointmentCount { get; set; }
        public decimal TotalRevenue { get; set; }
    }
}