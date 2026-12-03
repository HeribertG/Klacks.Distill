// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The answer of the one notification request with a new Misskey token: the result and, for a rate limit, the seconds the server
/// asked to wait.
/// </summary>
/// <param name="Result">What the probe found</param>
/// <param name="RetryAfterSeconds">Seconds to wait when rate limited, or null</param>
public sealed record MisskeyTokenProbeAnswer(MisskeyTokenProbeResult Result, int? RetryAfterSeconds = null);
