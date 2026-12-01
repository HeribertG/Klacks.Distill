// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Who a Mastodon access token belongs to, from the account check of the instance. Every member is cleaned; the id passed
/// <see cref="Services.MastodonId"/>.
/// </summary>
/// <param name="AccountId">The owner's own account id on that instance</param>
/// <param name="Acct">The owner's account name as the instance gives it: <c>user</c> for a local account</param>
/// <param name="DisplayName">The owner's display name; may be empty</param>
public sealed record MastodonIdentity(string AccountId, string Acct, string DisplayName);
