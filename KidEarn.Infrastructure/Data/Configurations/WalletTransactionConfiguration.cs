using KidEarn.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Infrastructure.Data.Configurations
{
    public class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
    {
        public void Configure(EntityTypeBuilder<WalletTransaction> builder)
        {
            builder.ToTable("WalletTransactions");

            builder.HasKey(t => t.Id);

            builder.Property(t => t.Amount)
                .HasPrecision(18, 2);

            builder.Property(t => t.BalanceAfter)
                .HasPrecision(18, 2);

            builder.Property(t => t.Description)
                .IsRequired()
                .HasMaxLength(250);

            builder.HasIndex(t => new { t.ChildId, t.AccrualDate })
                .IsUnique()
                .HasFilter("[AccrualDate] IS NOT NULL");

            builder.HasOne(t => t.Child)
                .WithMany(c => c.WalletTransactions)
                .HasForeignKey(t => t.ChildId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
