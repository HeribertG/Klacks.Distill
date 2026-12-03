// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Lists the source accounts with their display name, kind, switches, last sync, the code of the last error and the effective mode.
/// Host, user name, folder, icon and every secret are left out; a last error that is not a plain code is reported as "Other".
/// Read-only.
/// </summary>
/// <param name="accounts">The handler of the account list query</param>
public sealed class ListAccountsSkill(IRequestHandler<ListSourceAccountsQuery, List<SourceAccountSummary>> accounts) : IAssistantSkill
{
    private const string Text =
        "List the source accounts (mailboxes, Slack, Telegram, WhatsApp, Signal, Mastodon, Hacker News, Discourse forums, Misskey accounts) with display name, kind, whether they are read, the last sync, the last error code, whether they need a new sign-in, and their mode (Distill or NotifyOnly).";

    public string Name => AssistantSkillNames.ListAccounts;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Read;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var summaries = await accounts.Handle(new ListSourceAccountsQuery(), cancellationToken);
        IReadOnlyList<AssistantAccountItem> items = summaries
            .Select(account => new AssistantAccountItem(
                account.Id, account.DisplayName, account.Kind, account.IsEnabled, account.LastSyncUtc,
                AssistantAccountErrorRule.Normalize(account.LastError), account.NeedsSignIn, account.ProcessingMode))
            .ToList();
        return SkillResult.Ok(AssistantListResult<AssistantAccountItem>.Of(items), containsExternalContent: true);
    }
}
