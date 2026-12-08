// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// How many notes the assistant may see in each state. Notes excluded from AI and notes of an account that is no longer in Distill mode
/// are not counted. Each count is the total of the list with that state filter, so <paramref name="SteppedBack"/> is a part of
/// <paramref name="Done"/>.
/// </summary>
/// <param name="Open">Notes that are open</param>
/// <param name="SteppedBack">Notes Distill marked "read", "moved" or "deleted" itself, because their message was read, moved or deleted in its source</param>
/// <param name="Done">Notes that are done: marked done by the owner, together with the ones marked "read" or "moved"</param>
public sealed record AssistantNoteCounts(int Open, int SteppedBack, int Done);
