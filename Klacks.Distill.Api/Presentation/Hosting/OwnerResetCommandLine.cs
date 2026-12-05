// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Time;
using Npgsql;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// The reset of every way in from the server's command line (login design §7.1, the Linux counterpart of <c>reset-password.ps1</c>):
/// <c>Klacks.Distill.Api --reset-owner</c> only tells whether an owner exists, <c>--reset-owner --confirm</c> runs <see cref="OwnerReset"/>.
/// It runs only when the first argument is exactly <see cref="ResetSwitch"/>; it reads the same configuration as the API (so the same
/// database), but never migrates, starts a background service or listens on a port. Access to the server is the proof of ownership.
/// It first names the database and its host (never a password); nothing it prints names a password or a code; it names the file the
/// next start writes the setup code to.
/// </summary>
public static class OwnerResetCommandLine
{
    public const string ResetSwitch = "--reset-owner";
    public const string ConfirmSwitch = "--confirm";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;

    private const string EntityFrameworkCategory = "Microsoft.EntityFrameworkCore";

    /// <summary>True only when the first argument is exactly <see cref="ResetSwitch"/>.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], ResetSwitch, StringComparison.Ordinal);

    /// <summary>True when <see cref="ConfirmSwitch"/> is the second argument, right after the reset switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsConfirmed(string[] args) => args.Length > 1 && string.Equals(args[1], ConfirmSwitch, StringComparison.Ordinal);

    /// <summary>The arguments the configuration reads: all after the reset switch and its confirmation.</summary>
    /// <param name="args">The command line arguments</param>
    public static string[] ConfigurationArguments(string[] args) => args.Skip(IsConfirmed(args) ? 2 : 1).ToArray();

    /// <param name="args">The command line arguments, the reset switch first</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = ConfigurationArguments(args) });
        builder.Logging.AddFilter(EntityFrameworkCategory, LogLevel.Warning);
        builder.Services.AddDistillDatabase(builder.Configuration);
        builder.Services.AddScoped<OwnerReset>();
        builder.Services.Configure<DistillOptions>(builder.Configuration.GetSection(DistillOptions.SectionName));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IDistillClock, DistillClock>();
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        try
        {
            Console.WriteLine($"Database: {DatabaseName(builder.Configuration)}");
            var reset = scope.ServiceProvider.GetRequiredService<OwnerReset>();
            var clock = scope.ServiceProvider.GetRequiredService<IDistillClock>();
            if (!IsConfirmed(args))
            {
                var exists = await reset.OwnerExistsAsync(CancellationToken.None);
                Console.WriteLine(exists
                    ? $"An owner exists. Run again with {ConfirmSwitch} to remove the password, the authenticator, the recovery codes and every session, and to lift every lock."
                    : "No owner exists; the next start asks for the setup.");
                return SucceededExitCode;
            }

            var existed = await reset.ResetAsync(clock.UtcNow, CancellationToken.None);
            Console.WriteLine(existed ? "The owner was removed and every lock lifted." : "No owner existed; every lock was lifted.");
            Console.WriteLine($"Restart Distill now. In the internet mode the start writes a new setup code to the log and to {SetupCodePath(builder.Configuration)}.");
            return SucceededExitCode;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Console.Error.WriteLine($"The reset failed ({exception.GetType().Name}); nothing was changed.");
            return FailedExitCode;
        }
    }

    private static string DatabaseName(IConfiguration configuration)
    {
        var connection = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString(DistillDatabaseSetup.ConnectionStringName));
        return $"{connection.Database} on {connection.Host}";
    }

    private static string SetupCodePath(IConfiguration configuration) =>
        (configuration.GetSection(DeploymentOptions.SectionName).Get<DeploymentOptions>() ?? new DeploymentOptions())
            .ResolveSetupCodePath(DataProtectionSetup.ResolveKeyRingPath(configuration[DataProtectionSetup.KeyRingPathKey]));
}
