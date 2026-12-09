// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// The one rule of the guide's progress. A chosen kind is done when an account of that kind was created at or after the moment it was
/// chosen (so a kind chosen again for a second account is not done at once), unless the run of a setup playbook of that kind still
/// awaits the check of a mailbox saved in it (<c>awaitingCheck</c>, null when no run does: then an account alone decides, as it
/// always did); it is open when it is chosen, not skipped and not done.
/// Open kinds follow the order of the channel catalogue. A reminder is due while the guide is postponed or running and a kind is open.
/// </summary>
public static class ChannelSetupProgress
{
    public static bool IsDone(ChannelSetupChoice choice, IReadOnlyCollection<SourceKindStat> stats, SourceKind? awaitingCheck) =>
        choice.Kind != awaitingCheck && stats.Any(stat => stat.Kind == choice.Kind && stat.LatestCreatedUtc >= choice.ChosenUtc);

    public static IReadOnlyList<SourceKind> OpenKinds(
        ChannelSetupGuide guide, IReadOnlyCollection<SourceKindStat> stats, SourceKind? awaitingCheck) =>
        ChannelCatalogue.Entries
            .Select(entry => guide.Choices.FirstOrDefault(choice => choice.Kind == entry.Kind))
            .Where(choice => choice is { Skipped: false } && !IsDone(choice, stats, awaitingCheck))
            .Select(choice => choice!.Kind)
            .ToList();

    public static bool NeedsReminder(ChannelSetupGuide guide, IReadOnlyCollection<SourceKindStat> stats, SourceKind? awaitingCheck) =>
        (guide.State is ChannelSetupState.Postponed or ChannelSetupState.Guiding) && OpenKinds(guide, stats, awaitingCheck).Count > 0;
}
