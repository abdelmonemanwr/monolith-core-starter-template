using System.Text.Json;
using System.Text.Json.Serialization;

namespace Monolith.Api.Serialization;

/// <summary>
/// One JSON policy for MVC controllers AND for bodies written directly by middleware (<c>WriteAsJsonAsync</c>), which
/// use separate option instances. Applying it to both keeps every response byte-for-byte consistent.
/// </summary>
public static class ApiJson
{
    public static void Configure(JsonSerializerOptions options)
    {
        // Enums travel as names, not numbers, so adding/reordering members never silently changes the contract.
        options.Converters.Add(new JsonStringEnumConverter());
        // Keeps "data" out of failure envelopes instead of emitting "data": null.
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    }
}
