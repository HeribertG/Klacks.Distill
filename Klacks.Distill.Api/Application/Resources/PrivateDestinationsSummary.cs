// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The list of approved private destinations and what the settings need to show it.
/// </summary>
/// <param name="InternetMode">False in the local mode, where nothing is refused and the list has no effect</param>
/// <param name="Locked">True when the IT of the company locked the provider settings; the list is then read-only</param>
/// <param name="MaxEntries">How many entries the list holds at most</param>
/// <param name="Entries">The entries, oldest first</param>
public sealed record PrivateDestinationsSummary(
    bool InternetMode, bool Locked, int MaxEntries, IReadOnlyList<PrivateDestinationSummary> Entries);
