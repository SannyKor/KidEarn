using KidEarn.Domain.Entities;
using KidEarn.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Infrastructure.Services
{
    public class AllowanceCalculationService : IAllowanceCalculationService
    {
        private const decimal MaxMultiplier = 5.00m;
        private const decimal DefaultMultiplier = 1.00m;

        public decimal GetGradeWeight(int gradeValue) => gradeValue switch
        {
            12 => 3.00m,
            11 => 2.50m,
            10 => 2.00m,
            9 => 1.50m,
            8 => 0.50m, // Базовий рівень
            7 => 0.25m, 
            6 => 0.00m,
            5 => -0.25m,
            4 => -0.50m,
            3 => -1.00m,
            2 => -1.00m,
            1 => -1.00m,
            _ => 1.00m  // Невідома або позасистемна оцінка
        };

        public decimal CalculateWeeklyMultiplier(IEnumerable<Grade> grades)
        {
            var gradeList = grades.ToList();
            if (!gradeList.Any())
            {
                return DefaultMultiplier;
            }

            // Групуємо оцінки за предметами (LINQ)
            var subjectGroups = gradeList
                .GroupBy(g => g.SubjectId)
                .ToList();

            var subjectScores = new List<decimal>();

            foreach (var group in subjectGroups)
            {
                // 1. Середня вага оцінок по даному предмету
                var averageGradeWeight = group.Average(g => GetGradeWeight(g.Value));

                // 2. Вага самого предмета (якщо Subject не завантажено, беремо 1.0)
                var subjectWeight = group.First().Subject?.Weight ?? 1.00m;

                // 3. Підсумок по предмету = (середня вага оцінок) * (вага предмета)
                var subjectScore = averageGradeWeight * subjectWeight;
                subjectScores.Add(subjectScore);
            }

            // 4. Середнє значення по всіх предметах
            var rawMultiplier = subjectScores.Average();

            // 5. Округлюємо до 2 знаків та обмежуємо максимальним значенням x5
            var finalMultiplier = Math.Round(rawMultiplier, 2, MidpointRounding.AwayFromZero);

            return Math.Min(finalMultiplier, MaxMultiplier);
        }
    }
}
