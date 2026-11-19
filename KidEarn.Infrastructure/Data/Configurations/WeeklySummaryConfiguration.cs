using KidEarn.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Infrastructure.Data.Configurations
{
    public class WeeklySummaryConfiguration : IEntityTypeConfiguration<WeeklySummary>
    {
        public void Configure(EntityTypeBuilder<WeeklySummary> builder)
        {
            builder.ToTable("WeeklySummaries");

            builder.HasKey(w => w.Id);

            // Унікальний індекс: у однієї дитини може бути лише один підсумок на конкретний тиждень
            builder.HasIndex(w => new { w.ChildId, w.WeekStartDate })
                .IsUnique();

            builder.Property(w => w.EarnedMultiplier)
                .HasPrecision(5, 2);

            builder.Property(w => w.SnapshotDailyBaseAllowance)
                .HasPrecision(18, 2);

            builder.HasOne(w => w.Child)
                .WithMany(c => c.WeeklySummaries)
                .HasForeignKey(w => w.ChildId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
