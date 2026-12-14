using System.Text.Json.Serialization;
using MyNotepad.Models;

namespace MyNotepad.Services;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(SessionState))]
[JsonSerializable(typeof(LaunchRequest))]
internal sealed partial class AppJsonContext : JsonSerializerContext
{
}
