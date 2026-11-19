using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Domain.Entities
{
    public class WeeklySummary
    {
        public int Id { get; set; }

        public int ChildId { get; set; }
        public Child Child { get; set; } = null!;

        // Межі розрахункового тижня (Понеділок — Неділя)
        public DateOnly WeekStartDate { get; set; }
        public DateOnly WeekEndDate { get; set; }

        // Метрики успішності за цей тиждень
        public int GradesCount { get; set; }

        // Коефіцієнт, сформований за підсумками цього тижня (який діяв на наступному)
        public decimal EarnedMultiplier { get; set; }

        // Зафіксована базова ставка, що діяла на момент закриття тижня
        public decimal SnapshotDailyBaseAllowance { get; set; }

        public DateTime ClosedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
