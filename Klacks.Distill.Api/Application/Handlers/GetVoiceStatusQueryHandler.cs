// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tells whether the voice can be used now. With the local engine (stored, or the default when nothing is stored) the configured
/// speech service is asked whether it lists the voice model; with speech switched off the answer is
/// <see cref="SpeechFailureKind.NotConfigured"/>. The switch for spoken replies and the voice that apply are always part of the
/// answer and never decide whether the voice is ready, and so is the state of the automatic installation of the speech models; while
/// it runs or after it failed, a missing voice or a refusal is reported as <see cref="SpeechFailureKind.ModelsInstalling"/> or
/// <see cref="SpeechFailureKind.ModelsInstallRetrying"/>.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the local speech service</param>
/// <param name="models">Where the automatic installation of the speech models stands</param>
public sealed class GetVoiceStatusQueryHandler(
    ISpeechSettingsRepository repository, LocalSpeechTarget target, ILocalTtsClient client, SpeechModelInstallStatus models)
    : IRequestHandler<GetVoiceStatusQuery, VoiceStatus>
{
    public async Task<VoiceStatus> Handle(GetVoiceStatusQuery request, CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            return new VoiceStatus(false, SpeechFailureKind.NotConfigured, settings.SpokenReplies, settings.ReplyVoice, models.Current);
        }

        var reason = await client.CheckVoiceInstalledAsync(target.Address, cancellationToken);
        return new VoiceStatus(
            reason is null, reason is { } kind ? models.Explain(kind) : null, settings.SpokenReplies, settings.ReplyVoice, models.Current);
    }
}
