using System.Reflection;
using Apps.Uniform.Constants;
using Apps.Uniform.Events;
using Apps.Uniform.Events.Models;
using Apps.Uniform.Models.Responses.Entries;
using Blackbird.Applications.SDK.Blueprints;
using Blackbird.Applications.SDK.Blueprints.Interfaces.CMS;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Authentication;
using Blackbird.Applications.Sdk.Common.Invocation;
using Blackbird.Applications.Sdk.Common.Polling;

namespace Tests.Uniform.Events;

[TestClass]
public class MultiflightEventsTests
{
    private static readonly InvocationContext OfflineContext = new()
    {
        AuthenticationCredentialsProviders =
        [
            new AuthenticationCredentialsProvider(CredNames.ApiKey, "api-key"),
            new AuthenticationCredentialsProvider(CredNames.ProjectId, "project-id")
        ]
    };

    private static IEnumerable<object[]> PollingEventMethods => typeof(EntryEvents).Assembly.GetTypes()
        .SelectMany(type => type.GetMethods())
        .Where(method => method.GetCustomAttribute<PollingEventAttribute>() is not null)
        .Select(method => new object[] { method.DeclaringType!, method.Name });

    private static Type GetOutputType(MethodInfo method)
        => method.ReturnType.GetGenericArguments().Single().GetGenericArguments()[1];

    [TestMethod]
    [DynamicData(nameof(PollingEventMethods))]
    public void PollingEvent_StartsOneFlightPerItem(Type eventList, string methodName)
    {
        var method = eventList.GetMethod(methodName)!;
        var outputType = GetOutputType(method);

        Assert.IsNotNull(method.GetCustomAttribute<MultipleEventsAttribute>());
        Assert.IsTrue(outputType.IsGenericType && outputType.GetGenericTypeDefinition() == typeof(List<>), $"Output is {outputType.Name}");
    }

    [TestMethod]
    [DynamicData(nameof(PollingEventMethods))]
    public async Task PollingEvent_FirstPoll_OnlyStoresBaseline(Type eventList, string methodName)
    {
        var method = eventList.GetMethod(methodName)!;
        var arguments = method.GetParameters()
            .Select(parameter => Activator.CreateInstance(parameter.ParameterType))
            .ToArray();

        dynamic poll = method.Invoke(Activator.CreateInstance(eventList, OfflineContext), arguments)!;
        var response = await poll;

        Assert.IsFalse((bool)response.FlyBird);
        Assert.IsNull((object?)response.Result);
        Assert.IsNotNull((DateMemory?)response.Memory);
    }

    [TestMethod]
    public void OnEntriesPublished_FulfillsSingleContentBlueprint()
    {
        var method = typeof(EntryEvents).GetMethod(nameof(EntryEvents.OnEntriesPublishedAsync))!;
        var blueprint = method.GetCustomAttributesData().Single(x => x.AttributeType == typeof(BlueprintEventDefinitionAttribute));

        Assert.AreEqual(BlueprintEvent.ContentCreatedOrUpdated, (BlueprintEvent)blueprint.ConstructorArguments.Single().Value!);
        Assert.IsTrue(typeof(IDownloadContentInput).IsAssignableFrom(GetOutputType(method).GetGenericArguments().Single()));
    }

    [TestMethod]
    public void PollingEntryResponse_FromEntry_KeepsAllEntryDetails()
    {
        var entry = new EntryResponse
        {
            Id = "entry-1",
            Name = "Entry name",
            Slug = "entry-slug",
            ContentType = "article",
            SupportedLocales = ["en-US", "fr-FR"]
        };

        var response = new PollingEntryResponse(entry);

        Assert.AreEqual(entry.Id, response.ContentId);
        Assert.AreEqual(entry.Name, response.Name);
        Assert.AreEqual(entry.Slug, response.Slug);
        Assert.AreEqual(entry.ContentType, response.ContentType);
        CollectionAssert.AreEqual(entry.SupportedLocales, response.SupportedLocales);
    }
}
