// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Stores the key of one AI provider from the server's command line, the way the operator of a company server distributes the
/// company's key into every instance: <c>Klacks.Distill.Api --set-ai-key &lt;providerId&gt;</c> reads the key as the first line of
/// standard input (never an argument), stores it encrypted with this installation's key ring and switches the provider on, exactly like
/// saving a key in the AI settings. It reads the same configuration as the API (secret files included), never migrates, starts no
/// background service and listens on no port. It prints the provider id and the outcome, never the key. Access to the server (the
/// container) is the proof of authority.
/// </summary>
public static class AiKeyCommandLine
{
    public const string SetSwitch = "--set-ai-key";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const int UnknownProviderExitCode = 2;

    private const int ProviderArgumentCount = 2;
    private const char SwitchStart = '-';
    private const string EntityFrameworkCategory = "Microsoft.EntityFrameworkCore";

    /// <summary>True only when the first argument is exactly <see cref="SetSwitch"/>.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], SetSwitch, StringComparison.Ordinal);

    /// <param name="args">The command line arguments: the switch, the provider id, then configuration arguments</param>
    /// <param name="input">Supplies the key as its first line</param>
    /// <param name="output">Receives the outcome</param>
    /// <param name="error">Receives a failure</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(string[] args, TextReader input, TextWriter output, TextWriter error)
    {
        if (args.Length < ProviderArgumentCount || args[1].StartsWith(SwitchStart))
        {
            await error.WriteLineAsync($"Usage: {SetSwitch} <providerId>, the key as the first line of standard input.");
            return FailedExitCode;
        }

        var providerId = args[1];
        var key = (await input.ReadLineAsync())?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > FieldLimits.SecretInputLength)
        {
            await error.WriteLineAsync("No key on standard input, or the key is too long; nothing was changed.");
            return FailedExitCode;
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args.Skip(ProviderArgumentCount).ToArray() });
        builder.Configuration.AddDistillSecretFiles();
        builder.Logging.AddFilter(EntityFrameworkCategory, LogLevel.Warning);
        builder.Services.AddDistillDatabase(builder.Configuration);
        builder.Services.AddDistillDataProtection(builder.Configuration);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        builder.Services.AddScoped<ILlmSettingsRepository, LlmSettingsRepository>();
        builder.Services.AddScoped<ISignInEventRepository, SignInEventRepository>();
        builder.Services.AddScoped<SignInEventRecorder>();
        builder.Services.AddScoped<UpdateLlmProviderCommandHandler>();
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        try
        {
            var handler = scope.ServiceProvider.GetRequiredService<UpdateLlmProviderCommandHandler>();
            var result = await handler.Handle(
                new UpdateLlmProviderCommand(
                    providerId,
                    new LlmProviderUpdateInput { ApiKey = key, IsEnabled = true },
                    new SignInDevice(DevicePlatform.Unknown, DeviceBrowser.Other, null),
                    null),
                CancellationToken.None);
            switch (result)
            {
                case UpdateLlmProviderResult.Updated:
                    await output.WriteLineAsync($"The key of {providerId} is stored and the provider is switched on.");
                    return SucceededExitCode;
                case UpdateLlmProviderResult.UnknownProvider:
                    await error.WriteLineAsync($"No provider {providerId}; nothing was changed.");
                    return UnknownProviderExitCode;
                default:
                    await error.WriteLineAsync($"The provider {providerId} refused the change ({result}); nothing was changed.");
                    return FailedExitCode;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"Storing the key failed ({exception.GetType().Name}); nothing was changed.");
            return FailedExitCode;
        }
    }
}
