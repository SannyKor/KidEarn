using KidEarn.Domain.Entities;
using KidEarn.Domain.Enums;
using KidEarn.Domain.Helpers;
using KidEarn.Domain.Interfaces;
using KidEarn.Infrastructure.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(
        KidEarnDbContext context,
        IAllowanceCalculationService calculationService,
        RoleManager<IdentityRole> roleManager,
        UserManager<ApplicationUser> userManager)
    {
        // 1. Створення системних ролей у ASP.NET Core Identity
        string[] roles = ["Parent", "Child"];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Сидування шкільних предметів (Subjects)
        if (!await context.Subjects.AnyAsync())
        {
            var subjects = new List<Subject>
            {
                new() { Name = "Математика", Weight = 1.50m },
                new() { Name = "Українська мова", Weight = 1.20m },
                new() { Name = "Англійська мова", Weight = 1.50m },
                new() { Name = "Інформатика", Weight = 1.50m },
                new() { Name = "Історія України", Weight = 1.10m },
                new() { Name = "Природознавство", Weight = 1.00m },
                new() { Name = "Фізична культура", Weight = 1.00m }
            };

            await context.Subjects.AddRangeAsync(subjects);
            await context.SaveChangesAsync();
        }

        // 3. Сидування тестової сім'ї, батька, дитини, її акаунту та фінансової історії
        if (!await context.Families.AnyAsync())
        {
            var family = new Family
            {
                Name = "Сім'я Коваленків"
            };

            context.Families.Add(family);
            await context.SaveChangesAsync();

            // 3.1. Створюємо демо-акаунт батька (+380970000001 / Parent123!)
            var parentPhone = "+380970000001";
            var parentUser = await userManager.FindByNameAsync(parentPhone);
            if (parentUser == null)
            {
                parentUser = new ApplicationUser
                {
                    UserName = parentPhone,
                    PhoneNumber = parentPhone,
                    FirstName = "Олександр",
                    LastName = "Коваленко",
                    FamilyId = family.Id,
                    PhoneNumberConfirmed = true
                };

                var parentResult = await userManager.CreateAsync(parentUser, "Parent123!");
                if (parentResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(parentUser, "Parent");
                }
            }

            // 3.2. Створюємо демо-акаунт дитини (+380970000002 / Child123!)
            var childPhone = "+380970000002";
            var childUser = await userManager.FindByNameAsync(childPhone);
            if (childUser == null)
            {
                childUser = new ApplicationUser
                {
                    UserName = childPhone,
                    PhoneNumber = childPhone,
                    FirstName = "Анна",
                    LastName = "Коваленко",
                    FamilyId = family.Id,
                    PhoneNumberConfirmed = true
                };

                var childResult = await userManager.CreateAsync(childUser, "Child123!");
                if (childResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(childUser, "Child");
                }
            }

            // 3.3. Створюємо профіль дитини з коректними межами розрахункового періоду
            var math = await context.Subjects.FirstAsync(s => s.Name == "Математика");
            var english = await context.Subjects.FirstAsync(s => s.Name == "Англійська мова");

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var currentMonday = WeekHelper.GetMondayOfWeek(today);
            var previousMonday = currentMonday.AddDays(-7);
            var previousSunday = WeekHelper.GetSundayOfWeek(previousMonday);

            var child = new Child
            {
                FirstName = "Анна",
                LastName = "Коваленко",
                FamilyId = family.Id,
                IdentityUserId = childUser.Id, // Прив'язка до облікового запису дитини для RBAC
                DailyBaseAllowance = 20.00m,
                CurrentPeriodStartDate = currentMonday,
                CurrentWeeklyMultiplier = 1.10m, // Коефіцієнт, зароблений за минулий тиждень
                LastDailyAccrualDate = today,    // Щоб при першому запуску не нарахувало зайвого
                NutBalance = 50.00m,
                DepositAccount = new DepositAccount
                {
                    Balance = 100.00m,
                    InterestRate = 0.0500m
                }
            };

            // Оцінки гарантовано ставимо в межах ПОТОЧНОГО тижня (currentMonday .. today)
            child.Grades.Add(new Grade
            {
                Value = 11,
                DateReceived = currentMonday,
                Subject = math,
                Comment = "Контрольна робота"
            });
            child.Grades.Add(new Grade
            {
                Value = 12,
                DateReceived = today,
                Subject = english,
                Comment = "Діалог",
                ChildComment = "Було легко, добре підготувалася!"
            });

            // Прогноз на наступний тиждень формується строго за оцінками поточного тижня
            child.NextWeekProjectedMultiplier = calculationService.CalculateWeeklyMultiplier(child.Grades);

            // 3.4. Додаємо стартовий запис у журнал транзакцій (Append-Only Ledger) для консистентності балансу
            child.WalletTransactions.Add(new WalletTransaction
            {
                Amount = 50.00m,
                BalanceAfter = 50.00m,
                Type = TransactionType.DailyAllowance,
                Description = "Стартовий баланс при створенні профілю",
                Timestamp = DateTime.UtcNow
            });

            // 3.5. Додаємо один закритий минулий тиждень для наочності в архіві статистики
            child.WeeklySummaries.Add(new WeeklySummary
            {
                WeekStartDate = previousMonday,
                WeekEndDate = previousSunday,
                GradesCount = 4,
                EarnedMultiplier = 1.00m,
                SnapshotDailyBaseAllowance = 20.00m,
                ClosedAtUtc = DateTime.UtcNow.AddDays(-3)
            });

            context.Children.Add(child);
            await context.SaveChangesAsync();
        }
    }
}