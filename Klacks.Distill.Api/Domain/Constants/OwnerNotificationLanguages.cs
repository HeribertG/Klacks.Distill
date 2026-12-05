// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The languages a notification message can be written in (the fixed templates exist in these four) and the default.
/// </summary>
public static class OwnerNotificationLanguages
{
    public const string De = "de";
    public const string En = "en";
    public const string Fr = "fr";
    public const string It = "it";
    public const string Default = De;

    public static readonly IReadOnlyList<string> All = [De, En, Fr, It];

    public static bool IsAllowed(string? language) => language is not null && All.Contains(language, StringComparer.Ordinal);
}
