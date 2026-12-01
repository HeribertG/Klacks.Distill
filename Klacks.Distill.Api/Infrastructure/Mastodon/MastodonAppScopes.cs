// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// The scopes the application of a token registered, as the app check of the instance reported them.
/// </summary>
/// <param name="Names">The scope strings that were read, distinct; empty when the answer had no usable <c>scopes</c> member</param>
/// <param name="Complete">True only when the <c>scopes</c> member was an array of strings or one string, so that nothing in it was ignored</param>
public sealed record MastodonAppScopes(IReadOnlyList<string> Names, bool Complete);
