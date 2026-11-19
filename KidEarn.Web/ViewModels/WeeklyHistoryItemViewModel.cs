namespace KidEarn.Web.ViewModels
{
    public class WeeklyHistoryItemViewModel
    {
        public DateOnly WeekStartDate { get; set; }
        public DateOnly WeekEndDate { get; set; }
        public int GradesCount { get; set; }
        public decimal EarnedMultiplier { get; set; }
        public decimal SnapshotDailyBaseAllowance { get; set; }

        public string PeriodLabel => $"{WeekStartDate:dd.MM} – {WeekEndDate:dd.MM.yyyy}";
        public decimal CalculatedDailyIncome => Math.Round(SnapshotDailyBaseAllowance * EarnedMultiplier, 2);
    }
}
