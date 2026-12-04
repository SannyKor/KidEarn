using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Domain.Helpers
{
    public static class WeekHelper
    {
        private static readonly TimeZoneInfo KyivTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time");

        /// <summary>
        /// Повертає поточну дату за київським часом (FLE Standard Time).
        /// </summary>
        public static DateOnly GetCurrentKyivDate() => GetKyivDate(DateTime.UtcNow);

        /// <summary>
        /// Конвертує UTC-час у київський час (FLE Standard Time).
        /// </summary>
        public static DateTime ConvertUtcToKyivTime(DateTime utcDateTime)
        {
            var normalizedUtc = utcDateTime.Kind == DateTimeKind.Utc
                ? utcDateTime
                : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);

            return TimeZoneInfo.ConvertTimeFromUtc(normalizedUtc, KyivTimeZone);
        }

        /// <summary>
        /// Конвертує UTC-час у дату за київським часом (FLE Standard Time).
        /// </summary>
        public static DateOnly GetKyivDate(DateTime utcDateTime)
            => DateOnly.FromDateTime(ConvertUtcToKyivTime(utcDateTime));

        /// <summary>
        /// Повертає напіввідкритий UTC-інтервал [StartUtc, EndUtc) для вказаної київської доби.
        /// </summary>
        public static (DateTime StartUtc, DateTime EndUtc) GetKyivDayBoundsUtc(DateOnly kyivDate)
        {
            var startLocal = kyivDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            var endLocal = kyivDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

            return (
                TimeZoneInfo.ConvertTimeToUtc(startLocal, KyivTimeZone),
                TimeZoneInfo.ConvertTimeToUtc(endLocal, KyivTimeZone));
        }

        /// <summary>
        /// Повертає напіввідкритий UTC-інтервал [StartUtc, EndUtc) для поточної київської доби.
        /// </summary>
        public static (DateTime StartUtc, DateTime EndUtc) GetCurrentKyivDayBoundsUtc()
            => GetKyivDayBoundsUtc(GetCurrentKyivDate());

        /// <summary>
        /// Повертає дату понеділка для тижня, до якого належить вказана дата.
        /// </summary>
        public static DateOnly GetMondayOfWeek(DateOnly date)
        {
            // DayOfWeek: Sunday = 0, Monday = 1, ..., Saturday = 6
            int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
            return date.AddDays(-diff);
        }

        /// <summary>
        /// Повертає дату неділі для тижня, що починається у вказаний понеділок.
        /// </summary>
        public static DateOnly GetSundayOfWeek(DateOnly monday)
        {
            return monday.AddDays(6);
        }

        /// <summary>
        /// Визначає, чи є дата вихідним днем.
        /// </summary>
        public static bool IsWeekend(DateOnly date)
        {
            return date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        }
    }
}
