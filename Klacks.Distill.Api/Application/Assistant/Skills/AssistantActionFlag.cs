// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Writes a yes/no argument of an action skill in the stored form of the action value domain.
/// </summary>
internal static class AssistantActionFlag
{
    internal static string Of(bool value) => AssistantActionValueRules.Flag(value);
}
