using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Monolith.Api.Serialization;
using Monolith.Application.Abstractions.Localization;
using Monolith.Application.Abstractions.Time;

namespace Monolith.UnitTests.Support;

internal sealed class FixedClock(DateTime utcNow) : IDateTimeProvider
{
    public DateTime UtcNow => utcNow;
    public DateOnly UtcToday => DateOnly.FromDateTime(utcNow);
}

/// <summary>Returns the fallback untouched.</summary>
internal sealed class FallbackLocalizer : IMessageLocalizer
{
    public string Localize(string key, string fallback, IReadOnlyList<string>? arguments = null) => fallback;
}

/// <summary>Makes localization visible in assertions: "loc:{key}[arg,arg]".</summary>
internal sealed class MarkerLocalizer : IMessageLocalizer
{
    public string Localize(string key, string fallback, IReadOnlyList<string>? arguments = null) =>
        $"loc:{key}[{string.Join(',', arguments ?? [])}]";
}

internal static class TestHttp
{
    public static DefaultHttpContext CreateContext()
    {
        var services = new ServiceCollection()
            .ConfigureHttpJsonOptions(o => ApiJson.Configure(o.SerializerOptions))
            .BuildServiceProvider();

        return new DefaultHttpContext { RequestServices = services, Response = { Body = new MemoryStream() } };
    }

    public static async Task<JsonDocument> ReadJsonAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        return await JsonDocument.ParseAsync(context.Response.Body);
    }
}
