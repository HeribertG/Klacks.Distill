// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Proposes the mailbox settings of an address. No network access: nothing about the address leaves the machine, and the log line
/// names only the outcome kind, never the address.
/// </summary>
/// <param name="options">Whether the Microsoft sign-in is configured</param>
/// <param name="logger">Logs the outcome kind</param>
public sealed class ProposeMailboxSettingsQueryHandler(
    IOptions<MicrosoftSignInOptions> options,
    ILogger<ProposeMailboxSettingsQueryHandler> logger) : IRequestHandler<ProposeMailboxSettingsQuery, MailboxProposal?>
{
    private const string RefusedOutcome = "Refused";

    public Task<MailboxProposal?> Handle(ProposeMailboxSettingsQuery request, CancellationToken cancellationToken)
    {
        var proposal = MailboxSettingsProposer.Propose(request.Address, options.Value.IsConfigured);
        if (proposal is null)
        {
            logger.LogInformation("Mailbox settings proposal: {Outcome}", RefusedOutcome);
        }
        else
        {
            logger.LogInformation("Mailbox settings proposal: {Kind} {Source}", proposal.Kind, proposal.Source);
        }

        return Task.FromResult(proposal);
    }
}
