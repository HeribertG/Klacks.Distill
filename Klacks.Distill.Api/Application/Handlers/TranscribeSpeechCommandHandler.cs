// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Turns one recording into text with the local speech service. Without the local engine and a stored address the result is
/// <see cref="SpeechFailureKind.NotConfigured"/> and nothing is sent; a stored key that cannot be decrypted counts the same (the owner
/// enters it again). The key is decrypted only for the call. The text that comes back is cleaned like an untrusted name
/// (<see cref="TextSanitizer.CleanName"/>: control and bidirectional characters out, one line) and cut to
/// <see cref="SpeechRules.MaxTextLength"/>; a failure of the service passes through as its kind. The audio is never stored or logged.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="protector">Decrypts the access key</param>
/// <param name="client">Talks to the local speech service</param>
public sealed class TranscribeSpeechCommandHandler(ISpeechSettingsRepository repository, ISecretProtector protector, ILocalSttClient client)
    : IRequestHandler<TranscribeSpeechCommand, SpeechTranscriptionResult>
{
    public async Task<SpeechTranscriptionResult> Handle(TranscribeSpeechCommand request, CancellationToken cancellationToken)
    {
        var settings = await repository.FindAsync(cancellationToken);
        if (settings is null || settings.Engine != SpeechEngine.LocalStt || string.IsNullOrEmpty(settings.LocalSttUrl))
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.NotConfigured);
        }

        string? apiKey = null;
        if (!string.IsNullOrEmpty(settings.ProtectedApiKey))
        {
            try
            {
                apiKey = protector.Unprotect(settings.ProtectedApiKey);
            }
            catch (CryptographicException)
            {
                return SpeechTranscriptionResult.Failed(SpeechFailureKind.NotConfigured);
            }
        }

        var result = await client.TranscribeAsync(settings.LocalSttUrl, apiKey, request.Wav, request.Language, cancellationToken);
        return result.Failure is null
            ? SpeechTranscriptionResult.Transcribed(TextSanitizer.CleanName(result.Text, SpeechRules.MaxTextLength))
            : result;
    }
}
