using Sports.Infrastructure.Authentication;

namespace Sports.Api.Authentication;

internal static class AuthCommands
{
    internal static async Task<int> RunAsync(WebApplication app, string command)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<AdministratorStore>();
        var cancellationToken = app.Lifetime.ApplicationStopping;
        if (command == "migrate")
        {
            await store.MigrateAsync(cancellationToken);
            await Console.Out.WriteLineAsync("Database migrations applied.");
            return 0;
        }

        var email = app.Configuration["BootstrapAdmin:Email"]?.Trim();
        var password = app.Configuration["BootstrapAdmin:Password"];
        if (!AuthEndpoints.ValidEmail(email) || password is not { Length: >= 15 and <= 128 })
        {
            await Console.Error.WriteLineAsync("Configure a valid BootstrapAdmin email and a 15–128 character password.");
            return 1;
        }

        if (!await store.ProvisionAsync(email!, password, cancellationToken))
        {
            await Console.Error.WriteLineAsync("An administrator already exists; credentials were not changed.");
            return 1;
        }

        await Console.Out.WriteLineAsync("Initial administrator provisioned.");
        return 0;
    }
}
