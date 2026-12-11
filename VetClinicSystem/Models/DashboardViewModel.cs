namespace VetClinicSystem.Models
{
    public class DashboardViewModel
    {
        public bool IsAuthenticated {  get; set; }
        public bool IsStaff { get; set; }
        public string FullName { get; set; } = string.Empty;

        public int TotalPets {  get; set; }
        public int UpcomingAppointmentsCount { get; set; }
        public int PendingAppointmentsCount { get; set; }
        public int TotalVeterinarians {  get; set; }

        public List<Appointment> UpcomingAppointments { get; set; } = new();
        public List<VaccineRecord> UpcomingVaccines { get; set; } = new();
        public List<Service> ClinicServices { get; set; } = new();
    }
}
