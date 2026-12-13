using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.Models;

namespace VetClinicSystem.Controllers
{
    [Authorize]
    public class PetsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        public PetsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var currentUserId = _userManager.GetUserId(User);
            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            var query = _context.Pets
                .Include(p => p.Owner)
                .Include(p => p.VaccineRecords)
                .AsQueryable();
            if (!isStaff)
            {
                query = query.Where(p => p.OwnerId == currentUserId);
            }
            var pets = await query.OrderBy(p => p.Name).ToListAsync();
            return View(pets);
        }
        
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var pet = await _context.Pets
                .Include(p => p.Owner)
                .Include(p=> p.VaccineRecords.OrderByDescending(v=>v.AdministeredDate))
                .FirstOrDefaultAsync(m => m.Id == id);

            if (pet == null) return NotFound();

            if (!CanAccessPet(pet)) return Forbid();

            return View(pet);

        }

        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Pet pet)
        {
            var currentUserId = _userManager.GetUserId(User);
            if (currentUserId == null) return Challenge();

            pet.OwnerId = currentUserId;
            ModelState.Remove(nameof(Pet.OwnerId));

            if (pet.BirthDate.HasValue)
            {
                pet.BirthDate = DateTime.SpecifyKind(pet.BirthDate.Value, DateTimeKind.Utc);
            }
            if (ModelState.IsValid)
            {
                _context.Add(pet);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Evcil hayvan kaydı oluşturuldu.";
                return RedirectToAction(nameof(Index));
            }
            return View(pet);
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if(id == null) return NotFound();

            var pet = await _context.Pets.FindAsync(id);
            if(pet == null) return NotFound();

            if (!CanAccessPet(pet)) return Forbid();

            return View(pet);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task <IActionResult> Edit(int id, Pet updatedPet)
        {
            if (id != updatedPet.Id) return NotFound();

            var existingPet = await _context.Pets.FindAsync(id);
            if(existingPet == null) return NotFound();

            if (!CanAccessPet(existingPet)) return Forbid();

            ModelState.Remove(nameof(Pet.OwnerId));

            if (ModelState.IsValid)
            {
                existingPet.Name = updatedPet.Name;
                existingPet.Species = updatedPet.Species;
                existingPet.Breed = updatedPet.Breed;
                existingPet.BirthDate = updatedPet.BirthDate.HasValue
                    ? DateTime.SpecifyKind(updatedPet.BirthDate.Value, DateTimeKind.Utc) 
                    : null;
                existingPet.Weight = updatedPet.Weight;
                existingPet.PhotoUrl = updatedPet.PhotoUrl;
                existingPet.PhotoUrl = updatedPet.PhotoUrl;

                await _context.SaveChangesAsync();
                TempData["Success"] = "Evcil hayvan bilgileri güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            return View(updatedPet);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var pet = await _context.Pets.FindAsync(id);
            if (pet != null)
            {
                if (!CanAccessPet(pet)) return Forbid();

                _context.Pets.Remove(pet);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Evcil hayvan kaydı silindi.";
            }
            return RedirectToAction(nameof(Index));
        }

        private bool CanAccessPet(Pet pet)
        {
            if(User.IsInRole("Admin")||User.IsInRole("Veteriner")) return true;
            return pet.OwnerId == _userManager.GetUserId(User);
        }
    }
}
