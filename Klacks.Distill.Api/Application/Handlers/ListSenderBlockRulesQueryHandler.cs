// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lists the owner's sender block rules with their hit counters, newest first.
/// </summary>
/// <param name="rules">Stores the rules</param>
public sealed class ListSenderBlockRulesQueryHandler(ISenderBlockRuleRepository rules)
    : IRequestHandler<ListSenderBlockRulesQuery, IReadOnlyList<SenderBlockRuleSummary>>
{
    public async Task<IReadOnlyList<SenderBlockRuleSummary>> Handle(ListSenderBlockRulesQuery request, CancellationToken cancellationToken) =>
        (await rules.ListAsync(cancellationToken)).Select(SenderBlockInputRule.SummaryOf).ToList();
}
