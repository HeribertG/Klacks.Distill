// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The body of a failed tool call: a fixed code, the parameter-level refusals of the argument check (names and expected types, never a
/// received value) and, for the cases that need one, a fixed English sentence.
/// </summary>
/// <param name="Error">The fixed code</param>
/// <param name="Details">The parameter-level refusals; empty when there are none</param>
/// <param name="Message">A fixed sentence, or null</param>
public sealed record McpErrorBody(string Error, IReadOnlyList<string> Details, string? Message);
