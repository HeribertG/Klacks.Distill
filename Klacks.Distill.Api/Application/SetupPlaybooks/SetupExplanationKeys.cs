// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The general part of the explanations: for every error of <see cref="SetupErrorUniverse"/> the key of the text the browser already
/// shows for it, in all four languages (the texts live in the browser's language files, so there is one copy). <see cref="ByKind"/>
/// holds the keys that differ for one kind of channel and wins over <see cref="General"/>. <see cref="UiPrefixes"/> are the key
/// prefixes the guide's bubble translates; a key with another prefix would be shown as the fallback text.
/// </summary>
public static class SetupExplanationKeys
{
    private const string Test = "connection-test.kind.";
    private const string SignIn = "device-code.error.";
    private const string LinkError = "linked-device.error.";
    private const string LinkFailure = "linked-device.failure.";
    private const string Last = "last-error.";

    public static IReadOnlyList<string> UiPrefixes { get; } = [Test, SignIn, LinkError, LinkFailure, Last];

    public static IReadOnlyDictionary<string, string> General { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Of(SourceConnectionTestKind.AuthenticationFailed)] = Test + "authentication-failed",
        [Of(SourceConnectionTestKind.ServerUnreachable)] = Test + "server-unreachable",
        [Of(SourceConnectionTestKind.TlsFailed)] = Test + "tls-failed",
        [Of(SourceConnectionTestKind.FolderNotFound)] = Test + "folder-not-found",
        [Of(SourceConnectionTestKind.Failed)] = Test + "failed",
        [Of(SourceConnectionTestKind.SignInRequired)] = Test + "sign-in-required",
        [Of(SourceConnectionTestKind.SignInNotConfigured)] = Test + "sign-in-not-configured",
        [Of(SourceConnectionTestKind.SignInServiceUnreachable)] = Test + "sign-in-service-unreachable",
        [Of(SourceConnectionTestKind.SignInAppRejected)] = Test + "sign-in-app-rejected",
        [Of(SourceConnectionTestKind.SignInHalted)] = Test + "sign-in-halted",
        [Of(SourceConnectionTestKind.HostNotAllowed)] = Test + "host-not-allowed",
        [Of(SourceConnectionTestKind.SlackMissingScope)] = Test + "slack-missing-scope",
        [Of(SourceConnectionTestKind.SlackRateLimited)] = Test + "slack-rate-limited",
        [Of(SourceConnectionTestKind.TelegramFloodWait)] = Test + "telegram-flood-wait",
        [Of(SourceConnectionTestKind.TelegramUnreachable)] = Test + "telegram-unreachable",
        [Of(SourceConnectionTestKind.HelperMissing)] = Test + "linked-device-helper-missing",
        [Of(SourceConnectionTestKind.HelperRejected)] = Test + "linked-device-helper-rejected",
        [Of(SourceConnectionTestKind.HelperOutdated)] = Test + "linked-device-helper-outdated",
        [Of(SourceConnectionTestKind.HelperCrashing)] = Test + "linked-device-helper-crashing",
        [Of(SourceConnectionTestKind.NetworkUnreachable)] = Test + "linked-device-network-unreachable",
        [Of(SourceConnectionTestKind.NetworkTemporaryBan)] = Test + "linked-device-temporary-ban",
        [Of(SourceConnectionTestKind.DeviceKeysInUse)] = Test + "linked-device-keys-in-use",
        [Of(SourceConnectionTestKind.MastodonMissingScope)] = Test + "mastodon-missing-scope",
        [Of(SourceConnectionTestKind.MastodonRateLimited)] = Test + "mastodon-rate-limited",
        [Of(SourceConnectionTestKind.HackerNewsUserNotFound)] = Test + "hacker-news-user-not-found",
        [Of(SourceConnectionTestKind.DiscourseRateLimited)] = Test + "discourse-rate-limited",
        [Of(SourceConnectionTestKind.MisskeyRateLimited)] = Test + "misskey-rate-limited",
        [Of(SourceConnectionTestKind.MisskeyChatUnavailable)] = Test + "misskey-chat-unavailable",

        [Of(StartMicrosoftSignInResult.NotConfigured)] = SignIn + "not-configured",
        [Of(StartMicrosoftSignInResult.TooManyPending)] = SignIn + "too-many",
        [Of(StartMicrosoftSignInResult.MicrosoftUnavailable)] = SignIn + "microsoft-unavailable",
        [Of(StartMicrosoftSignInResult.UnknownAccount)] = SignIn + "account-gone",
        [Of(StartMicrosoftSignInResult.NotMicrosoftAccount)] = SignIn + "not-microsoft",
        [Of(StartMicrosoftSignInResult.AccountAlreadyExists)] = SignIn + "exists",
        [Of(StartMicrosoftSignInResult.ClientRejected)] = SignIn + "app-rejected",
        [Of(StartMicrosoftSignInResult.InvalidName)] = SignIn + "invalid",
        [Of(StartMicrosoftSignInResult.MailboxNeedsSignIn)] = SignIn + "mailbox-needs-sign-in",

