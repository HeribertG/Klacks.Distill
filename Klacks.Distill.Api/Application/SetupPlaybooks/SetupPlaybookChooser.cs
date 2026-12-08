// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Chooses the mail playbook for a proposal of the mailbox settings: a Microsoft proposal gets the Microsoft playbook, otherwise the
/// playbook that names the proposed provider, then the one that names the domain, and the generic mail playbook when none does.
/// </summary>
/// <param name="catalogue">The shipped setup playbooks</param>
public sealed class SetupPlaybookChooser(SetupPlaybookCatalogue catalogue)
{
    public SetupPlaybook ForProposal(MailboxProposalKind kind, string? providerName, string? domain)
    {
        if (kind == MailboxProposalKind.Microsoft)
        {
            return catalogue.Get(SetupPlaybookKeys.MailMicrosoft);
        }

        var mail = catalogue.All.Where(playbook => playbook.Kind == SourceKind.Imap).ToList();
        return mail.FirstOrDefault(playbook => providerName is not null && playbook.ProviderNames.Contains(providerName, StringComparer.Ordinal))
            ?? mail.FirstOrDefault(playbook => domain is not null && playbook.Domains.Contains(domain, StringComparer.OrdinalIgnoreCase))
            ?? catalogue.Get(SetupPlaybookKeys.MailGeneric);
    }
}
