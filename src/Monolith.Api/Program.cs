using System.Text.Json.Serialization;
using Monolith.Application;
using Monolith.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Composition root: the only place that knows both Application and Infrastructure.
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // Enums travel as names, not numbers, so adding/reordering members never silently changes the contract.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        // Keeps "data" out of failure envelopes instead of emitting "data": null.
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddOpenApi();

var app = builder.Build();

// Pipeline order is documented and extended in Part 2 (exception handling, correlation id, localization first).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();

// Exposed for WebApplicationFactory<Program> in integration tests.
public partial class Program;
