// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// The one rule of the guide's progress. A chosen kind is done when an account of that kind was created at or after the moment it was
/// chosen (so a kind chosen again for a second account is not done at once); it is open when it is chosen, not skipped and not done.
/// Open kinds follow the order of the channel catalogue. A reminder is due while the guide is postponed or running and a kind is open.
/// </summary>
public static class ChannelSetupProgress
{
    public static bool IsDone(ChannelSetupChoice choice, IReadOnlyCollection<SourceKindStat> stats) =>
        stats.Any(stat => stat.Kind == choice.Kind && stat.LatestCreatedUtc >= choice.ChosenUtc);

    public static IReadOnlyList<SourceKind> OpenKinds(ChannelSetupGuide guide, IReadOnlyCollection<SourceKindStat> stats) =>
        ChannelCatalogue.Entries
            .Select(entry => guide.Choices.FirstOrDefault(choice => choice.Kind == entry.Kind))
            .Where(choice => choice is { Skipped: false } && !IsDone(choice, stats))
            .Select(choice => choice!.Kind)
            .ToList();

    public static bool NeedsReminder(ChannelSetupGuide guide, IReadOnlyCollection<SourceKindStat> stats) =>
        (guide.State is ChannelSetupState.Postponed or ChannelSetupState.Guiding) && OpenKinds(guide, stats).Count > 0;
}
