// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Constants for the mutation-intent tool-call guard: the OpenAI tool_choice policy values.
/// </summary>

namespace Klacks.Distill.Api.Domain.Constants;

public static class MutationGuardConstants
{
    public const string ToolChoiceAuto = "auto";

    public const string ToolChoiceRequired = "required";
}
