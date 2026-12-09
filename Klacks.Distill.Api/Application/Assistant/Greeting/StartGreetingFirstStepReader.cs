// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.SetupPlaybooks;

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// Tells whether the installation still lacks a first setup step: a default model comes first (it is chosen once and can never be
/// deleted, so a provider switched off later never brings the welcome back), then a reminder of the channel setup guide (chosen kinds
/// neither connected nor skipped while the guide is postponed or running; a kind whose setup playbook run still awaits the check of a
/// saved mailbox counts as not connected), then at least one connected source. Reads existence and
/// counts per kind only, never a name or a secret.
/// </summary>
/// <param name="llmSettings">Reads whether a default model was ever chosen</param>
/// <param name="sources">Counts the connected sources per kind</param>
/// <param name="channelSetup">Reads the state and the chosen kinds of the channel setup guide</param>
/// <param name="playbookRuns">Whether the run of a setup playbook still awaits the check of a mailbox, which keeps its kind open</param>
public sealed class StartGreetingFirstStepReader(
    ILlmSettingsRepository llmSettings, ISourceAccountRepository sources, IChannelSetupRepository channelSetup,
    SetupPlaybookRunReader playbookRuns)
    : IStartGreetingFirstStepReader
{
    public async Task<StartGreetingFirstStep> ReadAsync(CancellationToken cancellationToken)
    {
        if (await llmSettings.FindDefaultModelAsync(cancellationToken) is null)
        {
            return StartGreetingFirstStep.ConnectAi;
        }

        var stats = await sources.ListKindStatsAsync(cancellationToken);
        if (ChannelSetupProgress.NeedsReminder(await channelSetup.FindAsync(cancellationToken), stats, playbookRuns.KindAwaitingCheck()))
        {
            return StartGreetingFirstStep.ContinueChannelSetup;
        }

        return stats.Count == 0 ? StartGreetingFirstStep.ConnectSource : StartGreetingFirstStep.None;
    }
}
