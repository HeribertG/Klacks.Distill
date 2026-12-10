// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Proposes the mailbox settings of an address. A Microsoft consumer domain and a domain of the built-in provider table are answered
/// without any network access. Only for any other domain the mail exchanger (MX) records of the domain are read through the system's
/// DNS resolvers (owner finding F19, 2026-12-10: the guess <c>imap.&lt;domain&gt;</c> can point at an unrelated server); a known
/// exchanger replaces the guess, otherwise the guess stays, marked as one. Only the domain is looked up, never the address, and the log
/// line names only the outcome kind and source, never the address or the domain.
/// </summary>
/// <param name="options">Whether the Microsoft sign-in is configured</param>
/// <param name="exchangers">Reads the mail exchanger records of a domain</param>
/// <param name="logger">Logs the outcome kind</param>
public sealed class ProposeMailboxSettingsQueryHandler(
    IOptions<MicrosoftSignInOptions> options,
    IMailExchangerLookup exchangers,
    ILogger<ProposeMailboxSettingsQueryHandler> logger) : IRequestHandler<ProposeMailboxSettingsQuery, MailboxProposal?>
{
    private const string RefusedOutcome = "Refused";

    public async Task<MailboxProposal?> Handle(ProposeMailboxSettingsQuery request, CancellationToken cancellationToken)
    {
        var proposal = MailboxSettingsProposer.Propose(request.Address, options.Value.IsConfigured);
        if (proposal is null)
        {
            logger.LogInformation("Mailbox settings proposal: {Outcome}", RefusedOutcome);
            return null;
        }

        if (proposal.Source == MailboxProposalSource.Derived)
        {
            proposal = MailboxSettingsProposer.FromExchangers(proposal, await exchangers.LookupAsync(proposal.Domain, cancellationToken));
        }

        logger.LogInformation("Mailbox settings proposal: {Kind} {Source}", proposal.Kind, proposal.Source);
        return proposal;
    }
}
