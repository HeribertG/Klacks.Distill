// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A request as the fake loopback speech service received it over the wire.
/// </summary>
/// <param name="Method">The HTTP method</param>
/// <param name="Path">The request path</param>
/// <param name="HeaderNames">The names of every header sent</param>
/// <param name="Authorization">The authorization header; empty when none was sent</param>
/// <param name="Body">The body as text</param>
internal sealed record ReceivedSpeechRequest(string Method, string Path, IReadOnlyList<string> HeaderNames, string Authorization, string Body);
