// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// What one tool call answers to the connected tool: the text, whether it is an error, how the call ended for the call log, the tool
/// name for the log (the catalogue name, or the word unknown for a name the token cannot call) and whether the call was masked. A
/// failure carries a fixed code; the text of a success is the masked result; a refusal the endpoint answers as a protocol error (Busy)
/// has no text. The string form leaves the text out.
/// </summary>
/// <param name="Text">The result as JSON text, or the error body</param>
/// <param name="IsError">True when the call failed</param>
/// <param name="Outcome">How the call ended, as a code</param>
/// <param name="Tool">The catalogue name of the skill, or the word unknown</param>
/// <param name="Masked">True when the token's results are masked</param>
public sealed record McpToolCallResult(string Text, bool IsError, McpCallOutcome Outcome, string Tool, bool Masked)
{
    private static readonly JsonSerializerOptions ErrorJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static McpToolCallResult Failure(
        string code, McpCallOutcome outcome, string tool, bool masked, IReadOnlyList<string>? details = null, string? message = null) =>
        new(JsonSerializer.Serialize(new McpErrorBody(code, details ?? [], message), ErrorJson), true, outcome, tool, masked);

    public static McpToolCallResult Refused(McpCallOutcome outcome, string tool, bool masked) =>
        new(string.Empty, true, outcome, tool, masked);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(IsError)).Append(" = ").Append(IsError).Append(", ");
        builder.Append(nameof(Outcome)).Append(" = ").Append(Outcome).Append(", ");
        builder.Append(nameof(Tool)).Append(" = ").Append(Tool);
        return true;
    }
}
