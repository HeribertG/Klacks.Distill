// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="Result">The kind of outcome</param>
/// <param name="Created">The new account, only when created</param>
/// <param name="MissingScopes">Scope names, only for <see cref="CreateSlackAccountResult.MissingScopes"/></param>
/// <param name="RetryAfterSeconds">Seconds Slack asked to wait, only for <see cref="CreateSlackAccountResult.RateLimited"/></param>
public sealed record CreateSlackAccountOutcome(
    CreateSlackAccountResult Result, SlackAccountCreated? Created, IReadOnlyList<string> MissingScopes, int? RetryAfterSeconds);
