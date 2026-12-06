namespace Eventus.AppServices.Options;

public class BookingProcessingOptions
{
    public int WorkerCount { get; init; } = 4;

    public int BatchSizePerWorker { get; init; } = 10;

    public int ProcessingSimulationMilliseconds { get; init; } = 2000;

    public int PollingIntervalMilliseconds { get; init; } = 2000;
}