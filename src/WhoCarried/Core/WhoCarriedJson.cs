using System.Text.Json.Serialization;

namespace WhoCarried.Core;

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RunStats))]
[JsonSerializable(typeof(RunInfo))]
[JsonSerializable(typeof(RunSummary))]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(CardGenerationEvent))]
internal partial class WhoCarriedJson : JsonSerializerContext
{
}
