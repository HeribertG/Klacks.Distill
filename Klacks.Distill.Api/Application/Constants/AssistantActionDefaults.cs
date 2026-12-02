// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits of the assistant's actions: how long a proposal can be confirmed, how many notes one action changes at most, how long a
/// stored value may be, how long the audit keeps an entry, and the stored form of a yes/no value.
/// </summary>
public static class AssistantActionDefaults
{
    public const int PendingExpiryMinutes = 5;

    public const int MaxTargets = AssistantDefaults.MaxListItems;

    public const int MaxValueLength = FieldLimits.AssistantActionValueLength;

    public const int AuditRetentionDays = 30;

    public const string True = "true";

    public const string False = "false";
}
