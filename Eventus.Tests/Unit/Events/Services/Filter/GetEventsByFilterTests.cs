using Eventus.AppServices.Data.Requests.Events;
using Eventus.AppServices.Services.Events;
using Eventus.Tests.Unit.Events.Services.Filter.Cases;
using Eventus.Tests.Unit.Events.Services.Filter.Data;

namespace Eventus.Tests.Unit.Events.Services.Filter;

public class GetEventsByFilterTests : InMemoryDbTestsBase
{
    [Theory]
    [MemberData(nameof(GetEventsByFilterTestCases.FilterByTitleTestCases),
        MemberType = typeof(GetEventsByFilterTestCases))]
    [MemberData(nameof(GetEventsByFilterTestCases.FilterByDatesTestCases),
        MemberType = typeof(GetEventsByFilterTestCases))]
    [MemberData(nameof(GetEventsByFilterTestCases.PaginatedEventsTestCases),
        MemberType = typeof(GetEventsByFilterTestCases))]
    [MemberData(nameof(GetEventsByFilterTestCases.CombinedFilterTestCases),
        MemberType = typeof(GetEventsByFilterTestCases))]
    public async Task GetEventsByFilter_ChecksFilteredEventsWithCorrectOrder(
        string _,
        GetEventsByFilterRequest request,
        ExpectedEventsPage expected)
    {
        // Arrange
        await SeedAsync([.. TestEventsData.All]);

        // Act
        var actual = await ExecuteInScopeAsync<IEventsService, Api.Contracts.Dto.Events.PaginatedEventsResultDto>(
            service => service.GetEventsByFilterAsync(request, Token));

        // Assert
        Assert.Equal(expected.TotalCount, actual.TotalCount);
        Assert.Equal(request.Page, actual.Page);
        Assert.Equal(expected.Items.Length, actual.ItemsCount);
        Assert.Equal(expected.Items.Select(e => e.Id), actual.Items.Select(e => e.Id));
    }
}