// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the speech settings: the engine, the switch for spoken replies and the voice. The address of the speech service is not part
/// of them (it is configured), so choosing the local engine never fails. The switch and the voice are kept when left out (null), and
/// without a stored row the defaults of <see cref="LocalSpeechTarget"/> are kept; a voice outside <see cref="SpeechVoiceIds.All"/> is
/// refused and nothing is stored then. The time of the change is the UTC system time, never the installation clock.
/// </summary>
/// <param name="repository">Reads and stores the single settings row</param>
/// <param name="target">Supplies the defaults</param>
/// <param name="time">Names the time of the change</param>
public sealed class UpdateSpeechSettingsCommandHandler(ISpeechSettingsRepository repository, LocalSpeechTarget target, TimeProvider time)
    : IRequestHandler<UpdateSpeechSettingsCommand, UpdateSpeechSettingsResult>
{
    public async Task<UpdateSpeechSettingsResult> Handle(UpdateSpeechSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        if (input.ReplyVoice is not null && !SpeechVoiceIds.All.Contains(input.ReplyVoice, StringComparer.Ordinal))
        {
            return UpdateSpeechSettingsResult.ReplyVoiceNotAllowed;
        }

        var current = target.Resolve(await repository.FindAsync(cancellationToken));
        await repository.SaveAsync(
            input.Engine!.Value,
            input.SpokenReplies ?? current.SpokenReplies,
            input.ReplyVoice ?? current.ReplyVoice,
            time.GetUtcNow().UtcDateTime,
            cancellationToken);
        return UpdateSpeechSettingsResult.Updated;
    }
}
