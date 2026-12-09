// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// Builds the guide's overview from the channel catalogue, the availability per kind, the stored guide with its choices, the account
/// statistics per kind (a projection without names or secrets), the default model, the table of known services and the run of a
/// setup playbook.
/// </summary>
/// <param name="guides">The guide row and its choices</param>
/// <param name="sources">The account statistics per kind</param>
/// <param name="availability">Whether each kind can be connected here</param>
/// <param name="llmSettings">Whether a default model exists</param>
/// <param name="playbookRuns">Whether the run of a setup playbook still awaits the check of a mailbox, which keeps its kind open</param>
public sealed class ChannelSetupOverviewReader(
    IChannelSetupRepository guides,
    ISourceAccountRepository sources,
    IChannelAvailabilityReader availability,
    ILlmSettingsRepository llmSettings,
    SetupPlaybookRunReader playbookRuns) : IChannelSetupOverviewReader
{
    public async Task<ChannelSetupOverview> ReadAsync(CancellationToken cancellationToken)
    {
        var guide = await guides.FindAsync(cancellationToken);
        var stats = await sources.ListKindStatsAsync(cancellationToken);
        var answers = await availability.ReadAsync(cancellationToken);
        var aiReady = await llmSettings.FindDefaultModelAsync(cancellationToken) is not null;
        var awaitingCheck = playbookRuns.KindAwaitingCheck();
        var channels = ChannelCatalogue.Entries.Select(entry =>
        {
            var choice = guide.Choices.FirstOrDefault(chosen => chosen.Kind == entry.Kind);
            var answer = answers[entry.Kind];
            return new ChannelSetupEntry(
                entry.Kind, entry.NameKey, entry.NeedKey, entry.HelpKey, answer.Available, answer.Reason, answer.LimitKey,
                stats.FirstOrDefault(stat => stat.Kind == entry.Kind)?.Count ?? 0,
                choice is not null, choice?.Skipped ?? false, choice is not null && ChannelSetupProgress.IsDone(choice, stats, awaitingCheck),
                answer.Installable, answer.UpdateAvailable);
        }).ToList();
        return new ChannelSetupOverview(
            guide.State, aiReady, guide.AutoOpenedUtc is not null, channels, ChannelSetupProgress.OpenKinds(guide, stats, awaitingCheck),
            KnownServices.All.Select(service => service.DisplayName).ToList());
    }
}
