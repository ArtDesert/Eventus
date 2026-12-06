using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Eventus.AppServices.Repositories.Bookings;

internal sealed class BookingsRepository(AppDbContext dbContext) : IBookingsRepository
{
    public Task<Booking?> GetByIdAsync(Guid id, CancellationToken token) =>
        dbContext.Bookings.FirstOrDefaultAsync(b => b.Id == id, token);

    public async Task<IReadOnlyList<Guid>> GetPendingIdsAsync(int limit, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        return await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.Status == BookingStatus.Pending)
            .OrderBy(b => b.CreatedAt)
            .Select(b => b.Id)
            .Take(limit)
            .ToListAsync(token);
    }

    public async Task CreateAsync(Booking booking, CancellationToken token)
    {
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync(token);
    }

    public async Task UpdateAsync(Booking booking, CancellationToken token)
    {
        dbContext.Bookings.Update(booking);
        await dbContext.SaveChangesAsync(token);
    }
}