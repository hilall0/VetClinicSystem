using System.ComponentModel.DataAnnotations;
namespace VetClinicSystem.Models
{
    public class Pet
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Hayvan adı zorunludur.")]
        [Display(Name = "Adı")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tür zorunludur.")]
        [Display(Name = "Tür (Kedi, Köpek vb.)")]
        public string Species { get; set; } = string.Empty;

        [Display(Name = "Irk")]
        public string? Breed { get; set;  }

        [Display(Name = "Doğum Tarihi")]
        [DataType(DataType.Date)]
        public DateTime? BirthDate { get; set; }

        [Range(0.05, 500, ErrorMessage = "Geçerli bir kilo giriniz (kg).")]
        [Display(Name = "Kilo (kg)")]
        public double? Weight { get; set;  }

        [Display(Name="Fotoğraf URL (İsteğe Bağlı)")]
        public string? PhotoUrl { get; set; }

        [Required]
        public string OwnerId { get; set; } = string.Empty;
        public ApplicationUser? Owner { get; set; }

        public ICollection<VaccineRecord> VaccineRecords { get; set; } = new List<VaccineRecord>();
        public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    }
}
