using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Infrastructure.Configurations;

public class ResourceConfiguration : IEntityTypeConfiguration<Resource>
{
    public void Configure(EntityTypeBuilder<Resource> builder)
    {
        builder.ToTable("Resources", table =>
        {
            table.HasCheckConstraint(
                "CK_Resources_HourlyRate",
                "`HourlyRate` >= 0");
        });

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(r => r.Type)
            .IsRequired()
            .HasMaxLength(80);

        builder.Property(r => r.Description)
            .HasMaxLength(1000);

        builder.Property(r => r.PhotoFileName).HasMaxLength(255);

        builder.Property(r => r.PhotoUrl)
            .HasMaxLength(2048);

        builder.Property(r => r.HourlyRate)
            .HasPrecision(10, 2);

        builder.HasOne(r => r.Owner)
            .WithMany(u => u.Resources)
            .HasForeignKey(r => r.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Bookings)
            .WithOne(b => b.Resource)
            .HasForeignKey(b => b.ResourceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
