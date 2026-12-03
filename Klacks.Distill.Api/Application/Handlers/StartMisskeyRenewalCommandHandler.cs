// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts the MiAuth authorisation that renews the token of a stored Misskey account. An unknown account or one that is not a
/// Misskey account is refused before any server is contacted. The stored host is used, never a value from the request. The old token
/// stays valid on the server until the owner removes it there. Log lines carry the account id and the result kind only.
/// </summary>
/// <param name="repository">Reads the account</param>
/// <param name="authorisation">Starts the attempt</param>
/// <param name="logger">Logs the result kind and the account id</param>
public sealed class StartMisskeyRenewalCommandHandler(
    ISourceAccountRepository repository,
    IMisskeyAuthorisation authorisation,
    ILogger<StartMisskeyRenewalCommandHandler> logger) : IRequestHandler<StartMisskeyRenewalCommand, MisskeyAuthorisationStart>
{
    public async Task<MisskeyAuthorisationStart> Handle(StartMisskeyRenewalCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.UnknownAccount);
        }

        if (!SourceAccountKinds.IsMisskey(account))
        {
            return new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.NotMisskeyAccount);
        }

        var options = new MisskeyAuthorisationOptions(null, account.ProcessingMode, account.NotifyPreviewEnabled, account.IconKey);
        var start = await authorisation.StartAsync(account.Host, options, account.Id, cancellationToken);
        if (start.Result != StartMisskeyAuthorisationResult.Started)
        {
            logger.LogWarning("Misskey renewal of source account {AccountId} was not started: {Result}", account.Id, start.Result);
        }

        return start;
    }
}
