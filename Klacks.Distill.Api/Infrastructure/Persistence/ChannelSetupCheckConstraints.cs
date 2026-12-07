// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The rules the database keeps on the two tables of the channel setup guide: the guide is the single row and has a known state; a
/// choice has a known source kind.
/// </summary>
public static class ChannelSetupCheckConstraints
{
    public const string TableGuide = "channel_setup_guide";
    public const string TableChoice = "channel_setup_choice";

    public const string GuideSingleRowName = "ck_channel_setup_guide_single_row";
    public const string GuideStateName = "ck_channel_setup_guide_state";
    public const string ChoiceKindName = "ck_channel_setup_choice_kind";

    public static string GuideSingleRow { get; } = $"id = {SingleRowIds.ChannelSetupGuide}";

    public static string GuideState { get; } = EnumCheckSql.InRange<ChannelSetupState>("state");

    public static string ChoiceKind { get; } = EnumCheckSql.InRange<SourceKind>("kind");
}
