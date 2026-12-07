// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// The UI translation keys the channel catalogue hands out. Full keys only (the UI never builds a key from pieces); the UI translates a
/// key from the server only when it starts with <see cref="GuidePrefix"/> or <see cref="KindNamePrefix"/>.
/// </summary>
public static class ChannelSetupTextKeys
{
    public const string GuidePrefix = "channel-setup.";
    public const string KindNamePrefix = "account-kind.";

    public const string MailName = "account-kind.mail";
    public const string SlackName = "account-kind.slack";
    public const string TelegramName = "account-kind.telegram";
    public const string WhatsAppName = "account-kind.whatsapp";
    public const string SignalName = "account-kind.signal";
    public const string MastodonName = "account-kind.mastodon";
    public const string MisskeyName = "account-kind.misskey";
    public const string HackerNewsName = "account-kind.hacker-news";
    public const string DiscourseName = "account-kind.discourse";

    public const string MailNeed = "channel-setup.need.mail";
    public const string SlackNeed = "channel-setup.need.slack";
    public const string TelegramNeed = "channel-setup.need.telegram";
    public const string WhatsAppNeed = "channel-setup.need.whatsapp";
    public const string SignalNeed = "channel-setup.need.signal";
    public const string MastodonNeed = "channel-setup.need.mastodon";
    public const string MisskeyNeed = "channel-setup.need.misskey";
    public const string HackerNewsNeed = "channel-setup.need.hacker-news";
    public const string DiscourseNeed = "channel-setup.need.discourse";

    public const string MailHelp = "channel-setup.help.mail";
    public const string SlackHelp = "channel-setup.help.slack";
    public const string TelegramHelp = "channel-setup.help.telegram";
    public const string WhatsAppHelp = "channel-setup.help.whatsapp";
    public const string SignalHelp = "channel-setup.help.signal";
    public const string MastodonHelp = "channel-setup.help.mastodon";
    public const string MisskeyHelp = "channel-setup.help.misskey";
    public const string HackerNewsHelp = "channel-setup.help.hacker-news";
    public const string DiscourseHelp = "channel-setup.help.discourse";

    public const string MicrosoftMissing = "channel-setup.limit.microsoft-missing";
}
