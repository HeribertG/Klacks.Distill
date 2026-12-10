// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The outcome of a change of the sender block rules and, when a rule was added, the stored rule.
/// </summary>
/// <param name="Outcome">How the change ended</param>
/// <param name="Rule">The stored rule; null unless a rule was added</param>
public sealed record SenderBlockWriteResult(SenderBlockWriteOutcome Outcome, SenderBlockRuleSummary? Rule = null);
