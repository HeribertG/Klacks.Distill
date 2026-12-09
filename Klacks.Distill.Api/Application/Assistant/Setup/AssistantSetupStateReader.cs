// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.SetupPlaybooks;

namespace Klacks.Distill.Api.Application.Assistant.Setup;

/// <summary>
/// Reads what the setup line of a turn needs: the account counts per kind (no name, host or secret), the channel setup guide with its
/// choices and the kind whose setup playbook run still awaits a mailbox check, and composes the line.
/// </summary>
/// <param name="sources">Counts the connected sources per kind</param>
/// <param name="guides">The guide row and its choices</param>
/// <param name="playbookRuns">Whether the run of a setup playbook still awaits the check of a mailbox, which keeps its kind open</param>
public sealed class AssistantSetupStateReader(
    ISourceAccountRepository sources, IChannelSetupRepository guides, SetupPlaybookRunReader playbookRuns) : IAssistantSetupStateReader
{
    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        var stats = await sources.ListKindStatsAsync(cancellationToken);
        var guide = await guides.FindAsync(cancellationToken);
        return AssistantSetupStateLine.Compose(guide, stats, playbookRuns.KindAwaitingCheck());
    }
}
