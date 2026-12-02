// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tells whether the voice can be used now. Only the local engine with a stored address that passes the endpoint rule
/// (<see cref="LocalSpeechTarget"/>) is asked, with the stored key, whether it lists the voice model; every other state is
/// <see cref="SpeechFailureKind.NotConfigured"/>. The switch for spoken replies and the voice are always part of the answer (the
/// defaults when nothing is stored) and never decide whether the voice is ready.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="protector">Decrypts the access key</param>
/// <param name="client">Talks to the local speech service</param>
public sealed class GetVoiceStatusQueryHandler(ISpeechSettingsRepository repository, ISecretProtector protector, ILocalTtsClient client)
    : IRequestHandler<GetVoiceStatusQuery, VoiceStatus>
{
    public async Task<VoiceStatus> Handle(GetVoiceStatusQuery request, CancellationToken cancellationToken)
    {
        var settings = await repository.FindAsync(cancellationToken);
        var spokenReplies = settings?.SpokenReplies ?? true;
        var voice = settings?.ReplyVoice ?? SpeechVoiceIds.Default;
        if (!LocalSpeechTarget.IsUsable(settings) || !LocalSpeechTarget.TryReadKey(settings!, protector, out var apiKey))
        {
            return new VoiceStatus(false, SpeechFailureKind.NotConfigured, spokenReplies, voice);
        }

        var reason = await client.CheckVoiceInstalledAsync(settings!.LocalSttUrl!, apiKey, cancellationToken);
        return new VoiceStatus(reason is null, reason, spokenReplies, voice);
    }
}
