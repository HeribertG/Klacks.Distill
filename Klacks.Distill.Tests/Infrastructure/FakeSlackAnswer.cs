// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// What the fake Slack answers to one request: status, body and an optional <c>Retry-After</c> in seconds.
/// </summary>
internal sealed record FakeSlackAnswer(HttpStatusCode Status, string Body, int? RetryAfterSeconds = null)
{
    internal static FakeSlackAnswer Json(string body) => new(HttpStatusCode.OK, body);

    internal static FakeSlackAnswer Error(string code) => new(HttpStatusCode.OK, SlackJson.Error(code));

    internal static FakeSlackAnswer RateLimited(int seconds) => new(HttpStatusCode.TooManyRequests, string.Empty, seconds);
}
