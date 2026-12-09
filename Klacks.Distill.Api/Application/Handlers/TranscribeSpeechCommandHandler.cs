// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Turns one recording into text with the local speech service at the configured address (<see cref="LocalSpeechTarget"/>). With
/// speech switched off the result is <see cref="SpeechFailureKind.NotConfigured"/> and nothing is sent; without a stored row the
/// local engine applies. The text that comes back is cleaned like an untrusted name (<see cref="TextSanitizer.CleanName"/>: control
/// and bidirectional characters out, one line) and cut to <see cref="SpeechRules.MaxTextLength"/>; a failure of the service passes
/// through as its kind, explained by the state of the automatic model installation (<see cref="SpeechModelInstallStatus.Explain"/>).
/// The audio is never stored or logged.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the local speech service</param>
/// <param name="models">Where the automatic installation of the speech models stands</param>
public sealed class TranscribeSpeechCommandHandler(
    ISpeechSettingsRepository repository, LocalSpeechTarget target, ILocalSttClient client, SpeechModelInstallStatus models)
    : IRequestHandler<TranscribeSpeechCommand, SpeechTranscriptionResult>
{
    public async Task<SpeechTranscriptionResult> Handle(TranscribeSpeechCommand request, CancellationToken cancellationToken)
    {
        if (target.Resolve(await repository.FindAsync(cancellationToken)).Engine != SpeechEngine.LocalStt)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.NotConfigured);
        }

        var result = await client.TranscribeAsync(target.Address, request.Wav, request.Language, cancellationToken);
        return result.Failure is { } kind
            ? result with { Failure = models.Explain(kind) }
            : SpeechTranscriptionResult.Transcribed(TextSanitizer.CleanName(result.Text, SpeechRules.MaxTextLength));
    }
}
