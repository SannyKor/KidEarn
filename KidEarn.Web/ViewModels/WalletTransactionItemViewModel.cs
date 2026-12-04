using KidEarn.Domain.Helpers;

namespace KidEarn.Web.ViewModels
{
    public class WalletTransactionItemViewModel
    {
        public decimal Amount { get; set; }
        public decimal BalanceAfter { get; set; }
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAtUtc { get; set; }

        public DateTime CreatedAtKyiv => WeekHelper.ConvertUtcToKyivTime(CreatedAtUtc);
        public bool IsPositive => Amount >= 0;
        public string FormattedAmount => IsPositive ? $"+{Amount:F2} Nut" : $"{Amount:F2} Nut";
    }
}
