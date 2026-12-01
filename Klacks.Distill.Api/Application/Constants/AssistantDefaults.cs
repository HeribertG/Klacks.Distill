// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits of the assistant: how many items one list skill returns and how many distinct sender names feed the local masking
/// dictionary.
/// </summary>
public static class AssistantDefaults
{
    public const int MaxListItems = 20;

    public const int MaxDictionaryNames = 5000;

    public const int MaxSubjectChars = 120;
}
