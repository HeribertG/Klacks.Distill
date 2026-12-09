// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// One pass of the automatic installation of the speech models: with speech switched off nothing is asked and the state is
/// <see cref="SpeechModelInstallState.NotNeeded"/>; otherwise the local speech service at the configured address is asked which
/// models it has, and every missing one of <see cref="SpeechModelIds.All"/> is installed in that order, one after the other. The
/// state in <see cref="SpeechModelInstallStatus"/> follows each step; the pass ends at the first failure with
/// <see cref="SpeechModelInstallState.FailedWillRetry"/> (the caller waits and tries again). Only the model id and the kind of a
/// failure are logged, never the address or the key.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Lists and installs the models of the speech service</param>
/// <param name="status">Receives the state of each step</param>
/// <param name="logger">Receives the start, the success and the failure of an installation</param>
public sealed class SpeechModelInstaller(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    ILocalSpeechModelsClient client,
    SpeechModelInstallStatus status,
    ILogger<SpeechModelInstaller> logger)
{
    public async Task<SpeechModelInstallState> RunOnceAsync(CancellationToken cancellationToken)
    {
        if (target.Resolve(await repository.FindAsync(cancellationToken)).Engine != SpeechEngine.LocalStt)
        {
            return Report(SpeechModelInstallState.NotNeeded);
        }

        var installed = await client.ListInstalledAsync(target.Address, cancellationToken);
        if (installed is null)
        {
            logger.LogInformation("The local speech service did not list its models; Distill tries again later");
            return Report(SpeechModelInstallState.FailedWillRetry);
        }

        foreach (var modelId in SpeechModelIds.All.Where(id => !installed.Contains(id)))
        {
            Report(SpeechModelInstallState.Installing);
            logger.LogInformation("Installing the speech model {ModelId}", modelId);
            var failure = await client.InstallAsync(target.Address, modelId, cancellationToken);
            if (failure is { } kind)
            {
                logger.LogWarning("The speech model {ModelId} could not be installed ({Kind}); Distill tries again later", modelId, kind);
                return Report(SpeechModelInstallState.FailedWillRetry);
            }

            logger.LogInformation("The speech model {ModelId} is installed", modelId);
        }

        return Report(SpeechModelInstallState.Ready);
    }

    private SpeechModelInstallState Report(SpeechModelInstallState state)
    {
        status.Set(state);
        return state;
    }
}