        [Of(CompleteMicrosoftSignInResult.Declined)] = SignIn + "declined",
        [Of(CompleteMicrosoftSignInResult.Expired)] = SignIn + "expired",
        [Of(CompleteMicrosoftSignInResult.UnknownSignIn)] = SignIn + "ended",
        [Of(CompleteMicrosoftSignInResult.UnknownAccount)] = SignIn + "account-gone",
        [Of(CompleteMicrosoftSignInResult.Failed)] = SignIn + "microsoft-failed",
        [Of(CompleteMicrosoftSignInResult.MailboxRefusedLogin)] = SignIn + "mailbox-refused",
        [Of(CompleteMicrosoftSignInResult.AccountAlreadyExists)] = SignIn + "exists",
        [Of(CompleteMicrosoftSignInResult.ClientRejected)] = SignIn + "app-rejected",
        [Of(CompleteMicrosoftSignInResult.OpenLinksNotVerified)] = SignIn + "open-links-not-verified",

        [Of(StartLinkResult.Invalid)] = LinkError + "invalid",
        [Of(StartLinkResult.LinkPending)] = LinkError + "link-pending",
        [Of(StartLinkResult.HelperUnavailable)] = LinkError + "helper-missing",
        [Of(StartLinkResult.UnknownAccount)] = LinkFailure + "gone",
        [Of(StartLinkResult.NotLinkedDeviceAccount)] = LinkError + "not-linked-device",
        [Of(StartLinkResult.StillLinked)] = LinkError + "still-linked",

        [Of(LinkFailureReason.Expired)] = LinkFailure + "expired",
        [Of(LinkFailureReason.Cancelled)] = LinkFailure + "cancelled",
        [Of(LinkFailureReason.BusinessAccount)] = LinkFailure + "business-account",
        [Of(LinkFailureReason.AlreadyLinked)] = LinkFailure + "already-linked",
        [Of(LinkFailureReason.NetworkRefused)] = LinkFailure + "network-refused",
        [Of(LinkFailureReason.Outdated)] = LinkFailure + "outdated",
        [Of(LinkFailureReason.HelperFailed)] = LinkFailure + "helper-failed",
        [Of(LinkFailureReason.WrongAccount)] = LinkFailure + "wrong-account",

