// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// The channel catalogue (design E7): one entry per <see cref="SourceKind"/>, in the order the guide offers and walks them. A new kind
/// adds its entry here and its texts in the four UI language files; <c>ChannelCatalogueGuardTests</c> fails until both exist. The
/// guide reads this list at run time and keeps no list of its own.
/// </summary>
public static class ChannelCatalogue
{
    public static IReadOnlyList<ChannelCatalogueEntry> Entries { get; } =
    [
        new(SourceKind.Imap, ChannelSetupTextKeys.MailName, ChannelSetupTextKeys.MailNeed, ChannelSetupTextKeys.MailHelp, null),
        new(SourceKind.Slack, ChannelSetupTextKeys.SlackName, ChannelSetupTextKeys.SlackNeed, ChannelSetupTextKeys.SlackHelp, null),
        new(SourceKind.Telegram, ChannelSetupTextKeys.TelegramName, ChannelSetupTextKeys.TelegramNeed, ChannelSetupTextKeys.TelegramHelp, null),
        new(SourceKind.WhatsApp, ChannelSetupTextKeys.WhatsAppName, ChannelSetupTextKeys.WhatsAppNeed, ChannelSetupTextKeys.WhatsAppHelp, HelperNetwork.WhatsApp),
        new(SourceKind.Signal, ChannelSetupTextKeys.SignalName, ChannelSetupTextKeys.SignalNeed, ChannelSetupTextKeys.SignalHelp, HelperNetwork.Signal),
        new(SourceKind.Mastodon, ChannelSetupTextKeys.MastodonName, ChannelSetupTextKeys.MastodonNeed, ChannelSetupTextKeys.MastodonHelp, null),
        new(SourceKind.Misskey, ChannelSetupTextKeys.MisskeyName, ChannelSetupTextKeys.MisskeyNeed, ChannelSetupTextKeys.MisskeyHelp, null),
        new(SourceKind.HackerNews, ChannelSetupTextKeys.HackerNewsName, ChannelSetupTextKeys.HackerNewsNeed, ChannelSetupTextKeys.HackerNewsHelp, null),
        new(SourceKind.Discourse, ChannelSetupTextKeys.DiscourseName, ChannelSetupTextKeys.DiscourseNeed, ChannelSetupTextKeys.DiscourseHelp, null),
    ];

    public static ChannelCatalogueEntry? Find(SourceKind kind) => Entries.FirstOrDefault(entry => entry.Kind == kind);

    public static IEnumerable<string> AllTextKeys() =>
        Entries.SelectMany(entry => new[] { entry.NameKey, entry.NeedKey, entry.HelpKey }).Append(ChannelSetupTextKeys.MicrosoftMissing);
}
