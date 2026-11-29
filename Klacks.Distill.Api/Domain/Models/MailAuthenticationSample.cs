// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One mail of an inspection: whether the owner chose it himself (then it is always shown) and the facts of its authentication
/// headers. Nothing else of the mail is kept.
/// </summary>
public sealed record MailAuthenticationSample(bool ChosenByOwner, MailAuthenticationFacts Facts);
