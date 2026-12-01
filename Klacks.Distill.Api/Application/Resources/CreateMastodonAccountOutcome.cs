// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="Result">The kind of outcome</param>
/// <param name="Created">The new account, only when created</param>
/// <param name="ScopeProblem">The scope names, only for <see cref="CreateMastodonAccountResult.ScopeProblem"/></param>
/// <param name="RetryAfterSeconds">Seconds the instance asked to wait, only for <see cref="CreateMastodonAccountResult.RateLimited"/></param>
public sealed record CreateMastodonAccountOutcome(
    CreateMastodonAccountResult Result, MastodonAccountCreated? Created, MastodonScopeProblem? ScopeProblem, int? RetryAfterSeconds);
