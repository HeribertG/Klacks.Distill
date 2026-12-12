// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the speech settings that apply now: the stored ones, or the defaults of <see cref="LocalSpeechTarget"/> when nothing is
/// stored. The address of the speech service is never part of the answer; it is configured, not chosen. For the local cleanup it also
/// says whether a cleanup service is configured (<see cref="SpeechServiceOptions.NormalizedCleanupUrl"/>) and, only then, whether it
/// answers its health check, and whether the recent cleanups were often too slow.
/// </summary>
/// <param name="repository">Reads the single settings row</param>
/// <param name="target">Supplies the defaults</param>
/// <param name="options">The configured cleanup address</param>
/// <param name="cleanupClient">Asks the cleanup service for its health</param>
/// <param name="slowness">The recent time-outs of the cleanup</param>
public sealed class GetSpeechSettingsQueryHandler(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    IOptions<SpeechServiceOptions> options,
    ILocalCleanupClient cleanupClient,
    SpeechCleanupSlownessTally slowness)
    : IRequestHandler<GetSpeechSettingsQuery, SpeechSettingsSummary>
{
    public async Task<SpeechSettingsSummary> Handle(GetSpeechSettingsQuery request, CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        return new SpeechSettingsSummary(
            settings.Engine,
            settings.SpokenReplies,
            settings.ReplyVoice,
            settings.AiCorrection,
            settings.Cleanup,
            await CleanupServiceAsync(cancellationToken),
            slowness.OftenSlow);
    }

    private async Task<SpeechCleanupServiceState> CleanupServiceAsync(CancellationToken cancellationToken)
    {
        if (options.Value.NormalizedCleanupUrl is not { } serviceUrl)
        {
            return SpeechCleanupServiceState.NotConfigured;
        }

        return await cleanupClient.IsReadyAsync(serviceUrl, cancellationToken)
            ? SpeechCleanupServiceState.Ready
            : SpeechCleanupServiceState.Unreachable;
    }
}
