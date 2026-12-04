using Eventus.AppServices.Data.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Eventus.AppServices.DataAccess.Configurations;

internal sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("events", "eventus");

        builder.HasKey(e => e.Id);

        builder
            .Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder
            .Property(e => e.Title)
            .HasColumnName("title")
            .IsRequired()
            .HasMaxLength(Event.TitleMaxLength);

        builder
            .Property(e => e.Description)
            .HasColumnName("description")
            .HasMaxLength(Event.DescriptionMaxLength);

        builder
            .Property(e => e.StartAt)
            .HasColumnName("start_at")
            .IsRequired();

        builder
            .Property(e => e.EndAt)
            .HasColumnName("end_at")
            .IsRequired();

        builder
            .Property(e => e.TotalSeats)
            .HasColumnName("total_seats")
            .IsRequired();

        builder
            .Property(e => e.AvailableSeats)
            .HasColumnName("available_seats")
            .IsRequired();
    }
}