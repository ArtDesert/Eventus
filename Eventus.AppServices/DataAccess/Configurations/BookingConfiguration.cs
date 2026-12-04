using Eventus.AppServices.Data.Domain.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Eventus.AppServices.DataAccess.Configurations;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    private const int StatusMaxLength = 20;

    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("bookings", "eventus");

        builder.HasKey(b => b.Id);

        builder
            .Property(b => b.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder
            .Property(b => b.EventId)
            .HasColumnName("event_id")
            .IsRequired();

        builder
            .Property(b => b.Status)
            .HasColumnName("status")
            .IsRequired()
            .HasMaxLength(StatusMaxLength)
            .HasConversion<string>();

        builder
            .Property(b => b.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder
            .Property(b => b.ProcessedAt)
            .HasColumnName("processed_at");

        builder
            .HasOne(b => b.Event)
            .WithMany(e => e.Bookings)
            .HasForeignKey(b => b.EventId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(b => b.Status);
    }
}