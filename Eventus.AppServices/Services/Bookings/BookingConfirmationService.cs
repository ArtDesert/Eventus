using System.Diagnostics;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.Exceptions;
using Eventus.AppServices.Options;
using Eventus.AppServices.Repositories.Bookings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Eventus.AppServices.Services.Bookings;

/// <summary>
/// Polls the database for pending bookings and confirms them in parallel.
/// The service is a singleton, so repositories and services (scoped, they share one DbContext)
/// are resolved from a new scope for every unit of work.
/// </summary>
public class BookingConfirmationService(
    ILogger<BookingConfirmationService> logger,
    IServiceScopeFactory scopeFactory,
    IOptions<BookingProcessingOptions> bookingProcessingOptions)
    : BackgroundService
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromMilliseconds(100);
    private const int BatchSizePerWorker = 10;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("BookingConfirmationService started.");

        var options = bookingProcessingOptions.Value;
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = options.WorkerCount,
            CancellationToken = stoppingToken
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var pendingBookingIds = await GetPendingBookingIdsAsync(
                    options.WorkerCount * BatchSizePerWorker, stoppingToken);

                if (pendingBookingIds.Count == 0)
                {
                    await Task.Delay(PollingInterval, stoppingToken);
                    continue;
                }

                await Parallel.ForEachAsync(pendingBookingIds, parallelOptions, ProcessBookingAsync);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error when polling pending bookings.");
                await Task.Delay(PollingInterval, stoppingToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        logger.LogInformation("BookingConfirmationService has been stopped successfully.");
    }

    private async Task<IReadOnlyList<Guid>> GetPendingBookingIdsAsync(int limit, CancellationToken token)
    {
        using var scope = scopeFactory.CreateScope();
        var bookingsRepository = scope.ServiceProvider.GetRequiredService<IBookingsRepository>();
        return await bookingsRepository.GetPendingIdsAsync(limit, token);
    }

    private async ValueTask ProcessBookingAsync(Guid bookingId, CancellationToken stoppingToken)
    {
        try
        {
            // Simulation of processing...
            await Task.Delay(
                TimeSpan.FromMilliseconds(bookingProcessingOptions.Value.BookingProcessingSimulationMilliseconds),
                stoppingToken);

            using var scope = scopeFactory.CreateScope();
            var bookingsService = scope.ServiceProvider.GetRequiredService<IBookingsService>();
            var bookingResult = await bookingsService.ConfirmBookingAsync(bookingId, stoppingToken);

            switch (bookingResult)
            {
                case BookingResult.Confirmed:
                    logger.LogInformation("Booking '{BookingId}' has been confirmed.", bookingId);
                    break;
                case BookingResult.AlreadyProcessed:
                    logger.LogInformation("Booking '{BookingId}' has already been processed.", bookingId);
                    break;
                default:
                    throw new UnreachableException($"Booking result {bookingResult} is incorrect.");
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The booking stays Pending and will be processed after restart.
        }
        catch (NotFoundException)
        {
            // The event has been deleted together with its bookings.
            logger.LogWarning("Booking '{BookingId}' no longer exists.", bookingId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error when booking confirmation {BookingId}. Rejecting", bookingId);
            await CompensateAsync(bookingId);
        }
    }

    private async Task CompensateAsync(Guid bookingId)
    {
        try
        {
            // A new scope is required: the failed DbContext may contain unsaved tracked changes.
            using var scope = scopeFactory.CreateScope();
            var bookingsService = scope.ServiceProvider.GetRequiredService<IBookingsService>();
            if (await bookingsService.RejectBookingAsync(bookingId, CancellationToken.None))
            {
                logger.LogWarning("Booking {BookingId} rejected, seat released.", bookingId);
            }
        }
        catch (Exception compensationEx)
        {
            logger.LogCritical(compensationEx, "Compensation failed for booking {BookingId}.", bookingId);
        }
    }
}