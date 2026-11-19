using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Domain.Helpers
{
    public static class WeekHelper
    {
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
