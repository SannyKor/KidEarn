using KidEarn.Domain.Entities;
using KidEarn.Domain.Enums;
using KidEarn.Domain.Helpers;
using KidEarn.Domain.Interfaces;
using KidEarn.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Infrastructure.Services
{
    public class WeeklyPeriodService : IWeeklyPeriodService
    {
        private readonly KidEarnDbContext _context;
        private readonly IAllowanceCalculationService _calculationService;

        public WeeklyPeriodService(
            KidEarnDbContext context,
            IAllowanceCalculationService calculationService)
        {
            _context = context;
            _calculationService = calculationService;
        }

        public async Task SynchronizePeriodsAndAccrualsAsync(Child child, CancellationToken cancellationToken = default)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var actualMonday = WeekHelper.GetMondayOfWeek(today);
            var newlyClosedSummaries = new List<WeeklySummary>();

            // Якщо поточний період дитини вже актуальний — нічого закривати не потрібно
            if (child.CurrentPeriodStartDate < actualMonday)
            {
                // Завантажуємо всі оцінки починаючи з першого незакритого тижня, щоб не робити запити в циклі (N+1)
                var gradesSincePeriodStart = await _context.Grades
                    .AsNoTracking()
                    .Include(g => g.Subject)
                    .Where(g => g.ChildId == child.Id && g.DateReceived >= child.CurrentPeriodStartDate)
                    .ToListAsync(cancellationToken);

                // Завантажуємо вже існуючі дати закритих тижнів для ідемпотентності (захист від дублів)
                var existingClosedMondays = await _context.WeeklySummaries
                    .AsNoTracking()
                    .Where(w => w.ChildId == child.Id && w.WeekStartDate >= child.CurrentPeriodStartDate)
                    .Select(w => w.WeekStartDate)
                    .ToHashSetAsync(cancellationToken);

                decimal lastClosedWeekMultiplier = child.CurrentWeeklyMultiplier;
                var periodCursor = child.CurrentPeriodStartDate;

                // Потижнево закриваємо всі минулі періоди до поточного понеділка
                while (periodCursor < actualMonday)
                {
                    var periodSunday = WeekHelper.GetSundayOfWeek(periodCursor);

                    var weekGrades = gradesSincePeriodStart
                        .Where(g => g.DateReceived >= periodCursor && g.DateReceived <= periodSunday)
                        .ToList();

                    var earnedMultiplier = _calculationService.CalculateWeeklyMultiplier(weekGrades);
                    

                    if (!existingClosedMondays.Contains(periodCursor))
                    {
                        var summary = new WeeklySummary
                        {
                            ChildId = child.Id,
                            WeekStartDate = periodCursor,
                            WeekEndDate = periodSunday,
                            GradesCount = weekGrades.Count,
                            EarnedMultiplier = lastClosedWeekMultiplier,
                            SnapshotDailyBaseAllowance = child.DailyBaseAllowance,
                            ClosedAtUtc = DateTime.UtcNow
                        };
                        newlyClosedSummaries.Add(summary);
                        _context.WeeklySummaries.Add(summary);
                    }

                    lastClosedWeekMultiplier = earnedMultiplier;
                    periodCursor = periodCursor.AddDays(7);
                }

                // Оновлюємо стан дитини на новий поточний тиждень
                child.CurrentPeriodStartDate = actualMonday;
                child.CurrentWeeklyMultiplier = lastClosedWeekMultiplier;

                // Перераховуємо прогноз на наступний тиждень виключно за оцінками НОВОГО тижня
                var currentWeekGrades = gradesSincePeriodStart
                    .Where(g => g.DateReceived >= actualMonday)
                    .ToList();

                child.NextWeekProjectedMultiplier = _calculationService.CalculateWeeklyMultiplier(currentWeekGrades);

               
            }

            if (child.LastDailyAccrualDate < today)
            {
                // Завантажуємо історію тижнів, щоб знати точний множник на кожен день (якщо не заходили кілька тижнів)
                var summaries = await _context.WeeklySummaries
                    .AsNoTracking()
                    .Where(w => w.ChildId == child.Id)
                    .ToListAsync(cancellationToken);
                summaries.AddRange(newlyClosedSummaries); // Додаємо щойно закриті тижні, щоб врахувати їх при нарахуванні

                var dayCursor = child.LastDailyAccrualDate.AddDays(1);

                while (dayCursor <= today)
                {
                    var dayWeekMonday = WeekHelper.GetMondayOfWeek(dayCursor);

                    decimal multiplierForDay;
                    decimal baseRateForDay;

                    if (dayWeekMonday == child.CurrentPeriodStartDate)
                    {
                        // Поточний тиждень ще не закритий у WeeklySummaries — беремо актуальний множник дитини
                        multiplierForDay = child.CurrentWeeklyMultiplier;
                        baseRateForDay = child.DailyBaseAllowance;
                    }
                    else
                    {
                        // Минулий закритий тиждень — беремо зафіксовані дані зі знімка тижня
                        var applicableSummary = summaries.FirstOrDefault(w => w.WeekStartDate == dayWeekMonday);
                        multiplierForDay = applicableSummary?.EarnedMultiplier ?? 1.00m;
                        baseRateForDay = applicableSummary?.SnapshotDailyBaseAllowance ?? child.DailyBaseAllowance;
                    }
                    decimal dailyAmount = Math.Round(baseRateForDay * (multiplierForDay), 2);

                    if (dailyAmount > 0 && !WeekHelper.IsWeekend(dayCursor))
                    {
                        child.NutBalance += dailyAmount;

                        _context.WalletTransactions.Add(new WalletTransaction
                        {
                            ChildId = child.Id,
                            Amount = dailyAmount,
                            BalanceAfter = child.NutBalance,
                            Type = TransactionType.DailyAllowance,
                            AccrualDate = dayCursor,
                            Description = $"Щоденний бонус за {dayCursor:dd.MM.yyyy} (ставка {baseRateForDay:F2} × {multiplierForDay:F2})"
                        });
                    }

                    child.LastDailyAccrualDate = dayCursor;
                    dayCursor = dayCursor.AddDays(1);
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
        }
        public async Task RecalculateClosedWeekAsync(
            Child child,
            Grade retroactiveGrade,
            CancellationToken cancellationToken = default)
        {
            // Визначаємо тиждень, до якого належить оцінка заднім числом (W_grade)
            var gradeWeekMonday = WeekHelper.GetMondayOfWeek(retroactiveGrade.DateReceived);
            var gradeWeekSunday = WeekHelper.GetSundayOfWeek(gradeWeekMonday);

            // Збираємо всі оцінки за W_grade (разом із новою оцінкою, що вже додана до child.Grades)
            var gradesInTargetWeek = child.Grades
                .Where(g => g.DateReceived >= gradeWeekMonday && g.DateReceived <= gradeWeekSunday)
                .ToList();

            if (!gradesInTargetWeek.Contains(retroactiveGrade))
            {
                gradesInTargetWeek.Add(retroactiveGrade);
            }

            // Обчислюємо новий коефіцієнт, який дитина заробила за результатами W_grade
            decimal newMultiplier = _calculationService.CalculateWeeklyMultiplier(gradesInTargetWeek);

            // Оновлюємо статистику кількості оцінок у знімку самого тижня W_grade (якщо він існує в БД)
            var gradeWeekSummary = await _context.WeeklySummaries
                .FirstOrDefaultAsync(w => w.ChildId == child.Id && w.WeekStartDate == gradeWeekMonday, cancellationToken);

            if (gradeWeekSummary != null)
            {
                gradeWeekSummary.GradesCount = gradesInTargetWeek.Count;
            }

            // 3. Визначаємо тиждень виплати (W_benefit), на який впливає ця оцінка (наступний тиждень після W_grade)
            var benefitWeekMonday = gradeWeekMonday.AddDays(7);
            var benefitWeekSunday = WeekHelper.GetSundayOfWeek(benefitWeekMonday);

            decimal oldMultiplier;
            decimal applicableBaseRate;

            if (benefitWeekMonday == child.CurrentPeriodStartDate)
            {
                // Сценарій А: Оцінка за минулий тиждень — коефіцієнт діє ПРЯМО ЗАРАЗ у поточному тижні
                oldMultiplier = child.CurrentWeeklyMultiplier;
                applicableBaseRate = child.DailyBaseAllowance;

                child.CurrentWeeklyMultiplier = newMultiplier;
            }
            else if (benefitWeekMonday < child.CurrentPeriodStartDate)
            {
                // Сценарій Б: Тиждень виплати вже закритий — шукаємо його запис у WeeklySummaries
                var benefitWeekSummary = await _context.WeeklySummaries
                    .FirstOrDefaultAsync(w => w.ChildId == child.Id && w.WeekStartDate == benefitWeekMonday, cancellationToken);

                if (benefitWeekSummary != null)
                {
                    oldMultiplier = benefitWeekSummary.EarnedMultiplier;
                    applicableBaseRate = benefitWeekSummary.SnapshotDailyBaseAllowance;

                    benefitWeekSummary.EarnedMultiplier = newMultiplier;
                }
                else
                {
                    // Якщо оцінка виставлена за період до реєстрації дитини в системі, де знімка ще не існувало
                    oldMultiplier = 1.00m;
                    applicableBaseRate = child.DailyBaseAllowance;

                    _context.WeeklySummaries.Add(new WeeklySummary
                    {
                        ChildId = child.Id,
                        WeekStartDate = benefitWeekMonday,
                        WeekEndDate = benefitWeekSunday,
                        GradesCount = 0,
                        EarnedMultiplier = newMultiplier,
                        SnapshotDailyBaseAllowance = applicableBaseRate,
                        ClosedAtUtc = DateTime.UtcNow
                    });
                }
            }
            else
            {
                // Захисна перевірка: якщо benefitWeekMonday у майбутньому, це не ретроспективна оцінка
                return;
            }

            // 4. Якщо коефіцієнт змінився — перераховуємо виплати за вже оплачені БУДНІ дні тижня W_benefit
            if (oldMultiplier != newMultiplier)
            {
                int paidBusinessDaysCount = 0;

                for (var d = benefitWeekMonday; d <= benefitWeekSunday; d = d.AddDays(1))
                {
                    if (d <= child.LastDailyAccrualDate && !WeekHelper.IsWeekend(d))
                    {
                        paidBusinessDaysCount++;
                    }
                }

                if (paidBusinessDaysCount > 0)
                {
                    decimal oldDailyAmount = Math.Round(applicableBaseRate * oldMultiplier, 2);
                    decimal newDailyAmount = Math.Round(applicableBaseRate * newMultiplier, 2);
                    decimal totalDelta = (newDailyAmount - oldDailyAmount) * paidBusinessDaysCount;

                    if (totalDelta != 0)
                    {
                        child.NutBalance += totalDelta;

                        string operationTitle = totalDelta > 0 ? "Донарахування" : "Коригування (списання)";
                        _context.WalletTransactions.Add(new WalletTransaction
                        {
                            ChildId = child.Id,
                            Amount = totalDelta,
                            BalanceAfter = child.NutBalance,
                            Type = TransactionType.RetroactiveAdjustment,
                            Description = $"{operationTitle} за оцінку заднім числом від {retroactiveGrade.DateReceived:dd.MM.yyyy} " +
                                          $"(період виплат {benefitWeekMonday:dd.MM}–{benefitWeekSunday:dd.MM}: " +
                                          $"{paidBusinessDaysCount} буд. дн. × ({newDailyAmount:F2} - {oldDailyAmount:F2}))"
                        });
                    }
                }
            }
        }
    }
}
