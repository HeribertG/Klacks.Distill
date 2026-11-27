// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a created Slack account. Never carries the token.
/// </summary>
public sealed record SlackAccountCreated(Guid AccountId, string WorkspaceName, string WorkspaceDomain, string SlackUserName);
