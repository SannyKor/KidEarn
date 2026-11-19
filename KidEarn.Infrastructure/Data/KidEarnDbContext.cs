using KidEarn.Domain.Entities;
using KidEarn.Infrastructure.Data.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace KidEarn.Infrastructure.Data
{
    public class KidEarnDbContext : IdentityDbContext<ApplicationUser>
    {
        public KidEarnDbContext(DbContextOptions<KidEarnDbContext> options)
            : base(options)
        {
        }

        public DbSet<Family> Families => Set<Family>();
        public DbSet<Child> Children => Set<Child>();
        public DbSet<Subject> Subjects => Set<Subject>();
        public DbSet<Grade> Grades => Set<Grade>();
        public DbSet<ExtraTask> ExtraTasks => Set<ExtraTask>();
        public DbSet<DepositAccount> DepositAccounts => Set<DepositAccount>();
        public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
        public DbSet<PayoutRequest> PayoutRequests => Set<PayoutRequest>();
        public DbSet<WeeklySummary> WeeklySummaries => Set<WeeklySummary>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.ApplyConfigurationsFromAssembly(typeof(KidEarnDbContext).Assembly);
        }
    }
}
