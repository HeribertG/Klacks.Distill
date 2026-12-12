// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the speech settings: the engine, the switch for spoken replies, the voice and the switches for the AI correction and the
/// local cleanup. The cleanup may be switched on while no cleanup service is configured; it then simply does nothing. The address of the speech service is not part
/// of them (it is configured), so choosing the local engine never fails. It is a partial update: only what the request names is
/// written (the engine always), so a request with the engine alone never turns the default of a switch or the voice into a stored
/// choice. A voice outside <see cref="SpeechVoiceIds.All"/> is refused and nothing is stored then. The time of the change is the UTC
/// system time, never the installation clock.
/// </summary>
/// <param name="repository">Stores the single settings row</param>
/// <param name="time">Names the time of the change</param>
public sealed class UpdateSpeechSettingsCommandHandler(ISpeechSettingsRepository repository, TimeProvider time)
    : IRequestHandler<UpdateSpeechSettingsCommand, UpdateSpeechSettingsResult>
{
    public async Task<UpdateSpeechSettingsResult> Handle(UpdateSpeechSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        if (input.ReplyVoice is not null && !SpeechVoiceIds.All.Contains(input.ReplyVoice, StringComparer.Ordinal))
        {
            return UpdateSpeechSettingsResult.ReplyVoiceNotAllowed;
        }

        await repository.SaveAsync(
            input.Engine!.Value, input.SpokenReplies, input.ReplyVoice, input.AiCorrection, input.Cleanup, time.GetUtcNow().UtcDateTime,
            cancellationToken);
        return UpdateSpeechSettingsResult.Updated;
    }
}
