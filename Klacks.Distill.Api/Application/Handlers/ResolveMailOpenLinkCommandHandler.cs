// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Resolves the open link of one note at click time, from stored, validated parts only. A reference without a note, or one whose
/// account is gone, is not found. <see cref="NoteLinkResolver.LinkFor"/> decides whether the note may offer an open action at all
/// (decision D24): no link, or only the offer to set the open links up first, gives the refusal <see cref="NoteLinkResolver.RefusalFor"/>
/// names, without any call; a direct link
/// (Slack, Telegram, Gmail, webmail) is answered as it is. Only an on-request link (a Microsoft mail with open links enabled and a
/// stored Message-ID) goes on: the mailbox must not need a new sign-in, the Microsoft sign-in must be configured, the account's
/// lookup gate must be open and must count the attempt against the minute's budget (D20) before the Graph token is resolved, so a
/// failing or superseded token refresh also uses the budget and a reload loop cannot make Microsoft's login endpoint refresh more
/// than the budget allows; then one Graph token (cached or refreshed) and one Graph lookup by Message-ID (with several copies of the
/// mail the client picks the Inbox copy, else one outside Deleted Items, and asks Graph for those folder ids within the same
/// counted attempt). The <c>webLink</c>
/// is handed on only when <see cref="OutlookWebLinkRule"/> accepts it. A 403 from Graph marks the open links for renewal (checked
/// against the sign-in the refused token came from), a 401 drops the cached Graph token, a 429 closes the gate for its (capped) wait;
/// none of them touches the mailbox. Nothing is stored except what the token resolver stores. Log lines carry the reference id and
/// the kind only, never the Message-ID, the link or a token. While the retention purge is switched on, a note whose 90 days are over
/// is not found from that second on, as the note list no longer shows it, also before the next purge run has deleted it.
/// </summary>
/// <param name="messages">Reads the link source of the note (display data only, never model-facing)</param>
/// <param name="accounts">Reads the account of the note</param>
/// <param name="links">The one place that decides the note's link or refusal</param>
/// <param name="graphTokens">Gives the Graph token and records a renewal</param>
/// <param name="graph">Looks up the webLink</param>
/// <param name="lookupGate">Limits Graph lookups per account and holds a throttle</param>
/// <param name="timeProvider">Now, for the gate and the time at which a note counts as expired</param>
/// <param name="options">Whether the Microsoft sign-in is configured</param>
/// <param name="distillOptions">The purge switch</param>
/// <param name="logger">Logs by reference id and kind</param>
public sealed class ResolveMailOpenLinkCommandHandler(
    IMessageRepository messages,
    ISourceAccountRepository accounts,
    NoteLinkResolver links,
    IMicrosoftGraphTokenResolver graphTokens,
    IMicrosoftGraphMailClient graph,
    IGraphLookupGate lookupGate,
    TimeProvider timeProvider,
    IOptions<MicrosoftSignInOptions> options,
    IOptions<DistillOptions> distillOptions,
    ILogger<ResolveMailOpenLinkCommandHandler> logger) : IRequestHandler<ResolveMailOpenLinkCommand, ResolveMailOpenLinkOutcome>
{
    private const int MinRetryAfterSeconds = 1;

    public async Task<ResolveMailOpenLinkOutcome> Handle(ResolveMailOpenLinkCommand request, CancellationToken cancellationToken)
    {
        DateTime? hideExpiredAtUtc = distillOptions.Value.NotePurgeEnabled ? timeProvider.GetUtcNow().UtcDateTime : null;
        var sources = await messages.ListLinkSourcesAsync([request.MessageRefId], cancellationToken, hideExpiredAtUtc);
        if (!sources.TryGetValue(request.MessageRefId, out var source))
        {
            return ResolveMailOpenLinkOutcome.NotFound();
        }

        var link = links.LinkFor(source);
        if (link is null || link.Via == NoteOpenVia.SetUp)
        {
            return Refuse(request, links.RefusalFor(source));
        }

        if (link.Via == NoteOpenVia.Direct && link.Url is not null)
        {
            return ResolveMailOpenLinkOutcome.Resolved(link);
        }

        if (InternetMessageIdRule.Normalize(source.InternetMessageId) is not { } messageId)
        {
            return Refuse(request, MailOpenLinkRefusal.NoOpenLink);
        }

        var account = await accounts.FindAsync(source.AccountId, cancellationToken);
        if (account is null)
        {
            return ResolveMailOpenLinkOutcome.NotFound();
        }

        if (account.NeedsSignIn)
        {
            return Refuse(request, MailOpenLinkRefusal.MailboxNeedsSignIn);
        }

        if (!options.Value.IsConfigured)
        {
            return Refuse(request, MailOpenLinkRefusal.MicrosoftNotConfigured);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (lookupGate.ClosedForSeconds(account.Id, now) is { } waitSeconds)
        {
            return Refuse(request, MailOpenLinkRefusal.GraphThrottled, waitSeconds);
        }

        if (!lookupGate.TryEnter(account.Id, now))
        {
            return Refuse(request, MailOpenLinkRefusal.GraphThrottled, MailOpenLinkDefaults.LookupWindowSeconds);
        }

        var token = await graphTokens.ResolveAsync(account, cancellationToken);
        if (token.Status != GraphTokenStatus.Resolved || token.AccessToken is not { } accessToken)
        {
            return Refuse(request, token.Status switch
            {
                GraphTokenStatus.NeedsRenewal => MailOpenLinkRefusal.OpenLinksNeedRenewal,
                GraphTokenStatus.SignInRequired => MailOpenLinkRefusal.MailboxNeedsSignIn,
                GraphTokenStatus.NotConfigured => MailOpenLinkRefusal.MicrosoftNotConfigured,
                GraphTokenStatus.AppRejected => MailOpenLinkRefusal.MicrosoftAppRejected,
                _ => MailOpenLinkRefusal.MicrosoftUnavailable,
            });
        }

        var lookup = await graph.FindWebLinkAsync(accessToken, messageId, cancellationToken);
        switch (lookup.Kind)
        {
            case GraphWebLinkLookupKind.Found:
                return OutlookWebLinkRule.Normalize(lookup.WebLink) is { } url
                    ? ResolveMailOpenLinkOutcome.Resolved(NoteOpenLink.Direct(NoteOpenLinkKind.Exact, url))
                    : Refuse(request, MailOpenLinkRefusal.MicrosoftAnswerRefused);
            case GraphWebLinkLookupKind.NotFound:
                return Refuse(request, MailOpenLinkRefusal.MessageGone);
            case GraphWebLinkLookupKind.Ambiguous:
                return Refuse(request, MailOpenLinkRefusal.Ambiguous);
            case GraphWebLinkLookupKind.RateLimited:
                var capped = lookup.RetryAfterSeconds is { } seconds
                    ? Math.Clamp(seconds, MinRetryAfterSeconds, MailOpenLinkDefaults.MaxRetryAfterSeconds)
                    : (int?)null;
                lookupGate.Close(account.Id, now, capped);
                return Refuse(request, MailOpenLinkRefusal.GraphThrottled, capped);
            case GraphWebLinkLookupKind.Forbidden:
                await graphTokens.MarkNeedsRenewalAsync(account.Id, token, cancellationToken);
                return Refuse(request, MailOpenLinkRefusal.OpenLinksNeedRenewal);
            case GraphWebLinkLookupKind.Unauthorized:
                graphTokens.Discard(account.Id);
                return Refuse(request, MailOpenLinkRefusal.MicrosoftUnavailable);
            default:
                return Refuse(request, MailOpenLinkRefusal.MicrosoftUnavailable);
        }
    }

    private ResolveMailOpenLinkOutcome Refuse(
        ResolveMailOpenLinkCommand request, MailOpenLinkRefusal refusal, int? retryAfterSeconds = null)
    {
        logger.LogWarning("Open link of message reference {MessageRefId} not offered: {Refusal}", request.MessageRefId, refusal);
        return ResolveMailOpenLinkOutcome.Refused(refusal, retryAfterSeconds);
    }
}
