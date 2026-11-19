using KidEarn.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Domain.Interfaces
{
    public interface IWeeklyPeriodService
    {
        /// <summary>
        /// Перевіряє, чи настав новий тиждень. Якщо попередній тиждень (або кілька тижнів) завершилися,
        /// формує записи WeeklySummary, оновлює множники дитини та перераховує прогноз поточного тижня.
        /// </summary>
        Task SynchronizePeriodsAndAccrualsAsync(Child child, CancellationToken cancellationToken = default);

        /// <summary>
        /// Перераховує закритий тиждень при додаванні оцінки заднім числом і коригує баланс Nut.
        /// </summary>
        Task RecalculateClosedWeekAsync(Child child, Grade retroactiveGrade, CancellationToken cancellationToken = default);
    }
}
