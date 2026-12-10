// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The name list as the settings page shows it: the built-in names (read only) and the owner's entries. The names taken from senders
/// and accounts are not listed; they only help the AI correction.
/// </summary>
/// <param name="BuiltIn">The built-in names, ordered by term</param>
/// <param name="Own">The owner's entries, ordered by term</param>
public sealed record SpeechGlossarySummary(IReadOnlyList<SpeechGlossaryBuiltInSummary> BuiltIn, IReadOnlyList<SpeechGlossaryEntrySummary> Own);
