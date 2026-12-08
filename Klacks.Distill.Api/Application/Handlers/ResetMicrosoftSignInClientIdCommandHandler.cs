// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes the owner's own Microsoft application id, so the configured id applies again at once. The row is removed first and the
/// holder cleared second. Then the access tokens held in memory are dropped, because they were issued for the own id.
/// </summary>
/// <param name="repository">Removes the single row</param>
/// <param name="own">The holder every consumer of the settings reads</param>
/// <param name="mailboxTokens">The mailbox access tokens in memory</param>
/// <param name="graphTokens">The open-link access tokens in memory</param>
/// <param name="logger">Notes the change</param>
public sealed class ResetMicrosoftSignInClientIdCommandHandler(
    IMicrosoftSignInSettingRepository repository,
    MicrosoftSignInOverride own,
    IMicrosoftAccessTokenCache mailboxTokens,
    IMicrosoftGraphTokenCache graphTokens,
    ILogger<ResetMicrosoftSignInClientIdCommandHandler> logger)
    : IRequestHandler<ResetMicrosoftSignInClientIdCommand, bool>
{
    public async Task<bool> Handle(ResetMicrosoftSignInClientIdCommand request, CancellationToken cancellationToken)
    {
        await repository.ClearAsync(cancellationToken);
        own.Set(null);
        mailboxTokens.Clear();
        graphTokens.Clear();
        logger.LogInformation("The owner went back to the standard Microsoft application id");
        return true;
    }
}
