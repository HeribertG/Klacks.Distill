// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The effective-mode rule of <see cref="Domain.Services.SourceProcessingRules"/> as one database predicate on an account: its
/// messages may reach a model only when the effective mode is Distill. A model-facing query applies <see cref="InDistillMode"/> next to
/// <c>AiEligible()</c> of the references, so an account switched to notify-only takes its older notes out of the assistant's view.
/// <c>AiEligibleAccountsTests</c> pins the predicate to the rule for every kind and stored mode.
/// </summary>
public static class AiEligibleAccounts
{
    public static Expression<Func<SourceAccount, bool>> EffectiveModeIsDistill { get; } =
        account => account.Kind == SourceKind.Imap
            || ((account.Kind == SourceKind.Slack || account.Kind == SourceKind.Mastodon || account.Kind == SourceKind.Telegram
                    || account.Kind == SourceKind.HackerNews || account.Kind == SourceKind.Discourse
                    || account.Kind == SourceKind.Misskey)
                && account.ProcessingMode == SourceProcessingMode.Distill);

    public static IQueryable<SourceAccount> InDistillMode(this IQueryable<SourceAccount> accounts) =>
        accounts.Where(EffectiveModeIsDistill);
}
