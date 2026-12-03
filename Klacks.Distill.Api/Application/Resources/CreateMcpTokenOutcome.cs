// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a token creation: how it ended and, only when the token was created, the token with its string, shown once.
/// </summary>
/// <param name="Result">The kind of outcome</param>
/// <param name="Created">The new token, only when created</param>
public sealed record CreateMcpTokenOutcome(CreateMcpTokenResult Result, McpTokenCreated? Created);
