// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// How many notes the assistant may see in each state. Notes excluded from AI and notes of an account that is no longer in Distill mode
/// are not counted.
/// </summary>
/// <param name="Open">Notes that are open</param>
/// <param name="SteppedBack">Notes that stepped back because they were read in their source</param>
/// <param name="Done">Notes the owner marked done</param>
public sealed record AssistantNoteCounts(int Open, int SteppedBack, int Done);
