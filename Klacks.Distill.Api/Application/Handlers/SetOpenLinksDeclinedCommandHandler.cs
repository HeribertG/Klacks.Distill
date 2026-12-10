// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the owner's "do not ask again" for the open links in Outlook of a Microsoft mailbox. Only that column is written; the
/// open-link state, the sign-in and the notes stay. No request goes to Microsoft and no permission changes: with the choice set, a
/// note whose open links are not enabled opens Outlook on the web at the inbox. Any other kind of account is refused. Nothing is logged.
/// </summary>
/// <param name="repository">Reads the account and writes the choice</param>
public sealed class SetOpenLinksDeclinedCommandHandler(ISourceAccountRepository repository)
    : IRequestHandler<SetOpenLinksDeclinedCommand, SetOpenLinksDeclinedResult>
{
    public async Task<SetOpenLinksDeclinedResult> Handle(SetOpenLinksDeclinedCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return SetOpenLinksDeclinedResult.UnknownAccount;
        }

        if (!SourceAccountKinds.IsMicrosoftMailbox(account))
        {
            return SetOpenLinksDeclinedResult.NotMicrosoftMailbox;
        }

        return await repository.SaveOpenLinksDeclinedAsync(request.AccountId, request.Declined, cancellationToken)
            ? SetOpenLinksDeclinedResult.Changed
            : SetOpenLinksDeclinedResult.UnknownAccount;
    }
}
