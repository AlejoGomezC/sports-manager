using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Sports.Api.Authentication;
using Sports.Api.Finances;
using Sports.Api.Members;
using Sports.Infrastructure.Finances;
using Sports.Infrastructure.Members;
using Sports.Infrastructure.Persistence;

var command = args.FirstOrDefault() is "migrate" or "provision-admin" ? args[0] : null;
var builder = WebApplication.CreateBuilder(command is null ? args : args[1..]);

builder.Services.AddProblemDetails();
builder.Services.AddPersistence(builder.Configuration.GetConnectionString("SportsDatabase"));
AuthEndpoints.AddAuthentication(builder);
MemberStore.Register(builder.Services);
MemberDirectoryStore.Register(builder.Services);
FinanceStore.Register(builder.Services);
BillingStore.Register(builder.Services);
builder.Services.AddSingleton(BillingSettings.Read(builder.Configuration));
builder.Services.AddHostedService<MonthlyBillingWorker>();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddOpenApi();
}

await using var app = builder.Build();
if (command is not null)
{
    return await AuthCommands.RunAsync(app, command);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
}).AllowAnonymous();
AuthEndpoints.MapAuthentication(app);
MemberEndpoints.MapMembers(app);
FinanceEndpoints.MapFinances(app);

await app.RunAsync();
return 0;
