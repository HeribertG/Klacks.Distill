// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A request as the fake speech service saw it, copied while the content was still alive: the method, the address, the names of all
/// request and content headers, the authorization header, the content type, and the parts of a multipart body.
/// </summary>
/// <param name="Method">The HTTP method</param>
/// <param name="Uri">The address called</param>
/// <param name="HeaderNames">The names of every header, of the request and of its content</param>
/// <param name="Authorization">The value of the authorization header; null when none was sent</param>
/// <param name="ContentType">The content type of the body; null for a request without a body</param>
/// <param name="Parts">The parts of a multipart body; empty otherwise</param>
/// <param name="Body">The text of a JSON body; null for any other body</param>
internal sealed record CapturedSttRequest(
    HttpMethod Method,
    Uri Uri,
    IReadOnlyList<string> HeaderNames,
    string? Authorization,
    string? ContentType,
    IReadOnlyList<CapturedSttPart> Parts,
    string? Body = null);
