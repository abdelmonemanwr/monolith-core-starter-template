using Monolith.Api.Extensions;
using Monolith.Application;
using Monolith.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Composition root: the only place that knows both Application and Infrastructure.
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddApi()
    .AddApiSecurity()
    .AddApiStorage();

var app = builder.Build();

// Pipeline order is documented on UseApiPipeline.
app.UseApiPipeline();

if (app.Environment.IsDevelopment())
{
    app.MapScalarApiReference().AllowAnonymous();
}

app.Run();

// Exposed for WebApplicationFactory<Program> in integration tests.
public partial class Program;
