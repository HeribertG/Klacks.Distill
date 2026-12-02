// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts the device authorisation that renews the key of a stored Discourse account. An unknown account or one that is not a
/// Discourse account is refused before any forum is contacted. The stored host and the stored client id are used, never a value from
/// the request, so the forum replaces the old key of the same client (Discourse destroys the other keys of that client when the
/// owner approves). Log lines carry the account id and the result kind only.
/// </summary>
/// <param name="repository">Reads the account</param>
/// <param name="authorisation">Starts the attempt</param>
/// <param name="logger">Logs the result kind and the account id</param>
public sealed class StartDiscourseRenewalCommandHandler(
    ISourceAccountRepository repository,
    IDiscourseAuthorisation authorisation,
    ILogger<StartDiscourseRenewalCommandHandler> logger) : IRequestHandler<StartDiscourseRenewalCommand, DiscourseAuthorisationStart>
{
    public async Task<DiscourseAuthorisationStart> Handle(StartDiscourseRenewalCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return new DiscourseAuthorisationStart(StartDiscourseAuthorisationResult.UnknownAccount);
        }

        if (!SourceAccountKinds.IsDiscourse(account))
        {
            return new DiscourseAuthorisationStart(StartDiscourseAuthorisationResult.NotDiscourseAccount);
        }

        var options = new DiscourseAuthorisationOptions(null, account.ProcessingMode, account.NotifyPreviewEnabled, account.IconKey);
        var start = await authorisation.StartAsync(account.Host, options, account.Id, account.ExternalTeamId, cancellationToken);
        if (start.Result != StartDiscourseAuthorisationResult.Started)
        {
            logger.LogWarning("Discourse renewal of source account {AccountId} was not started: {Result}", account.Id, start.Result);
        }

        return start;
    }
}
