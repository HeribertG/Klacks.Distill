// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The answer of the skill that opens the channel setup guide: a fixed English sentence written by Distill.
/// </summary>
/// <param name="Note">What Distill does on the owner's screen</param>
public sealed record AssistantGuideOpenedResult(string Note);
