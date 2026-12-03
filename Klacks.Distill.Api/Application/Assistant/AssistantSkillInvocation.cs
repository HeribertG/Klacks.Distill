// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// The outcome of one checked skill call.
/// </summary>
/// <param name="Result">What the skill answered, or the fixed failure code of the check chain</param>
/// <param name="Details">The parameter-level refusals of the argument check (names and expected types, never a received value); empty otherwise</param>
/// <param name="PseudonymRefused">True when an argument carried a pseudonym the session never minted and the skill did not run</param>
internal sealed record AssistantSkillInvocation(SkillResult Result, IReadOnlyList<string> Details, bool PseudonymRefused);
