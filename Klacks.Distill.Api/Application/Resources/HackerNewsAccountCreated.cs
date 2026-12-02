// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a created Hacker News account.
/// </summary>
/// <param name="AccountId">The id of the new account in Distill</param>
/// <param name="UserName">The trimmed Hacker News user name, case kept</param>
public sealed record HackerNewsAccountCreated(Guid AccountId, string UserName);
