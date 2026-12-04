using System.Globalization;

namespace KidEarn.Web.ViewModels
{
    public class DashboardViewModel
    {
        public int ChildId { get; set; }
        public string ChildName { get; set; } = string.Empty;

        // Контекст поточного користувача (батько чи дитина)
        public bool IsParent { get; set; }

        // Список усіх дітей сім'ї для перемикача (заповнюється тільки для Parent)
        public List<ChildSwitcherItem> FamilyChildren { get; set; } = new();

        // Фінансові показники
        public decimal NutBalance { get; set; }
        public decimal ReservedInPending { get; set; }
        public decimal AvailableBalance { get; set; }
        public decimal DepositBalance { get; set; }
        public decimal DepositInterestRate { get; set; }

        // Показники ставки та денних виплат
        public decimal DailyBaseAllowance { get; set; }
        public decimal CurrentMultiplier { get; set; }
        public decimal NextWeekProjectedMultiplier { get; set; }
        public decimal? CustomDailyPayoutLimit { get; set; }
        public decimal EffectiveDailyPayoutLimit { get; set; }
        public bool IsWeekend { get; set; }
        public bool HasClaimedDailyPocketToday { get; set; }

        // Фактичний щоденний дохід цього тижня
        public decimal CurrentDailyAllowance =>
            Math.Round(DailyBaseAllowance * CurrentMultiplier, 2, MidpointRounding.AwayFromZero);

        // Формула: Базова ставка * Множник
        public decimal NextWeekExpectedDailyAllowance =>
            Math.Round(DailyBaseAllowance * NextWeekProjectedMultiplier, 2, MidpointRounding.AwayFromZero);

        // Різниця між прогнозом і поточним доходом (для візуальної індикації)
        public decimal AllowanceDifference => NextWeekExpectedDailyAllowance - CurrentDailyAllowance;

        // Відформатований рядок для UI з доменною валютою
        public string FormattedCurrentDailyAllowance =>
            $"{CurrentDailyAllowance.ToString("F2", CultureInfo.InvariantCulture)} Nut";

        public string FormattedCurrentMultiplier =>
            $"x{CurrentMultiplier.ToString("F2", CultureInfo.InvariantCulture)}";

        public string FormattedNextWeekAllowance =>
            $"{NextWeekExpectedDailyAllowance.ToString("F2", CultureInfo.InvariantCulture)} Nut";

        public string FormattedNextWeekMultiplier =>
            $"x{NextWeekProjectedMultiplier.ToString("F2", CultureInfo.InvariantCulture)}";

        // Розрахований денний дохід (база для виплати)
        public decimal EffectiveDailyAllowance =>
            Math.Round(DailyBaseAllowance * CurrentMultiplier, 2, MidpointRounding.AwayFromZero);

        public bool CanClaimDailyPocket =>
            !IsWeekend &&
            !HasClaimedDailyPocketToday &&
            EffectiveDailyPayoutLimit > 0 &&
            AvailableBalance >= EffectiveDailyPayoutLimit;

        public string? DailyPocketDisabledReason
        {
            get
            {
                if (IsWeekend)
                    return "Щоденні кишенькові недоступні у вихідні дні (субота та неділя).";

                if (HasClaimedDailyPocketToday)
                    return "Ти вже отримав(ла) щоденні кишенькові за сьогодні.";

                if (EffectiveDailyPayoutLimit <= 0)
                    return "Поточна сума щоденних кишенькових становить 0.00 Nut.";

                if (AvailableBalance < EffectiveDailyPayoutLimit)
                    return $"Недостатньо вільних коштів ({AvailableBalance:F2} Nut) для щоденної виплати.";

                return null;
            }
        }

        // Оцінки за поточний період для відображення у віджеті
        public List<GradeItemViewModel> RecentGrades { get; set; } = new();

        public List<WeeklyHistoryItemViewModel> WeeklyHistory { get; set; } = new();
        public List<WalletTransactionItemViewModel> RecentTransactions { get; set; } = new();
        public List<PendingPayoutRequestItemViewModel> PendingPayoutRequests { get; set; } = new();
    }
}
