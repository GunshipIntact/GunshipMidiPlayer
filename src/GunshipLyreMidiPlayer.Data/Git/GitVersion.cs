using System;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace GunshipLyreMidiPlayer.Data.Git;

[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public class GitVersion
{
    [JsonPropertyName("draft")] public bool Draft { get; set; }

    [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }

    [JsonPropertyName("name")] public string Name { get; set; } = "Unknown";

    [JsonPropertyName("tag_name")] public string TagName { get; set; } = "0.0";

    [JsonPropertyName("html_url")] public string Url { get; set; } = null!;

    /// <summary>The tag as a version: "v1.1", "V.1.1" and "1.1" all read as 1.1. Unreadable tags count as 0.0.</summary>
    public Version Version
    {
        get
        {
            var digits = System.Text.RegularExpressions.Regex.Match(TagName, @"\d+(\.\d+)*").Value;
            if (!digits.Contains('.')) digits += ".0";
            return Version.TryParse(digits, out var version) ? version : new Version(0, 0);
        }
    }
}