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
/// saving a key in the AI settings. Any argument that is the switch, or starts with it and "=", counts as a request, so the web server
/// never starts by mistake; only the switch as the first argument and the provider id as the second is carried out, every other form
/// prints the usage. A provider that needs no key is refused, and so is a preset whose endpoint differs from the preset's (the owner
/// or someone else changed it; it must be reset first), so the company's key never goes to an address nobody checked. It reads the
/// same configuration as the API (secret files included), never migrates, starts no background service and listens on no port. It
/// prints the provider id, the endpoint the key is sent to and the outcome, never the key; a failure names only the type of the
/// problem. Access to the server (the container) is the proof of authority.
/// </summary>
public static class AiKeyCommandLine
{
    public const string SetSwitch = "--set-ai-key";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const int UnknownProviderExitCode = 2;

    private const int ProviderArgumentCount = 2;
    private const int ProviderArgumentIndex = 1;
    private const char SwitchStart = '-';
    private const string SwitchValueSeparator = "=";
    private const string EntityFrameworkCategory = "Microsoft.EntityFrameworkCore";
    private const string Usage = "Usage: " + SetSwitch + " <providerId> as the first two arguments, the key as the first line of standard input.";
    private const string NoKeyMessage = "No key on standard input, or the key is too long; nothing was changed.";
    private const string NoAddress = "no address yet";

    /// <summary>True when any argument is <see cref="SetSwitch"/> or starts with it and "=".</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Any(IsSwitch);

    /// <param name="args">The command line arguments: the switch, the provider id, then configuration arguments</param>
    /// <param name="input">Supplies the key as its first line</param>
    /// <param name="output">Receives the outcome</param>
    /// <param name="error">Receives a failure</param>
    /// <returns>The exit code of the process</returns>
    public static async Task<int> RunAsync(string[] args, TextReader input, TextWriter output, TextWriter error)
    {
        if (!IsCarriedOut(args))
        {
            await error.WriteLineAsync(Usage);
            return FailedExitCode;
        }

        var providerId = args[ProviderArgumentIndex];
        var key = (await input.ReadLineAsync())?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > FieldLimits.SecretInputLength)
        {
            await error.WriteLineAsync(NoKeyMessage);
            return FailedExitCode;
        }

        try
        {
            await using var app = BuildHost(args.Skip(ProviderArgumentCount).ToArray());
            await using var scope = app.Services.CreateAsyncScope();
            return await StoreAsync(scope.ServiceProvider, providerId, key, output, error);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"Storing the key failed ({exception.GetType().Name}); nothing was changed.");
            return FailedExitCode;
        }
    }

    private static string NoProviderMessage(string providerId) => $"No provider {providerId}; nothing was changed.";

    private static bool IsSwitch(string argument) =>
        string.Equals(argument, SetSwitch, StringComparison.Ordinal)
        || argument.StartsWith(SetSwitch + SwitchValueSeparator, StringComparison.Ordinal);

    private static bool IsCarriedOut(string[] args) =>
        args.Length >= ProviderArgumentCount
        && string.Equals(args[0], SetSwitch, StringComparison.Ordinal)
        && !args[ProviderArgumentIndex].StartsWith(SwitchStart)
        && !args.Skip(ProviderArgumentCount).Any(IsSwitch);

    private static WebApplication BuildHost(string[] configurationArguments)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = configurationArguments });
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
        return builder.Build();
    }

    private static async Task<int> StoreAsync(
        IServiceProvider services, string providerId, string key, TextWriter output, TextWriter error)
    {
        var provider = await services.GetRequiredService<ILlmSettingsRepository>().FindProviderAsync(providerId, CancellationToken.None);
        if (provider is null)
        {
            await error.WriteLineAsync(NoProviderMessage(providerId));
            return UnknownProviderExitCode;
        }

        if (!provider.RequiresApiKey)
        {
            await error.WriteLineAsync($"The provider {providerId} needs no key; nothing was changed.");
            return FailedExitCode;
        }

        var presetBaseUrl = LlmProviderPresetSeeder.PresetBaseUrl(providerId);
        if (presetBaseUrl is not null && !string.Equals(provider.BaseUrl, presetBaseUrl, StringComparison.Ordinal))
        {
            await error.WriteLineAsync(
                $"The endpoint of the provider {providerId} ({provider.BaseUrl ?? NoAddress}) differs from the preset ({presetBaseUrl}); reset it to the preset first. Nothing was changed.");
            return FailedExitCode;
        }

        var result = await services.GetRequiredService<UpdateLlmProviderCommandHandler>().Handle(
            new UpdateLlmProviderCommand(
                providerId,
                new LlmProviderUpdateInput { ApiKey = key, IsEnabled = true },
                new SignInDevice(DevicePlatform.Unknown, DeviceBrowser.Other, null),
                null),
            CancellationToken.None);
        switch (result)
        {
            case UpdateLlmProviderResult.Updated:
                await output.WriteLineAsync(
                    $"The key of {providerId} is stored and the provider is switched on; it is sent to {provider.BaseUrl ?? NoAddress}.");
                return SucceededExitCode;
            case UpdateLlmProviderResult.UnknownProvider:
                await error.WriteLineAsync(NoProviderMessage(providerId));
                return UnknownProviderExitCode;
            default:
                await error.WriteLineAsync($"The provider {providerId} refused the change ({result}); nothing was changed.");
                return FailedExitCode;
        }
    }
}
