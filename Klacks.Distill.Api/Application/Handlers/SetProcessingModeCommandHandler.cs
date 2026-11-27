// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the processing mode (and optionally the preview switch and the switch for messages from bots and apps) of a chat account;
/// a switch left out keeps its stored value. The handler reads the account's kind itself,
/// because the repository answers "not stored" alike for an unknown account and a refused mode: a mail account offers no choice, and
/// <c>Distill</c> is refused for a kind whose terms forbid AI (<see cref="SourceProcessingRules"/>). The change applies from the
/// next pass; stored references keep their AI flag. Nothing is logged.
/// </summary>
/// <param name="repository">Reads the account and stores the mode</param>
public sealed class SetProcessingModeCommandHandler(ISourceAccountRepository repository)
    : IRequestHandler<SetProcessingModeCommand, SetProcessingModeResult>
{
    public async Task<SetProcessingModeResult> Handle(SetProcessingModeCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return SetProcessingModeResult.UnknownAccount;
        }

        if (!SourceProcessingRules.AllowsModeChoice(account.Kind)
            || (request.Mode == SourceProcessingMode.Distill && !SourceProcessingRules.AllowsAi(account.Kind)))
        {
            return SetProcessingModeResult.NotAllowed;
        }

        var saved = await repository.SaveProcessingModeAsync(
            account.Id, request.Mode, request.NotifyPreviewEnabled ?? account.NotifyPreviewEnabled,
            request.IncludeBotMessages ?? account.IncludeBotMessages, cancellationToken);
        return saved ? SetProcessingModeResult.Changed : SetProcessingModeResult.UnknownAccount;
    }
}
