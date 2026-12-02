// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Switches spoken replies on or off and changes nothing else: a stored row gets only this column; without one the defaults of
/// <see cref="LocalSpeechTarget"/> are stored with the new switch. The time of the change is the UTC system time.
/// </summary>
/// <param name="repository">Reads and writes the single speech settings row</param>
/// <param name="target">Supplies the defaults</param>
/// <param name="time">Names the time of the change</param>
public sealed class SetSpokenRepliesCommandHandler(ISpeechSettingsRepository repository, LocalSpeechTarget target, TimeProvider time)
    : IRequestHandler<SetSpokenRepliesCommand, bool>
{
    public async Task<bool> Handle(SetSpokenRepliesCommand request, CancellationToken cancellationToken)
    {
        var current = target.Resolve(await repository.FindAsync(cancellationToken));
        var now = time.GetUtcNow().UtcDateTime;
        if (!await repository.UpdateSpokenRepliesAsync(request.SpokenReplies, now, cancellationToken))
        {
            await repository.SaveAsync(current.Engine, request.SpokenReplies, current.ReplyVoice, now, cancellationToken);
        }

        return current.SpokenReplies;
    }
}
