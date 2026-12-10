// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the source accounts of every kind without their secrets, with the effective processing mode and, for a Microsoft mailbox
/// only, the state of its open links in Outlook (every other account lists as not set up).
/// </summary>
/// <param name="repository">Reads the accounts</param>
public sealed class ListSourceAccountsQueryHandler(ISourceAccountRepository repository)
    : IRequestHandler<ListSourceAccountsQuery, List<SourceAccountSummary>>
{
    public async Task<List<SourceAccountSummary>> Handle(ListSourceAccountsQuery request, CancellationToken cancellationToken)
    {
        var accounts = await repository.ListAsync(cancellationToken);
        return accounts
            .Select(account => new SourceAccountSummary(
                account.Id, account.DisplayName, account.Host, account.UserName, account.Folder,
                account.IsEnabled, account.LastSyncUtc, account.LastError, account.AuthKind, account.NeedsSignIn,
                account.Kind,
                SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode),
                SourceProcessingRules.AllowsAi(account.Kind),
                account.NotifyPreviewEnabled,
                account.IncludeBotMessages,
                AccountIconKeys.OrNull(account.IconKey),
                SourceAccountKinds.IsMicrosoftMailbox(account) ? account.MailOpenLinkState : MailOpenLinkState.NotSetUp,
                account.StepBackWhenRead,
                SourceAccountKinds.IsMicrosoftMailbox(account) && account.MailOpenLinksDeclined,
                account.Port,
                account.UseSsl,
                account.StepBackWhenAnswered))
            .ToList();
    }
}
