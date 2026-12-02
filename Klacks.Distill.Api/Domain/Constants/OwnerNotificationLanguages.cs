// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The languages a notification message can be written in (the fixed templates exist in these four) and the default.
/// </summary>
public static class OwnerNotificationLanguages
{
    public const string Default = "de";

    public static readonly IReadOnlyList<string> All = ["de", "en", "fr", "it"];
}
