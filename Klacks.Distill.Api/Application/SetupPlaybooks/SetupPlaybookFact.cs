// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// A claim about a provider that a setup playbook relies on, with where it comes from.
/// </summary>
/// <param name="Claim">The claim, in English</param>
/// <param name="Source">The page the claim comes from (https)</param>
/// <param name="Checked">The day the source was read, as an ISO date</param>
/// <param name="Verified">Whether the claim was read on the provider's own page on the day named in <paramref name="Checked"/>, for this
/// playbook; an unverified claim is worded carefully in the texts, also when an earlier document of the repository names the same page</param>
public sealed record SetupPlaybookFact(string Claim, string Source, string Checked, bool Verified);
