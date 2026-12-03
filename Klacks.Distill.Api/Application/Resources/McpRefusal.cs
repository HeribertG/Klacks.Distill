// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a refused MCP management request: the name of the result and nothing else.
/// </summary>
/// <param name="Result">Why the route refused, for example <c>LabelInvalid</c></param>
public sealed record McpRefusal(string Result);
