// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The rules the database keeps on the three MCP tables: a token's kind, access mode and masking are known values, its label is one to
/// sixty characters and it expires after it was created; the settings row is the single row; a call log row has a known method,
/// outcome and protocol era and no negative duration or length.
/// </summary>
public static class McpCheckConstraints
{
    public const string TableToken = "mcp_access_token";
    public const string TableSetting = "mcp_setting";
    public const string TableCallLog = "mcp_call_log";

    public const string TokenHashIndexName = "ix_mcp_access_token_token_hash";
    public const string CallLogOccurredIndexName = "ix_mcp_call_log_occurred_utc";
    public const string CallLogTokenIndexName = "ix_mcp_call_log_token_id_occurred_utc";

    public const string TokenKindName = "ck_mcp_access_token_kind";
    public const string TokenAccessModeName = "ck_mcp_access_token_access_mode";
    public const string TokenMaskingName = "ck_mcp_access_token_masking";
    public const string TokenLabelName = "ck_mcp_access_token_label";
    public const string TokenExpiryName = "ck_mcp_access_token_expiry";
    public const string SettingSingleRowName = "ck_mcp_setting_single_row";
    public const string CallLogMethodName = "ck_mcp_call_log_method";
    public const string CallLogOutcomeName = "ck_mcp_call_log_outcome";
    public const string CallLogProtocolEraName = "ck_mcp_call_log_protocol_era";
    public const string CallLogSizesName = "ck_mcp_call_log_sizes";

    public static string TokenKind { get; } = InRange<McpTokenKind>("kind");

    public static string TokenAccessMode { get; } = InRange<McpAccessMode>("access_mode");

    public static string TokenMasking { get; } = InRange<McpMasking>("masking");

    public static string TokenLabel { get; } = $"char_length(label) BETWEEN 1 AND {FieldLimits.McpLabelLength}";

    public static string TokenExpiry { get; } = "expires_utc > created_utc";

    public static string SettingSingleRow { get; } = $"id = {SingleRowIds.McpSetting}";

    public static string CallLogMethod { get; } = InRange<McpCallMethod>("method");

    public static string CallLogOutcome { get; } = InRange<McpCallOutcome>("outcome");

    public static string CallLogProtocolEra { get; } = InRange<McpProtocolEra>("protocol_era");

    public static string CallLogSizes { get; } = "duration_ms >= 0 AND result_chars >= 0";

    private static string InRange<TEnum>(string column) where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetValues<TEnum>().Select(value => Convert.ToInt16(value)))})";
}
