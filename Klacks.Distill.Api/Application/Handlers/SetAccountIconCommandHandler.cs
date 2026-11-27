// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the icon key of an account of any kind, or clears it. A key that is not in <see cref="AccountIconKeys.All"/> is never
/// stored (validation refuses it at the edge; the handler does not rely on that). Only the icon column is written. Nothing is logged.
/// </summary>
/// <param name="repository">Writes the key</param>
public sealed class SetAccountIconCommandHandler(ISourceAccountRepository repository)
    : IRequestHandler<SetAccountIconCommand, SetAccountIconResult>
{
    public async Task<SetAccountIconResult> Handle(SetAccountIconCommand request, CancellationToken cancellationToken)
    {
        if (request.IconKey is not null && !AccountIconKeys.IsAllowed(request.IconKey))
        {
            return SetAccountIconResult.UnknownIcon;
        }

        var saved = await repository.SaveIconKeyAsync(request.AccountId, request.IconKey, cancellationToken);
        return saved ? SetAccountIconResult.Changed : SetAccountIconResult.UnknownAccount;
    }
}
