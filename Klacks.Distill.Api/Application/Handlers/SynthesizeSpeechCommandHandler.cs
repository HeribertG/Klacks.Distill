// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Speaks one sentence with the local voice at the configured address (<see cref="LocalSpeechTarget"/>). With speech switched off
/// the result is <see cref="SpeechFailureKind.NotConfigured"/> and nothing is sent; without a stored row the local engine applies.
/// The switch for spoken replies does not matter here: it only decides whether the web UI reads answers by itself. The text is
/// prepared first (<see cref="SpokenTextPreparer"/>: markdown and pseudonym tokens out); when nothing speakable is left nothing is sent
/// either and the result says so; a prepared text over <see cref="SpeechSynthesisRules.MaxPreparedChars"/> is refused as too long.
/// The voice that applies is used; a failure of the service passes through as its kind, explained by the state of the automatic model
/// installation (<see cref="SpeechModelInstallStatus.Explain"/>). The text and the audio are never stored or logged.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the local speech service</param>
/// <param name="models">Where the automatic installation of the speech models stands</param>
public sealed class SynthesizeSpeechCommandHandler(
    ISpeechSettingsRepository repository, LocalSpeechTarget target, ILocalTtsClient client, SpeechModelInstallStatus models)
    : IRequestHandler<SynthesizeSpeechCommand, SpeechSynthesisResult>
{
    public async Task<SpeechSynthesisResult> Handle(SynthesizeSpeechCommand request, CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            return SpeechSynthesisResult.Failed(SpeechFailureKind.NotConfigured);
        }

        var prepared = SpokenTextPreparer.Prepare(request.Text, request.Language);
        if (prepared is null)
        {
            return SpeechSynthesisResult.NothingToSpeak();
        }

        if (prepared.Length > SpeechSynthesisRules.MaxPreparedChars)
        {
            return SpeechSynthesisResult.TooLong();
        }

        var result = await client.SynthesizeAsync(target.Address, prepared, settings.ReplyVoice, request.Language, cancellationToken);
        return result.Failure is { } kind ? result with { Failure = models.Explain(kind) } : result;
    }
}
