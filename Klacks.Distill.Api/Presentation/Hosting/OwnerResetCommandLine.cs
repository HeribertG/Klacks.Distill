// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Security;
using Npgsql;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// The reset of every way in from the server's command line (login design §7.1, the Linux counterpart of <c>reset-password.ps1</c>):
/// <c>Klacks.Distill.Api --reset-owner</c> only tells whether an owner exists, <c>--reset-owner --confirm</c> runs <see cref="OwnerReset"/>,
/// <c>--reset-owner --confirm --clear-recipient</c> removes the notification recipient as well. Both say which settings a reset keeps and
/// should be checked (recipient, AI providers, accounts).
/// It runs only when the first argument is exactly <see cref="ResetSwitch"/>; it reads the same configuration as the API (so the same
/// database), but never migrates, starts a background service or listens on a port. Access to the server is the proof of ownership.
/// It first names the database and its host (never a password); nothing it prints names a password or a code. A confirmed reset first
/// deletes the setup code file (<see cref="SetupCodeFile.TryDelete"/>), so the next start of the internet mode makes a new code and an older
/// setup link stops working; when the file cannot be deleted nothing is reset (fail-closed). It names that file.
/// </summary>
public static class OwnerResetCommandLine
{
    public const string ResetSwitch = "--reset-owner";
    public const string ConfirmSwitch = "--confirm";
    public const string ClearRecipientSwitch = "--clear-recipient";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;

    private const string EntityFrameworkCategory = "Microsoft.EntityFrameworkCore";

    private const string KeptSettingsNotice =
        "A reset keeps every setting. After the new setup check what a stranger who was signed in may have changed: the notification recipient (Settings, Notifications), the AI providers and their addresses (Settings, AI), the accounts and the MCP settings.";

    /// <summary>True only when the first argument is exactly <see cref="ResetSwitch"/>.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], ResetSwitch, StringComparison.Ordinal);

    /// <summary>True when <see cref="ConfirmSwitch"/> is the second argument, right after the reset switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsConfirmed(string[] args) => args.Length > 1 && string.Equals(args[1], ConfirmSwitch, StringComparison.Ordinal);

    /// <summary>True when <see cref="ClearRecipientSwitch"/> comes right after the confirmation.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsClearRecipient(string[] args) =>
        IsConfirmed(args) && args.Length > 2 && string.Equals(args[2], ClearRecipientSwitch, StringComparison.Ordinal);

    /// <summary>The arguments the configuration reads: all after the reset switch, its confirmation and the recipient switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static string[] ConfigurationArguments(string[] args) =>
        args.Skip(IsClearRecipient(args) ? 3 : IsConfirmed(args) ? 2 : 1).ToArray();

    /// <param name="args">The command line arguments, the reset switch first</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = ConfigurationArguments(args) });
        builder.Configuration.AddDistillSecretFiles();
        builder.Logging.AddFilter(EntityFrameworkCategory, LogLevel.Warning);
        builder.Services.AddDistillDatabase(builder.Configuration);
        builder.Services.AddScoped<OwnerReset>();
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        try
        {
            Console.WriteLine($"Database: {DatabaseName(builder.Configuration)}");
            var reset = scope.ServiceProvider.GetRequiredService<OwnerReset>();
            if (!IsConfirmed(args))
            {
                var exists = await reset.OwnerExistsAsync(CancellationToken.None);
                Console.WriteLine(exists
                    ? $"An owner exists. Run again with {ConfirmSwitch} to remove the password, the authenticator, the recovery codes, the passkeys and every session, and to lift every lock; add {ClearRecipientSwitch} after it to remove the notification recipient (bot and chat) as well."
                    : "No owner exists; the next start asks for the setup.");
                Console.WriteLine(KeptSettingsNotice);
                return SucceededExitCode;
            }

            var codeFile = SetupCodePath(builder.Configuration);
            if (!SetupCodeFile.TryDelete(codeFile))
            {
                Console.Error.WriteLine($"The old setup code file could not be deleted, so nothing was reset; delete it by hand and run the reset again: {codeFile}");
                return FailedExitCode;
            }

            var clearRecipient = IsClearRecipient(args);
            var existed = await reset.ResetAsync(TimeProvider.System.GetUtcNow().UtcDateTime, clearRecipient, CancellationToken.None);
            Console.WriteLine(existed ? "The owner was removed and every lock lifted." : "No owner existed; every lock was lifted.");
            Console.WriteLine(clearRecipient
                ? "The notification recipient was removed; pair your own bot and chat again after the setup."
                : $"The notification recipient was kept ({ClearRecipientSwitch} removes it).");
            Console.WriteLine(KeptSettingsNotice);
            Console.WriteLine($"Restart Distill now. In the internet mode the start writes a new setup code to {codeFile}; on a Linux server `sudo {SetupCodeRules.LinkCommand}` then shows the setup link.");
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