        [Account(nameof(SourceAccountErrors.SignInRequired))] = Last + "sign-in-required",
        [Account(nameof(SourceAccountErrors.SignInNotConfigured))] = Last + "sign-in-not-configured",
        [Account(nameof(SourceAccountErrors.SignInServiceUnreachable))] = Last + "sign-in-unreachable",
        [Account(nameof(SourceAccountErrors.SignInAppRejected))] = Last + "sign-in-app-rejected",
        [Account(nameof(SourceAccountErrors.SlackRateLimited))] = Last + "slack-rate-limited",
        [Account(nameof(SourceAccountErrors.SlackMissingScope))] = Last + "slack-missing-scope",
        [Account(nameof(SourceAccountErrors.SlackSearchUnavailable))] = Last + "slack-search-unavailable",
        [Account(nameof(SourceAccountErrors.SlackUnavailable))] = Last + "slack-unavailable",
        [Account(nameof(SourceAccountErrors.TelegramFloodWait))] = Last + "telegram-flood-wait",
        [Account(nameof(SourceAccountErrors.TelegramUnreachable))] = Last + "telegram-unreachable",
        [Account(nameof(SourceAccountErrors.TelegramTimeLimit))] = Last + "telegram-time-limit",
        [Account(nameof(SourceAccountErrors.TelegramMethodRefused))] = Last + "telegram-method-refused",
        [Account(nameof(SourceAccountErrors.TelegramListIncomplete))] = Last + "telegram-list-incomplete",
        [Account(nameof(SourceAccountErrors.MastodonRateLimited))] = Last + "mastodon-rate-limited",
        [Account(nameof(SourceAccountErrors.MastodonUnavailable))] = Last + "mastodon-unavailable",
        [Account(nameof(SourceAccountErrors.MastodonTimeLimit))] = Last + "mastodon-time-limit",
        [Account(nameof(SourceAccountErrors.MastodonItemTooLarge))] = Last + "mastodon-item-too-large",
        [Account(nameof(SourceAccountErrors.HackerNewsUnavailable))] = Last + "hacker-news-unavailable",
        [Account(nameof(SourceAccountErrors.HackerNewsTimeLimit))] = Last + "hacker-news-time-limit",
        [Account(nameof(SourceAccountErrors.HackerNewsUserGone))] = Last + "hacker-news-user-gone",
        [Account(nameof(SourceAccountErrors.DiscourseUnavailable))] = Last + "discourse-unavailable",
        [Account(nameof(SourceAccountErrors.DiscourseRateLimited))] = Last + "discourse-rate-limited",
        [Account(nameof(SourceAccountErrors.DiscourseTimeLimit))] = Last + "discourse-time-limit",
        [Account(nameof(SourceAccountErrors.MisskeyUnavailable))] = Last + "misskey-unavailable",
        [Account(nameof(SourceAccountErrors.MisskeyRateLimited))] = Last + "misskey-rate-limited",
        [Account(nameof(SourceAccountErrors.MisskeyTimeLimit))] = Last + "misskey-time-limit",
        [Account(nameof(SourceAccountErrors.UnsupportedSourceKind))] = Last + "other",
        [Account(nameof(SourceAccountErrors.MailSkippedAfterFailedPasses))] = Last + "mail-skipped-after-failed-passes",
        [Account(nameof(SourceAccountErrors.HelperMissing))] = Last + "linked-device-helper-missing",
        [Account(nameof(SourceAccountErrors.HelperRejected))] = Last + "linked-device-helper-rejected",
        [Account(nameof(SourceAccountErrors.HelperCrashing))] = Last + "linked-device-helper-crashing",
        [Account(nameof(SourceAccountErrors.HelperOutdated))] = Last + "linked-device-helper-outdated",
        [Account(nameof(SourceAccountErrors.NetworkTemporaryBan))] = Last + "linked-device-temporary-ban",
        [Account(nameof(SourceAccountErrors.DeviceKeysInUse))] = Last + "linked-device-keys-in-use",
        [Account(nameof(SourceAccountErrors.PrimaryDeviceIdle))] = Last + "linked-device-primary-idle",
        [Account(nameof(SourceAccountErrors.NetworkUnreachable))] = Last + "linked-device-network-unreachable",
    };

    public static IReadOnlyDictionary<(SourceKind Kind, string Error), string> ByKind { get; } = new Dictionary<(SourceKind, string), string>
    {
        [(SourceKind.Slack, Of(SourceConnectionTestKind.SignInRequired))] = Test + "slack-sign-in-required",
        [(SourceKind.Slack, Of(SourceConnectionTestKind.Failed))] = Test + "slack-failed",
        [(SourceKind.Telegram, Of(SourceConnectionTestKind.SignInRequired))] = Test + "telegram-sign-in-required",
        [(SourceKind.Telegram, Of(SourceConnectionTestKind.Failed))] = Test + "telegram-failed",
        [(SourceKind.Mastodon, Of(SourceConnectionTestKind.SignInRequired))] = Test + "mastodon-sign-in-required",
        [(SourceKind.Mastodon, Of(SourceConnectionTestKind.Failed))] = Test + "mastodon-failed",
        [(SourceKind.HackerNews, Of(SourceConnectionTestKind.Failed))] = Test + "hacker-news-failed",
        [(SourceKind.Discourse, Of(SourceConnectionTestKind.SignInRequired))] = Test + "discourse-sign-in-required",
        [(SourceKind.Discourse, Of(SourceConnectionTestKind.Failed))] = Test + "discourse-failed",
        [(SourceKind.Misskey, Of(SourceConnectionTestKind.SignInRequired))] = Test + "misskey-sign-in-required",
        [(SourceKind.Misskey, Of(SourceConnectionTestKind.Failed))] = Test + "misskey-failed",
        [(SourceKind.WhatsApp, Of(SourceConnectionTestKind.SignInRequired))] = Test + "linked-device-sign-in-required",
        [(SourceKind.WhatsApp, Of(SourceConnectionTestKind.Failed))] = Test + "linked-device-failed",
        [(SourceKind.Signal, Of(SourceConnectionTestKind.SignInRequired))] = Test + "linked-device-sign-in-required",
        [(SourceKind.Signal, Of(SourceConnectionTestKind.Failed))] = Test + "linked-device-failed",
        [(SourceKind.Slack, Account(nameof(SourceAccountErrors.SignInRequired)))] = Last + "slack-sign-in-required",
        [(SourceKind.Telegram, Account(nameof(SourceAccountErrors.SignInRequired)))] = Last + "telegram-sign-in-required",
        [(SourceKind.Mastodon, Account(nameof(SourceAccountErrors.SignInRequired)))] = Last + "mastodon-sign-in-required",
        [(SourceKind.Discourse, Account(nameof(SourceAccountErrors.SignInRequired)))] = Last + "discourse-sign-in-required",
        [(SourceKind.Misskey, Account(nameof(SourceAccountErrors.SignInRequired)))] = Last + "misskey-sign-in-required",
        [(SourceKind.WhatsApp, Account(nameof(SourceAccountErrors.SignInRequired)))] = Last + "linked-device-sign-in-required",
        [(SourceKind.Signal, Account(nameof(SourceAccountErrors.SignInRequired)))] = Last + "linked-device-sign-in-required",
    };

    public static string? Find(SourceKind kind, string error) =>
        ByKind.TryGetValue((kind, error), out var specific) ? specific : General.GetValueOrDefault(error);

    private static string Of<TEnum>(TEnum value) where TEnum : struct, Enum => SetupErrorCodes.Of(value);

    private static string Account(string constantName) => SetupErrorCodes.OfAccountError(constantName);
}
