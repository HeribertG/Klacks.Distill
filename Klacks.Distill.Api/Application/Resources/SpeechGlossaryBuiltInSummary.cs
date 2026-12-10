// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One name Distill knows by itself, with its mishearings of every language.
/// </summary>
/// <param name="Term">The name as it is written</param>
/// <param name="Mishearings">The ways the recognition mishears it</param>
public sealed record SpeechGlossaryBuiltInSummary(string Term, IReadOnlyList<string> Mishearings);
