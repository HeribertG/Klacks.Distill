// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Replaces the user token of a Slack account after checking that it belongs to the same workspace and Slack user. Its string form
/// shows the account id only, never the token.
/// </summary>
/// <param name="AccountId">Id of the Slack account</param>
/// <param name="UserToken">The new token as pasted; a secret, never logged or returned</param>
public sealed record RenewSlackTokenCommand(Guid AccountId, string UserToken) : IRequest<RenewSlackTokenOutcome>
{
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AccountId)).Append(Assignment).Append(AccountId);
        return true;
    }
}
