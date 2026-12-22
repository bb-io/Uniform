using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.SDK.Blueprints.Interfaces.CMS;
using Newtonsoft.Json;

namespace Apps.Uniform.Models.Responses.Entries;

public class PollingEntryResponse : BaseEntryResponse, IDownloadContentInput
{
    [Display("Entry ID"), JsonProperty("_id")]
    public string ContentId { get; set; }

    public PollingEntryResponse(EntryResponse entry)
    {
        ContentId = entry.Id;
        Name = entry.Name;
        Slug = entry.Slug;
        ContentType = entry.ContentType;
        SupportedLocales = entry.SupportedLocales;
    }
}
