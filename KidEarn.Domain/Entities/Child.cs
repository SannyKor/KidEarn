using KidEarn.Domain.Enums;
using KidEarn.Domain.Helpers;
using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Domain.Entities
{
    public class Child
    {
        public int Id { get; set; }

        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;

        public decimal DailyBaseAllowance { get; set; }

        // Понеділок поточного розрахункового тижня
        public DateOnly CurrentPeriodStartDate { get; set; } =
            WeekHelper.GetMondayOfWeek(DateOnly.FromDateTime(DateTime.UtcNow));

        // Прогнозний множник на НАСТУПНИЙ тиждень (змінюється від нових оцінок цього тижня)
        public decimal NextWeekProjectedMultiplier { get; set; } = 1.00m;

        // Поточний коефіцієнт на цей тиждень (за замовчуванням 1.00m)
        // Розраховується автоматично на основі успішності за попередній тиждень
        public decimal CurrentWeeklyMultiplier { get; set; } = 1.00m;

        public decimal NutBalance { get; set; } = 0.00m;

        // Прив'язка до сім'ї (Multi-Tenant ID)
        public int FamilyId { get; set; }
        public Family Family { get; set; } = null!;

        // Власний Identity логін для входу
        public string? IdentityUserId { get; set; }

        public DepositAccount? DepositAccount { get; set; }

        // Дата останнього нарахованого щоденного бонусу (за замовчуванням — вчора, щоб перший день стартував з сьогодні)
        public DateOnly LastDailyAccrualDate { get; set; } =
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

        // Встановлений дитиною ліміт щоденних кишенькових (null = за замовчуванням дорівнює поточному денному доходу)
        public decimal? CustomDailyPayoutLimit { get; set; }

        public decimal GetCurrentDailyIncome() =>
            Math.Round(DailyBaseAllowance * CurrentWeeklyMultiplier, 2, MidpointRounding.AwayFromZero);

        public decimal GetAvailableBalance(decimal reservedInPending) =>
            Math.Round(NutBalance - Math.Max(0m, reservedInPending), 2, MidpointRounding.AwayFromZero);

        public decimal GetAvailableBalance() =>
            GetAvailableBalance(
                PayoutRequests
                    .Where(p => p.Status == PayoutRequestStatus.Pending)
                    .Sum(p => p.Amount));

        public decimal GetEffectiveDailyPayoutLimit()
        {
            var currentIncome = GetCurrentDailyIncome();
            if (!CustomDailyPayoutLimit.HasValue)
                return currentIncome;

            // Захист на рівні домену: ліміт не може перевищувати поточний денний дохід
            return Math.Min(Math.Max(0m, CustomDailyPayoutLimit.Value), currentIncome);
        }

        public ICollection<WalletTransaction> WalletTransactions { get; set; } = new List<WalletTransaction>();
        public ICollection<Grade> Grades { get; set; } = new List<Grade>();
        public ICollection<ExtraTask> Tasks { get; set; } = new List<ExtraTask>();
        public ICollection<PayoutRequest> PayoutRequests { get; set; } = new List<PayoutRequest>();
        public ICollection<WeeklySummary> WeeklySummaries { get; set; } = new List<WeeklySummary>();
    }
}
