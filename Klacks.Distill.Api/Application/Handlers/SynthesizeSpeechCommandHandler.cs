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
/// Speaks one sentence with the local voice. Without the local engine and a stored address, or with an address the endpoint rule
/// refuses now (<see cref="LocalSpeechTarget"/>), the result is <see cref="SpeechFailureKind.NotConfigured"/> and nothing is sent; a
/// stored key that cannot be decrypted counts the same. The switch for spoken replies does not matter here: it only decides whether
/// the web UI reads answers by itself. The text is prepared first (<see cref="SpokenTextPreparer"/>: markdown and pseudonym tokens
/// out); when nothing speakable is left nothing is sent either and the result says so; a prepared text over
/// <see cref="SpeechSynthesisRules.MaxPreparedChars"/> is refused as too long. The stored voice is used; a failure of the
/// service passes through as its kind. The text and the audio are never stored or logged.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="protector">Decrypts the access key</param>
/// <param name="client">Talks to the local speech service</param>
public sealed class SynthesizeSpeechCommandHandler(ISpeechSettingsRepository repository, ISecretProtector protector, ILocalTtsClient client)
    : IRequestHandler<SynthesizeSpeechCommand, SpeechSynthesisResult>
{
    public async Task<SpeechSynthesisResult> Handle(SynthesizeSpeechCommand request, CancellationToken cancellationToken)
    {
        var settings = await repository.FindAsync(cancellationToken);
        if (!LocalSpeechTarget.IsUsable(settings) || !LocalSpeechTarget.TryReadKey(settings!, protector, out var apiKey))
        {
            return SpeechSynthesisResult.Failed(SpeechFailureKind.NotConfigured);
        }

        var prepared = SpokenTextPreparer.Prepare(request.Text, request.Language);
        if (prepared is null)
        {
            return SpeechSynthesisResult.NothingToSpeak();
        }

        return prepared.Length > SpeechSynthesisRules.MaxPreparedChars
            ? SpeechSynthesisResult.TooLong()
            : await client.SynthesizeAsync(settings!.LocalSttUrl!, apiKey, prepared, settings.ReplyVoice, request.Language, cancellationToken);
    }
}
