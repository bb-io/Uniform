using Apps.Uniform.Events.Models;
using Apps.Uniform.Models.Dtos.Entries;
using Apps.Uniform.Models.Responses.Entries;
using Blackbird.Applications.SDK.Blueprints;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Invocation;
using Blackbird.Applications.Sdk.Common.Polling;
using Newtonsoft.Json;
using RestSharp;

namespace Apps.Uniform.Events;

[PollingEventList("Entries")]
public class EntryEvents(InvocationContext invocationContext) : Invocable(invocationContext)
{
    private const int PageLimit = 150;
    
    [PollingEvent("On entry created", Description = "Periodically checks for newly created entries. Each entry starts its own flight"), MultipleEvents]
    public async Task<PollingEventResponse<DateMemory, List<PollingEntryResponse>>> OnEntriesCreatedAsync(
        PollingEventRequest<DateMemory> request,
        [PollingEventParameter] EntryFilters filters)
    {
        return await ProcessPollingRequestAsync(
            request,
            filters.State ?? "0",
            "created_at_DESC",
            e => e.CreatedAt > request.Memory!.LastPollingTime);
    }

    [PollingEvent("On entry updated", Description = "Periodically checks for updated entries. Each entry starts its own flight"), MultipleEvents]
    public async Task<PollingEventResponse<DateMemory, List<PollingEntryResponse>>> OnEntriesUpdatedAsync(
        PollingEventRequest<DateMemory> request,
        [PollingEventParameter] EntryFilters filters)
    {
        return await ProcessPollingRequestAsync(
            request,
            filters.State ?? "0",
            "updated_at_DESC",
            e => e.UpdatedAt.HasValue && e.UpdatedAt.Value > request.Memory!.LastPollingTime);
    }

    [PollingEvent("On entry published", Description = "Periodically checks for newly published or updated published entries. Each entry starts its own flight"), MultipleEvents]
    [BlueprintEventDefinition(BlueprintEvent.ContentCreatedOrUpdated)]
    public async Task<PollingEventResponse<DateMemory, List<PollingEntryResponse>>> OnEntriesPublishedAsync(
        PollingEventRequest<DateMemory> request)
    {
        if (request.Memory == null)
        {
            return CreateInitialResponse();
        }

        var allPublishedEntries = new List<PollingEntryResponse>();

        // Check for newly created published entries
        var createdEntries = await FetchEntriesAsync("64", "created_at_DESC");
        var newPublishedEntries = createdEntries
            .Where(e => e.CreatedAt > request.Memory.LastPollingTime)
            .Select(e => e.Data)
            .Select(x => new PollingEntryResponse(x))
            .ToList();
        allPublishedEntries.AddRange(newPublishedEntries);

        // Check for updated published entries
        var updatedEntries = await FetchEntriesAsync("64", "updated_at_DESC");
        var updatedPublishedEntries = updatedEntries
            .Where(e => e.UpdatedAt.HasValue && e.UpdatedAt.Value > request.Memory.LastPollingTime)
            .Select(e => e.Data)
            .Select(x => new PollingEntryResponse(x))
            .ToList();
        allPublishedEntries.AddRange(updatedPublishedEntries);

        // Remove duplicates
        var distinctEntries = allPublishedEntries
            .GroupBy(e => e.ContentId)
            .Select(g => g.First())
            .ToList();

        return CreateSuccessResponse(distinctEntries);
    }

    private async Task<PollingEventResponse<DateMemory, List<PollingEntryResponse>>> ProcessPollingRequestAsync(
        PollingEventRequest<DateMemory> request,
        string state,
        string orderBy,
        Func<EntryDto, bool> filter)
    {
        if (request.Memory == null)
        {
            return CreateInitialResponse();
        }

        var entries = await FetchEntriesAsync(state, orderBy);
        var filteredEntries = entries
            .Where(filter)
            .Select(e => e.Data)
            .Select(x => new PollingEntryResponse(x))
            .ToList();

        return CreateSuccessResponse(filteredEntries);
    }

    private async Task<List<EntryDto>> FetchEntriesAsync(string state, string orderBy)
    {
        var apiRequest = new RestRequest("/api/v1/entries");
        apiRequest.AddParameter("state", state);
        apiRequest.AddParameter("orderBy", orderBy);
        apiRequest.AddParameter("limit", PageLimit);
        apiRequest.AddParameter("offset", 0);

        var response = await Client.ExecuteWithErrorHandling(apiRequest);
        var entriesDto = JsonConvert.DeserializeObject<EntriesDto<EntryDto>>(response.Content ?? string.Empty);
        
        return entriesDto?.Entries ?? new List<EntryDto>();
    }

    private static PollingEventResponse<DateMemory, List<PollingEntryResponse>> CreateInitialResponse()
    {
        return new()
        {
            Result = null,
            FlyBird = false,
            Memory = new DateMemory
            {
                LastPollingTime = DateTime.UtcNow
            }
        };
    }

    private static PollingEventResponse<DateMemory, List<PollingEntryResponse>> CreateSuccessResponse(
        List<PollingEntryResponse> entries)
    {
        return new()
        {
            Result = entries,
            FlyBird = entries.Count > 0,
            Memory = new DateMemory
            {
                LastPollingTime = DateTime.UtcNow
            }
        };
    }
}