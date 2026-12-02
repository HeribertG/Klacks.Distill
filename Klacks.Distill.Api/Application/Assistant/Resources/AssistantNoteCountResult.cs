// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The answer of the count skill: numbers only, no text of a note.
/// </summary>
/// <param name="Total">How many notes match the filters in the requested state (all states when none was asked for)</param>
/// <param name="ByState">How many notes match the other filters in each state</param>
public sealed record AssistantNoteCountResult(int Total, AssistantNoteCounts ByState);
