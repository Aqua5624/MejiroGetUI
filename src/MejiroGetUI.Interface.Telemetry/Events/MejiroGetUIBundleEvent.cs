using System.Text.Json.Serialization;

namespace MejiroGetUI.Interface.Telemetry;

public sealed class MejiroGetUIBundleEvent : TelemetryEventBase
{
    [JsonPropertyName("operation")]
    public required string Operation { get; set; }

    [JsonPropertyName("bundleType")]
    public required string BundleType { get; set; }
}
