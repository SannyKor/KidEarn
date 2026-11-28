using KidEarn.Domain.Entities;
using KidEarn.Domain.Enums;
using KidEarn.Domain.Helpers;
using KidEarn.Domain.Interfaces;
using KidEarn.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace KidEarn.Infrastructure.Services
{
    public class PayoutService : IPayoutService
    {
        private const int MaxPurposeLength = 200;

        private readonly KidEarnDbContext _context;
        private readonly IWeeklyPeriodService _weeklyPeriodService;

        public PayoutService(KidEarnDbContext context, IWeeklyPeriodService weeklyPeriodService)
        {
            _context = context;
            _weeklyPeriodService = weeklyPeriodService;
        }

        public async Task<(bool Success, string? ErrorMessage)> UpdateDailyPayoutLimitAsync(
            string childIdentityUserId, decimal? newLimit, CancellationToken cancellationToken = default)
        {
            var child = await _context.Children
                .FirstOrDefaultAsync(c => c.IdentityUserId == childIdentityUserId, cancellationToken);

            if (child == null)
                return (false, "Профіль дитини не знайдено.");

            var maxAllowed = child.GetCurrentDailyIncome();

            if (newLimit.HasValue)
            {
                var normalizedLimit = Math.Round(newLimit.Value, 2, MidpointRounding.AwayFromZero);

                if (normalizedLimit < 0)
                    return (false, "Сума кишенькових не може бути від'ємною.");

                if (normalizedLimit > maxAllowed)
                    return (false, $"Ліміт кишенькових не може перевищувати твій поточний денний дохід ({maxAllowed:F2} Nut).");

                child.CustomDailyPayoutLimit = normalizedLimit;
            }
            else
            {
                child.CustomDailyPayoutLimit = null;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return (true, null);
        }

        public async Task<(bool Success, string? ErrorMessage)> RequestDailyPocketPayoutAsync(
            string childIdentityUserId, CancellationToken cancellationToken = default)
        {
            var kyivToday = WeekHelper.GetCurrentKyivDate();
            if (WeekHelper.IsWeekend(kyivToday))
                return (false, "Щоденні кишенькові не видаються у вихідні дні.");

            var child = await _context.Children
                .FirstOrDefaultAsync(c => c.IdentityUserId == childIdentityUserId, cancellationToken);

            if (child == null)
                return (false, "Профіль дитини не знайдено.");

            var (kyivTodayStartUtc, kyivTomorrowStartUtc) = WeekHelper.GetKyivDayBoundsUtc(kyivToday);
            bool alreadyClaimedToday = await _context.PayoutRequests
                .AsNoTracking()
                .AnyAsync(p =>
                    p.ChildId == child.Id &&
                    p.Type == PayoutRequestType.DailyPocket &&
                    p.Status != PayoutRequestStatus.Rejected &&
                    p.RequestedAt >= kyivTodayStartUtc &&
                    p.RequestedAt < kyivTomorrowStartUtc,
                    cancellationToken);

            if (alreadyClaimedToday)
                return (false, "Ти вже отримав(ла) щоденні кишенькові за сьогодні.");

            await _weeklyPeriodService.SynchronizePeriodsAndAccrualsAsync(child, cancellationToken);

            decimal payoutAmount = child.GetEffectiveDailyPayoutLimit();
            if (payoutAmount <= 0)
                return (false, "Сума щоденних кишенькових становить 0 Nut.");

            decimal reservedInPending = await GetReservedPendingAmountAsync(child.Id, cancellationToken);
            decimal availableBalance = child.GetAvailableBalance(reservedInPending);
            if (availableBalance < payoutAmount)
                return (false, $"Недостатньо вільних коштів. Доступно: {availableBalance:F2} Nut.");

            // Щоденні кишенькові в межах дозволеного ліміту списуються одразу без очікування підтвердження
            child.NutBalance -= payoutAmount;

            var request = new PayoutRequest
            {
                ChildId = child.Id,
                Type = PayoutRequestType.DailyPocket,
                Amount = payoutAmount,
                Status = PayoutRequestStatus.Approved,
                Purpose = "Щоденні кишенькові витрати",
                RequestedAt = DateTime.UtcNow,
                ProcessedAt = DateTime.UtcNow
            };

            _context.PayoutRequests.Add(request);
            _context.WalletTransactions.Add(new WalletTransaction
            {
                ChildId = child.Id,
                Amount = -payoutAmount,
                BalanceAfter = child.NutBalance,
                Type = TransactionType.Payout,
                Description = $"Видача щоденних кишенькових ({payoutAmount:F2} Nut)"
            });

            await _context.SaveChangesAsync(cancellationToken);
            return (true, null);
        }

        public async Task<(bool Success, string? ErrorMessage)> CreateOneTimePayoutRequestAsync(
            string childIdentityUserId, decimal amount, string purpose, CancellationToken cancellationToken = default)
        {
            var normalizedAmount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
            if (normalizedAmount <= 0)
                return (false, "Сума запиту має бути більшою за 0.");

            if (string.IsNullOrWhiteSpace(purpose))
                return (false, "Обов'язково вкажи, на що плануєш витратити ці кошти.");

            var trimmedPurpose = purpose.Trim();
            if (trimmedPurpose.Length > MaxPurposeLength)
                return (false, $"Опис мети не може перевищувати {MaxPurposeLength} символів.");

            var child = await _context.Children
                .FirstOrDefaultAsync(c => c.IdentityUserId == childIdentityUserId, cancellationToken);

            if (child == null)
                return (false, "Профіль дитини не знайдено.");

            await _weeklyPeriodService.SynchronizePeriodsAndAccrualsAsync(child, cancellationToken);

            decimal reservedInPending = await GetReservedPendingAmountAsync(child.Id, cancellationToken);
            decimal availableBalance = child.GetAvailableBalance(reservedInPending);

            if (normalizedAmount > availableBalance)
                return (false, $"Недостатньо доступних коштів (враховуючи активні заявки). Доступно: {availableBalance:F2} Nut.");

            var request = new PayoutRequest
            {
                ChildId = child.Id,
                Type = PayoutRequestType.OneTimeGoal,
                Amount = normalizedAmount,
                Status = PayoutRequestStatus.Pending,
                Purpose = trimmedPurpose,
                RequestedAt = DateTime.UtcNow
            };

            _context.PayoutRequests.Add(request);
            await _context.SaveChangesAsync(cancellationToken);
            return (true, null);
        }

        private async Task<decimal> GetReservedPendingAmountAsync(int childId, CancellationToken cancellationToken)
        {
            return await _context.PayoutRequests
                .AsNoTracking()
                .Where(p => p.ChildId == childId && p.Status == PayoutRequestStatus.Pending)
                .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;
        }

        public async Task<(bool Success, string? ErrorMessage)> ApproveRequestAsync(
            int requestId, int parentFamilyId, CancellationToken cancellationToken = default)
        {
            // Захист від IDOR: перевіряємо, що заявка належить дитині з сім'ї поточного батька
            var request = await _context.PayoutRequests
                .Include(p => p.Child)
                .FirstOrDefaultAsync(p => p.Id == requestId && p.Child.FamilyId == parentFamilyId, cancellationToken);

            if (request == null)
                return (false, "Запит на виплату не знайдено у вашій сім'ї.");

            if (request.Status != PayoutRequestStatus.Pending)
                return (false, "Цей запит уже було опрацьовано раніше.");

            if (request.Child.NutBalance < request.Amount)
                return (false, $"На балансі дитини недостатньо коштів ({request.Child.NutBalance:F2} Nut) для підтвердження цієї виплати.");

            request.Status = PayoutRequestStatus.Approved;
            request.ProcessedAt = DateTime.UtcNow;
            request.Child.NutBalance -= request.Amount;

            _context.WalletTransactions.Add(new WalletTransaction
            {
                ChildId = request.ChildId,
                Amount = -request.Amount,
                BalanceAfter = request.Child.NutBalance,
                Type = TransactionType.Payout,
                Description = $"Виплата на мрію: «{request.Purpose}»"
            });

            await _context.SaveChangesAsync(cancellationToken);
            return (true, null);
        }

        public async Task<(bool Success, string? ErrorMessage)> RejectRequestAsync(
            int requestId, int parentFamilyId, string? reason, CancellationToken cancellationToken = default)
        {
            var request = await _context.PayoutRequests
                .Include(p => p.Child)
                .FirstOrDefaultAsync(p => p.Id == requestId && p.Child.FamilyId == parentFamilyId, cancellationToken);

            if (request == null)
                return (false, "Запит на виплату не знайдено у вашій сім'ї.");

            if (request.Status != PayoutRequestStatus.Pending)
                return (false, "Цей запит уже було опрацьовано раніше.");

            request.Status = PayoutRequestStatus.Rejected;
            request.RejectionReason = string.IsNullOrWhiteSpace(reason)
                ? "Відхилено батьками"
                : reason.Trim();
            request.ProcessedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            return (true, null);
        }
    }
}
