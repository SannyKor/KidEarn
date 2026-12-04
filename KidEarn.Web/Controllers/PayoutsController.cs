using KidEarn.Domain.Interfaces;
using KidEarn.Infrastructure.Data.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace KidEarn.Web.Controllers
{
    [Authorize]
    public class PayoutsController : Controller
    {
        private const int MaxRejectionReasonLength = 250;

        private readonly IPayoutService _payoutService;
        private readonly UserManager<ApplicationUser> _userManager;

        public PayoutsController(IPayoutService payoutService, UserManager<ApplicationUser> userManager)
        {
            _payoutService = payoutService;
            _userManager = userManager;
        }

        [HttpPost]
        [Authorize(Roles = "Child")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestDailyPocket(CancellationToken cancellationToken)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return Challenge();
            }

            var (success, errorMessage) = await _payoutService.RequestDailyPocketPayoutAsync(
                currentUser.Id, cancellationToken);

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Щоденні кишенькові успішно виплачено!"
                : errorMessage;

            return RedirectToAction("Index", "Dashboard");
        }

        [HttpPost]
        [Authorize(Roles = "Child")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateOneTimeGoal(
            decimal amount, string purpose, CancellationToken cancellationToken)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return Challenge();
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Перевірте коректність суми та опису мети.";
                return RedirectToAction("Index", "Dashboard");
            }

            var (success, errorMessage) = await _payoutService.CreateOneTimePayoutRequestAsync(
                currentUser.Id, amount, purpose, cancellationToken);

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Заявку на разову виплату надіслано батькам на розгляд."
                : errorMessage;

            return RedirectToAction("Index", "Dashboard");
        }

        [HttpPost]
        [Authorize(Roles = "Child")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDailyLimit(
            decimal? newLimit, CancellationToken cancellationToken)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return Challenge();
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Вказано некоректне значення денного ліміту.";
                return RedirectToAction("Index", "Dashboard");
            }

            var (success, errorMessage) = await _payoutService.UpdateDailyPayoutLimitAsync(
                currentUser.Id, newLimit, cancellationToken);

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? (newLimit.HasValue
                    ? "Денний ліміт кишенькових оновлено."
                    : "Встановлено стандартний денний ліміт (повний денний дохід).")
                : errorMessage;

            return RedirectToAction("Index", "Dashboard");
        }

        [HttpPost]
        [Authorize(Roles = "Parent")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int requestId, int? childId, CancellationToken cancellationToken)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser?.FamilyId == null)
            {
                return Forbid();
            }

            var (success, errorMessage) = await _payoutService.ApproveRequestAsync(
                requestId, currentUser.FamilyId.Value, cancellationToken);

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Заявку на виплату схвалено, кошти списано з балансу."
                : errorMessage;

            return RedirectToAction("Index", "Dashboard", new { id = childId });
        }

        [HttpPost]
        [Authorize(Roles = "Parent")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(
            int requestId, int? childId, string? reason, CancellationToken cancellationToken)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser?.FamilyId == null)
            {
                return Forbid();
            }

            if (reason != null && reason.Trim().Length > MaxRejectionReasonLength)
            {
                TempData["ErrorMessage"] = $"Причина відхилення не може перевищувати {MaxRejectionReasonLength} символів.";
                return RedirectToAction("Index", "Dashboard", new { id = childId });
            }

            var (success, errorMessage) = await _payoutService.RejectRequestAsync(
                requestId, currentUser.FamilyId.Value, reason, cancellationToken);

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Заявку на виплату відхилено."
                : errorMessage;

            return RedirectToAction("Index", "Dashboard", new { id = childId });
        }
    }
}

