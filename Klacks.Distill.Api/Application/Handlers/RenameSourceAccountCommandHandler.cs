// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores a new display name for an account of any kind. The name is cleaned by <see cref="AccountDisplayNameRule"/>, the rule that
/// also cleans a Slack account's name on create; a name that is empty after cleaning is refused before the database is asked. Only
/// the name column is written. Notes and lists resolve the name from the account, so they show the new name at once. Nothing is logged.
/// </summary>
/// <param name="repository">Writes the name</param>
public sealed class RenameSourceAccountCommandHandler(ISourceAccountRepository repository)
    : IRequestHandler<RenameSourceAccountCommand, RenameSourceAccountResult>
{
    public async Task<RenameSourceAccountResult> Handle(RenameSourceAccountCommand request, CancellationToken cancellationToken)
    {
        var name = AccountDisplayNameRule.Normalize(request.DisplayName);
        if (name.Length == 0)
        {
            return RenameSourceAccountResult.InvalidName;
        }

        var saved = await repository.SaveDisplayNameAsync(request.AccountId, name, cancellationToken);
        return saved ? RenameSourceAccountResult.Renamed : RenameSourceAccountResult.UnknownAccount;
    }
}
