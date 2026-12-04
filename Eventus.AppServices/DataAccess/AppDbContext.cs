using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.DataAccess.Converters;
using Microsoft.EntityFrameworkCore;

namespace Eventus.AppServices.DataAccess;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Event> Events => Set<Event>();

    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // PostgreSQL 'timestamp with time zone' accepts only UTC DateTime values.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }
}