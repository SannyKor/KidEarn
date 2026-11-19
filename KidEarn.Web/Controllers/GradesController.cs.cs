using KidEarn.Domain.Entities;
using KidEarn.Domain.Interfaces;
using KidEarn.Infrastructure.Data;
using KidEarn.Infrastructure.Data.Identity;
using KidEarn.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace KidEarn.Web.Controllers
{
    [Authorize] // Доступ лише для батьків
    public class GradesController : Controller
    {
        private readonly KidEarnDbContext _context;
        private readonly IAllowanceCalculationService _calculationService;
        private readonly IWeeklyPeriodService _weeklyPeriodService;
        private readonly UserManager<ApplicationUser> _userManager;

        public GradesController(
            KidEarnDbContext context,
            IAllowanceCalculationService calculationService,
            IWeeklyPeriodService weeklyPeriodService,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _calculationService = calculationService;
            _weeklyPeriodService = weeklyPeriodService;
            _userManager = userManager;
        }

        [HttpGet]
        [Authorize(Roles = "Parent")]
        public async Task<IActionResult> Create(int? childId)
        {
            var carrentUser = await _userManager.GetUserAsync(User);
            if (carrentUser?.FamilyId == null) return Forbid();

            var familyId = carrentUser.FamilyId.Value;

            // Перевіряємо, що дитина належить до сім'ї поточного батька
            var targetChildId = childId.HasValue
                ? await _context.Children
                    .AsNoTracking()
                    .Where(c => c.Id == childId.Value && c.FamilyId == familyId)
                    .Select(c => c.Id)
                    .FirstOrDefaultAsync()
                : await _context.Children
                    .AsNoTracking()
                    .Where(c => c.FamilyId == familyId)
                    .Select(c => c.Id)
                    .FirstOrDefaultAsync();
            
            if (targetChildId == 0)
            {
                return NotFound("Не знайдено жодного профілю дитини.");
            }

            var viewModel = new CreateGradeViewModel
            {
                ChildId = targetChildId,
                AvailableSubjects = await GetSubjectsSelectListAsync()
            };

            return View(viewModel);
        }

        [HttpPost]
        [Authorize(Roles = "Parent")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateGradeViewModel model)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser?.FamilyId == null)
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                // Повторно наповнюємо список перед поверненням форми з помилками
                model.AvailableSubjects = await GetSubjectsSelectListAsync();
                return View(model);
            }

            var familyId = currentUser.FamilyId.Value;

            // Захист від IDOR: завантажуємо дитину ТІЛЬКИ якщо вона належить до сім'ї поточного батька
            var child = await _context.Children
                .Include(c => c.Grades)
                    .ThenInclude(g => g.Subject)
                .FirstOrDefaultAsync(c => c.Id == model.ChildId && c.FamilyId == familyId);

            if (child == null)
            {
                return NotFound("Профіль дитини не знайдено у вашій сім'ї.");
            }

            // Перевіряємо існування предмета та завантажуємо його (потрібно для розрахунку ваги)
            var subject = await _context.Subjects
                .FirstOrDefaultAsync(s => s.Id == model.SubjectId!.Value);

            if (subject == null)
            {
                ModelState.AddModelError(nameof(model.SubjectId), "Обраний предмет не існує.");
                model.AvailableSubjects = await GetSubjectsSelectListAsync();
                return View(model);
            }

            // Актуалізуємо період дитини перед записом оцінки (закриє минулі тижні при настанні понеділка)
            await _weeklyPeriodService.SynchronizePeriodsAndAccrualsAsync(child);

            var grade = new Grade
            {
                ChildId = child.Id,
                SubjectId = subject.Id,
                Subject = subject,
                Value = model.Value!.Value,
                DateReceived = model.DateReceived,
                Comment = model.Comment?.Trim()
            };

            _context.Grades.Add(grade);
            child.Grades.Add(grade);

            // Перераховуємо прогнозний множник СТРОГО за оцінками поточного розрахункового тижня
            var currentWeekGrades = child.Grades
                .Where(g => g.DateReceived >= child.CurrentPeriodStartDate)
                .ToList();
            // Перераховуємо очікуваний коефіцієнт
            child.NextWeekProjectedMultiplier = _calculationService.CalculateWeeklyMultiplier(currentWeekGrades);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Оцінку {grade.Value} успішно збережено! Коефіцієнт оновлено.";
            return RedirectToAction("Index", "Dashboard", new { id = child.Id });
        }

        [HttpGet]
        [Authorize(Roles = "Child")]
        public async Task<IActionResult> EditChildComment(int id)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return Challenge();
            }

            // Захист від IDOR: шукаємо оцінку тільки серед тих, що належать поточній дитині
            var grade = await _context.Grades
                .AsNoTracking()
                .Include(g => g.Subject)
                .Include(g => g.Child)
                .FirstOrDefaultAsync(g => g.Id == id && g.Child.IdentityUserId == currentUser.Id);

            if (grade == null)
            {
                return NotFound("Оцінку не знайдено або у вас немає прав для її коментування.");
            }

            var viewModel = new EditChildCommentViewModel
            {
                GradeId = grade.Id,
                SubjectName = grade.Subject.Name,
                GradeValue = grade.Value,
                DateReceived = grade.DateReceived,
                ParentComment = grade.Comment,
                ChildComment = grade.ChildComment
            };

            return View(viewModel);
        }

        [HttpPost]
        [Authorize(Roles = "Child")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditChildComment(EditChildCommentViewModel model)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return Challenge();
            }

            // Повторно завантажуємо оцінку з перевіркою власника (без AsNoTracking, бо будемо змінювати)
            var grade = await _context.Grades
                .Include(g => g.Subject)
                .Include(g => g.Child)
                .FirstOrDefaultAsync(g => g.Id == model.GradeId && g.Child.IdentityUserId == currentUser.Id);

            if (grade == null)
            {
                return NotFound("Оцінку не знайдено або доступ заборонено.");
            }

            if (!ModelState.IsValid)
            {
                // Відновлюємо контекстні поля перед повторним рендерингом форми з помилкою валідації
                model.SubjectName = grade.Subject.Name;
                model.GradeValue = grade.Value;
                model.DateReceived = grade.DateReceived;
                model.ParentComment = grade.Comment;
                return View(model);
            }

            // Оновлюємо виключно коментар дитини (захист від Overposting)
            grade.ChildComment = string.IsNullOrWhiteSpace(model.ChildComment)
                ? null
                : model.ChildComment.Trim();

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Твій коментар до оцінки з предмета «{grade.Subject.Name}» збережено!";
            return RedirectToAction("Index", "Dashboard");
        }

        private async Task<IEnumerable<SelectListItem>> GetSubjectsSelectListAsync()
        {
            return await _context.Subjects
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .Select(s => new SelectListItem
                {
                    Value = s.Id.ToString(),
                    Text = $"{s.Name} (вага: x{s.Weight})"
                })
                .ToListAsync();
        }
    }
}
