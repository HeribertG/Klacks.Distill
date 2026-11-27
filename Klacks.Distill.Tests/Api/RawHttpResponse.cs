// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// An answer read from a raw socket: status code, header values by name (case-insensitive, repeated headers joined by a comma) and body text.
/// </summary>
/// <param name="Status">The status code of the status line</param>
/// <param name="Headers">Header values by name</param>
/// <param name="Body">The body as text</param>
internal sealed record RawHttpResponse(int Status, IReadOnlyDictionary<string, string> Headers, string Body);
