using KidEarn.Domain.Entities;
using KidEarn.Domain.Enums;
using KidEarn.Domain.Helpers;
using KidEarn.Domain.Interfaces;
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
        private readonly IWeeklyPeriodService _weeklyPeriodService;

        // Впровадження залежності (Constructor Dependency Injection)
        public DashboardController(KidEarnDbContext context, UserManager<ApplicationUser> userManager, IWeeklyPeriodService weeklyPeriodService)
        {
            _context = context;
            _userManager = userManager;
            _weeklyPeriodService = weeklyPeriodService;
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

            // Завантажуємо профіль дитини з відстеженням (без AsNoTracking),
            // оскільки SynchronizePeriodsAndAccrualsAsync оновлює стан періодів і нарахувань
            var baseQuery = _context.Children
                .Include(c => c.DepositAccount);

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

                if (familyChildrenSwitcher.Count == 0)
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

            // Закриваємо завершені тижні у WeeklySummaries і синхронізуємо поточний період дитини
            await _weeklyPeriodService.SynchronizePeriodsAndAccrualsAsync(targetChild);

            // Завантажуємо останні 10 транзакцій по гаманцю (Read-Only)
            var recentTransactions = await _context.WalletTransactions
                .AsNoTracking()
                .Where(t => t.ChildId == targetChild.Id)
                .OrderByDescending(t => t.Timestamp)
                .ThenByDescending(t => t.Id)
                .Take(10)
                .Select(t => new WalletTransactionItemViewModel
                {
                    Amount = t.Amount,
                    BalanceAfter = t.BalanceAfter,
                    Description = t.Description,
                    CreatedAtUtc = t.Timestamp
                })
                .ToListAsync();

            // Архів розрахункових тижнів завантажуємо ТІЛЬКИ для батьків (Parent)
            var weeklyHistory = isParent
                ? await _context.WeeklySummaries
                    .AsNoTracking()
                    .Where(w => w.ChildId == targetChild.Id)
                    .OrderByDescending(w => w.WeekStartDate)
                    .Take(8)
                    .Select(w => new WeeklyHistoryItemViewModel
                    {
                        WeekStartDate = w.WeekStartDate,
                        WeekEndDate = w.WeekEndDate,
                        GradesCount = w.GradesCount,
                        EarnedMultiplier = w.EarnedMultiplier,
                        SnapshotDailyBaseAllowance = w.SnapshotDailyBaseAllowance
                    })
                    .ToListAsync()
                : new List<WeeklyHistoryItemViewModel>();

            // Завантажуємо оцінки окремим Read-Only запитом із проекцією (без N+1)
            var recentGrades = await _context.Grades
                .AsNoTracking()
                .Where(g => g.ChildId == targetChild.Id)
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
                .ToListAsync();

            // Завантажуємо активні (Pending) заявки на виплату (Read-Only)
            var pendingPayoutRequests = await _context.PayoutRequests
                .AsNoTracking()
                .Where(p => p.ChildId == targetChild.Id && p.Status == PayoutRequestStatus.Pending)
                .OrderByDescending(p => p.RequestedAt)
                .ThenByDescending(p => p.Id)
                .Select(p => new PendingPayoutRequestItemViewModel
                {
                    Id = p.Id,
                    Type = p.Type,
                    Amount = p.Amount,
                    Purpose = p.Purpose,
                    RequestedAtUtc = p.RequestedAt
                })
                .ToListAsync();

            var kyivToday = WeekHelper.GetCurrentKyivDate();
            var (kyivTodayStartUtc, kyivTomorrowStartUtc) = WeekHelper.GetKyivDayBoundsUtc(kyivToday);
            bool isWeekend = WeekHelper.IsWeekend(kyivToday);

            bool hasClaimedDailyPocketToday = await _context.PayoutRequests
                .AsNoTracking()
                .AnyAsync(p =>
                    p.ChildId == targetChild.Id &&
                    p.Type == PayoutRequestType.DailyPocket &&
                    p.Status != PayoutRequestStatus.Rejected &&
                    p.RequestedAt >= kyivTodayStartUtc &&
                    p.RequestedAt < kyivTomorrowStartUtc);

            decimal reservedInPending = pendingPayoutRequests.Sum(p => p.Amount);
            decimal availableBalance = targetChild.GetAvailableBalance(reservedInPending);

            // Мапінг доменної моделі на ViewModel
            var viewModel = new DashboardViewModel
            {
                ChildId = targetChild.Id,
                ChildName = $"{targetChild.FirstName} {targetChild.LastName}".Trim(),
                IsParent = isParent,
                FamilyChildren = familyChildrenSwitcher,
                NutBalance = targetChild.NutBalance,
                ReservedInPending = reservedInPending,
                AvailableBalance = availableBalance,
                DepositBalance = targetChild.DepositAccount?.Balance ?? 0.00m,
                DepositInterestRate = (targetChild.DepositAccount?.InterestRate ?? 0.00m) * 100,
                DailyBaseAllowance = targetChild.DailyBaseAllowance,
                CurrentMultiplier = targetChild.CurrentWeeklyMultiplier,
                NextWeekProjectedMultiplier = targetChild.NextWeekProjectedMultiplier,
                CustomDailyPayoutLimit = targetChild.CustomDailyPayoutLimit,
                EffectiveDailyPayoutLimit = targetChild.GetEffectiveDailyPayoutLimit(),
                IsWeekend = isWeekend,
                HasClaimedDailyPocketToday = hasClaimedDailyPocketToday,
                RecentTransactions = recentTransactions,
                WeeklyHistory = weeklyHistory,
                RecentGrades = recentGrades,
                PendingPayoutRequests = pendingPayoutRequests
            };

            return View(viewModel);
        }
    }
}
