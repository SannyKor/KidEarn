using KidEarn.Domain.Enums;
using KidEarn.Domain.Helpers;

namespace KidEarn.Web.ViewModels
{
    public class PendingPayoutRequestItemViewModel
    {
        public int Id { get; set; }
        public PayoutRequestType Type { get; set; }
        public decimal Amount { get; set; }
        public string Purpose { get; set; } = string.Empty;
        public DateTime RequestedAtUtc { get; set; }

        public DateTime RequestedAtKyiv => WeekHelper.ConvertUtcToKyivTime(RequestedAtUtc);
        public string TypeLabel => Type == PayoutRequestType.DailyPocket
            ? "Щоденні кишенькові"
            : "Разова мета";
    }
}

