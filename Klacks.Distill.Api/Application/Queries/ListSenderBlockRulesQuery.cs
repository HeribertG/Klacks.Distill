// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Lists the owner's sender block rules with their hit counters, newest first.
/// </summary>
public sealed record ListSenderBlockRulesQuery : IRequest<IReadOnlyList<SenderBlockRuleSummary>>;
