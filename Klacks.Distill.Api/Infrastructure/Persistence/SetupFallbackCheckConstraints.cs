// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The table, the unique key and the check constraints of the counter of fallback uses: the kind of channel and the reason are
/// values of their enums, and a row exists only once it was used.
/// </summary>
public static class SetupFallbackCheckConstraints
{
    public const string TableUse = "setup_fallback_use";
    public const string UseKeyIndexName = "ix_setup_fallback_use_key";
    public const string UseKindName = "ck_setup_fallback_use_kind";
    public const string UseReasonName = "ck_setup_fallback_use_reason";
    public const string UseUsesName = "ck_setup_fallback_use_uses";

    public static string UseKind { get; } = EnumCheckSql.InRange<SourceKind>("kind");

    public static string UseReason { get; } = EnumCheckSql.InRange<SetupFallbackReason>("reason");

    public static string UseUses { get; } = "uses > 0";
}
