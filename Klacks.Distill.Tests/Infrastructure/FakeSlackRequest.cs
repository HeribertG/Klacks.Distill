// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// One request the fake Slack saw: HTTP method, address, Slack method (the path after <c>/api/</c>), form fields, raw body and the
/// authorization header.
/// </summary>
internal sealed record FakeSlackRequest(
    HttpMethod HttpMethod, Uri Uri, string Method, IReadOnlyDictionary<string, string> Form, string Body,
    string? AuthorizationScheme, string? AuthorizationParameter);
