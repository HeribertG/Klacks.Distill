// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// What an action skill tells the model, written by Distill from <see cref="Constants.AssistantActionResults"/>: the status of the
/// call and the action it concerns.
/// </summary>
/// <param name="Status">awaiting_owner_confirmation for a proposal; started, already_running, executed or another status for a direct action</param>
/// <param name="Action">The name of the action</param>
public sealed record AssistantActionSkillAnswer(string Status, string Action);
