// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a created Mastodon account. Never carries the token.
/// </summary>
/// <param name="AccountId">The id of the new account in Distill</param>
/// <param name="InstanceHost">The normalised instance host</param>
/// <param name="Acct">The owner's account name on the instance, with the host for a local account</param>
public sealed record MastodonAccountCreated(Guid AccountId, string InstanceHost, string Acct);
