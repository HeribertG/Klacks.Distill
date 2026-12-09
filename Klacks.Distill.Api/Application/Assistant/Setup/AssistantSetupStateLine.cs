// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Assistant.Setup;

/// <summary>
/// Composes the setup line of a turn: null once a channel is connected and the channel setup guide has no open kind (nothing to lead
/// to, so nothing is spent); otherwise the connected kinds with their counts, the guide's state in words (with its one comeback while it
/// is still due, which needs an installation without any channel), the open and the skipped kinds, and the rule that leads "how do I
/// go on" to open_channel_setup. A turn only runs with a model, so the AI is named ready. Built from states, kind names and counts only.
/// </summary>
public static class AssistantSetupStateLine
{
    public static string? Compose(ChannelSetupGuide guide, IReadOnlyCollection<SourceKindStat> stats, SourceKind? awaitingCheck)
    {
        var open = ChannelSetupProgress.OpenKinds(guide, stats, awaitingCheck);
        if (stats.Count > 0 && open.Count == 0)
        {
            return null;
        }

        var line = new StringBuilder(AssistantSetupStateTexts.Opening)
            .Append(stats.Count == 0
                ? AssistantSetupStateTexts.NoChannel
                : string.Join(AssistantSetupStateTexts.ListSeparator, stats.Select(stat =>
                    string.Format(CultureInfo.InvariantCulture, AssistantSetupStateTexts.CountFormat, stat.Kind, stat.Count))))
            .Append(AssistantSetupStateTexts.PartSeparator)
            .Append(AssistantSetupStateTexts.GuidePrefix)
            .Append(StateWords(guide.State));
        if (stats.Count == 0 && ComebackDue(guide))
        {
            line.Append(AssistantSetupStateTexts.ComesBack);
        }

        AppendKinds(line, AssistantSetupStateTexts.OpenPrefix, open);
        AppendKinds(line, AssistantSetupStateTexts.SkippedPrefix, guide.Choices.Where(choice => choice.Skipped).Select(choice => choice.Kind).ToList());
        return line.Append(AssistantSetupStateTexts.LineEnd)
            .Append(open.Count > 0 ? AssistantSetupStateTexts.OpenKindsRule : AssistantSetupStateTexts.FirstChannelRule)
            .ToString();
    }

    private static bool ComebackDue(ChannelSetupGuide guide) =>
        guide is { AutoOpenedUtc: not null, AutoReopenedUtc: null, State: ChannelSetupState.Postponed };

    private static void AppendKinds(StringBuilder line, string prefix, IReadOnlyList<SourceKind> kinds)
    {
        if (kinds.Count > 0)
        {
            line.Append(AssistantSetupStateTexts.PartSeparator).Append(prefix).Append(string.Join(AssistantSetupStateTexts.ListSeparator, kinds));
        }
    }

    private static string StateWords(ChannelSetupState state) => state switch
    {
        ChannelSetupState.Choosing => AssistantSetupStateTexts.Choosing,
        ChannelSetupState.Guiding => AssistantSetupStateTexts.Guiding,
        ChannelSetupState.Postponed => AssistantSetupStateTexts.Postponed,
        ChannelSetupState.Finished => AssistantSetupStateTexts.Finished,
        _ => AssistantSetupStateTexts.NeverOpened,
    };
}
