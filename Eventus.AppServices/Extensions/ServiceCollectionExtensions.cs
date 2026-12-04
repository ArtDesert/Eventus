using Eventus.AppServices.Services.Bookings;
using Eventus.AppServices.Services.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Eventus.AppServices.Extensions;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddAppServices()
        {
            services.AddScoped<IEventsService, EventsService>();
            services.AddScoped<IBookingsService, BookingsService>();
            return services;
        }
    }
}