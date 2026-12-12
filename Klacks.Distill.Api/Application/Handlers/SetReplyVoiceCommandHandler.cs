// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the voice that reads the answers and nothing else: a stored row gets only this column; without one a row is stored
/// with the engine of <see cref="LocalSpeechTarget"/> and the new voice, the switch left unset so its default keeps applying. A voice outside <see cref="SpeechVoiceIds.All"/> is refused with an
/// exception, nothing is written then. The time of the change is the UTC system time.
/// </summary>
/// <param name="repository">Reads and writes the single speech settings row</param>
/// <param name="target">Supplies the defaults</param>
/// <param name="time">Names the time of the change</param>
public sealed class SetReplyVoiceCommandHandler(ISpeechSettingsRepository repository, LocalSpeechTarget target, TimeProvider time)
    : IRequestHandler<SetReplyVoiceCommand, string>
{
    public async Task<string> Handle(SetReplyVoiceCommand request, CancellationToken cancellationToken)
    {
        if (!SpeechVoiceIds.All.Contains(request.ReplyVoice, StringComparer.Ordinal))
        {
            throw new ArgumentException("The voice is not one of the offered voices.", nameof(request));
        }

        var current = target.Resolve(await repository.FindAsync(cancellationToken));
        var now = time.GetUtcNow().UtcDateTime;
        if (!await repository.UpdateReplyVoiceAsync(request.ReplyVoice, now, cancellationToken))
        {
            await repository.SaveAsync(current.Engine, null, request.ReplyVoice, null, null, now, cancellationToken);
        }

        return current.ReplyVoice;
    }
}
