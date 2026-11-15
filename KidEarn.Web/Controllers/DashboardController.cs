using KidEarn.Domain.Entities;
using KidEarn.Infrastructure.Data;
using KidEarn.Infrastructure.Data.Identity;
using KidEarn.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KidEarn.Web.Controllers
{
    [Authorize] // Забороняє доступ неавторизованим користувачам
    public class DashboardController : Controller
    {
        private readonly KidEarnDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        // Впровадження залежності (Constructor Dependency Injection)
        public DashboardController(KidEarnDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? id)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return Challenge();
            }

            Child? targetChild = null;
            var familyChildrenSwitcher = new List<ChildSwitcherItem>();
            bool isParent = User.IsInRole("Parent");

            // Базовий IQueryable запит із Eager Loading та AsNoTracking
            var baseQuery = _context.Children
                .AsNoTracking()
                .Include(c => c.DepositAccount)
                .Include(c => c.Grades)
                    .ThenInclude(g => g.Subject);

            if (isParent)
            {
                if (currentUser.FamilyId == null)
                {
                    return Forbid();
                }

                var familyId = currentUser.FamilyId.Value;

                // Завантажуємо список усіх дітей цієї сім'ї для навігаційного перемикача
                familyChildrenSwitcher = await _context.Children
                    .AsNoTracking()
                    .Where(c => c.FamilyId == familyId)
                    .OrderBy(c => c.Id)
                    .Select(c => new ChildSwitcherItem
                    {
                        Id = c.Id,
                        FirstName = c.FirstName
                    })
                    .ToListAsync();

                if (!familyChildrenSwitcher.Any())
                {
                    TempData["ErrorMessage"] = "У вашій сім'ї ще немає доданих дітей. Створіть перший профіль дитини.";
                    return RedirectToAction("CreateChild", "Family");
                }

                // Шукаємо конкретну дитину суворо в межах поточної сім'ї (захист від IDOR)
                var targetChildId = id ?? familyChildrenSwitcher.First().Id;
                targetChild = await baseQuery
                    .FirstOrDefaultAsync(c => c.Id == targetChildId && c.FamilyId == familyId);

                if (targetChild == null)
                {
                    return NotFound("Профіль дитини не знайдено у вашій сім'ї.");
                }
            }
            else if (User.IsInRole("Child"))
            {
                // Дитина може бачити ТІЛЬКИ свій профіль, ігноруючи будь-який id з URL
                targetChild = await baseQuery
                    .FirstOrDefaultAsync(c => c.IdentityUserId == currentUser.Id);

                if (targetChild == null)
                {
                    return NotFound("Ваш профіль дитини ще не налаштовано батьками.");
                }
            }
            else
            {
                return Forbid();
            }

            // Мапінг доменної моделі на ViewModel
            var viewModel = new DashboardViewModel
            {
                ChildId = targetChild.Id,
                ChildName = $"{targetChild.FirstName} {targetChild.LastName}".Trim(),
                IsParent = isParent,
                FamilyChildren = familyChildrenSwitcher,
                NutBalance = targetChild.NutBalance,
                DepositBalance = targetChild.DepositAccount?.Balance ?? 0.00m,
                DepositInterestRate = (targetChild.DepositAccount?.InterestRate ?? 0.00m) * 100,
                DailyBaseAllowance = targetChild.DailyBaseAllowance,
                CurrentMultiplier = targetChild.CurrentWeeklyMultiplier,
                RecentGrades = targetChild.Grades
                    .OrderByDescending(g => g.DateReceived)
                    .ThenByDescending(g => g.Id)
                    .Select(g => new GradeItemViewModel
                    {
                        Id = g.Id,
                        SubjectName = g.Subject.Name,
                        Value = g.Value,
                        DateReceived = g.DateReceived,
                        ParentComment = g.Comment,
                        ChildComment = g.ChildComment
                    })
                    .ToList()
            };

            return View(viewModel);
        }
    }
}
