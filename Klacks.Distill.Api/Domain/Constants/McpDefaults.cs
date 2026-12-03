// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed numbers and words of the MCP access tokens, their endpoint and their call log: how long a personal token lives, how many
/// may be active, the shape of the token string, how long the call log is kept, the largest request body, how many failed sign-ins one
/// client may make per window before it gets 429 and how many client addresses the failure counter holds at most and how often it removes ended windows, how often the last-use time is written, and how long and how large the pseudonym map
/// of one token may grow before a new one begins; and the limits of one call (calls per minute and token, how long a second call of the
/// same token waits, how long a call may run), the sweep interval of the call log, the names and address forms of the endpoint and the text form of a token id in a claim and a
/// rate-limit key.
/// </summary>
public static class McpDefaults
{
    public const int PersonalTokenLifetimeDays = 90;
    public const int MaxActiveTokens = 10;
    public const int TokenRandomBytes = 32;
    public const int CallLogRetentionDays = 30;
    public const int CallCountWindowDays = 30;
    public const string TokenPrefix = "distill_mcp_";

    public const int MaxRequestBodyBytes = 64 * 1024;
    public const int UnauthorizedFailuresPerWindow = 20;
    public const int UnauthorizedWindowSeconds = 60;
    public const string UnknownClientKey = "unknown";
    public const int LastUsedWriteIntervalSeconds = 60;

    public const int PseudonymMapLifetimeHours = 24;
    public const int MaxPseudonymMapTokens = 20_000;
    public const int PseudonymOrdinalHeadroom = 500;

    public const int CallsPerMinute = 60;
    public const int RateLimitWindowSeconds = 60;
    public const string RateLimitPolicy = "DistillMcpCalls";
    public const string UnidentifiedRateLimitKey = "unidentified";
    public const int CallGateWaitSeconds = 5;
    public const int CallTimeoutSeconds = 30;
    public const int CallLogSweepIntervalHours = 24;

    public const string SdkLogCategory = "ModelContextProtocol";

    public const string ServerName = "klacks-distill";
    public const string UnknownToolName = "unknown";
    public const string KnowledgeUriPrefix = "distill://knowledge/";
    public const string KnowledgeMimeType = "text/markdown";
    public const string FirstModernProtocolVersion = "2026-07-28";
    public const string TokenIdGuidFormat = "D";
    public const int MaxThrottledClients = 10_000;
    public const int ThrottlePruneIntervalSeconds = 1;
}
