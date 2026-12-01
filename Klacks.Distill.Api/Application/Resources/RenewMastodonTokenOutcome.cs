// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="Result">The kind of outcome</param>
/// <param name="ScopeProblem">The scope names, only for <see cref="RenewMastodonTokenResult.ScopeProblem"/></param>
/// <param name="RetryAfterSeconds">Seconds the instance asked to wait, only for <see cref="RenewMastodonTokenResult.RateLimited"/></param>
public sealed record RenewMastodonTokenOutcome(RenewMastodonTokenResult Result, MastodonScopeProblem? ScopeProblem, int? RetryAfterSeconds);
