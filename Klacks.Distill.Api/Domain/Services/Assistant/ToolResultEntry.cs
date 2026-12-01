// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services.Assistant;

/// <summary>
/// One executed tool call as rendered into the tool-result block that is fed back to a model.
/// </summary>
/// <param name="Name">Skill name the model called; escaped by the formatter like the result body</param>
/// <param name="Result">Result text; null renders the empty-result placeholder</param>
/// <param name="ContainsExternalContent">True when the result carries text authored outside this system (note texts, sender names, subjects)</param>
public record ToolResultEntry(string Name, string? Result, bool ContainsExternalContent = false);
