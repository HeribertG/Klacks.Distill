// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Every write route either needs an unrestricted session (a policy with <c>UnrestrictedSessionRequirement</c>) or stands on the list
/// below with the reason why a session signed in with a recovery code may use it (owner decision 2026-12-06). A new write route fails
/// the first test until it is guarded or listed with a reason; a listed route that is gone or guarded fails the second.
/// </summary>
[TestFixture]
public sealed class UnrestrictedRouteGuardTests
{
    private const string Anonymous = "anonymous: needs no session at all (sign-in, set-up, cancel with the app code)";
    private const string AnnounceGate = "the change waits 48 hours on the recovery way (announce gate in the handler)";
    private const string StepUp = "confirms the own session only; restricted sessions stay restricted";
    private const string NormalWork = "normal work the owner decided to keep open (notes, display names, icons, the assistant, the channel setup guide's own state)";
    private const string Additive =
        "adds something new (or finishes such a start); it is not undone by a cancel of the recovery way: what a restricted session added "
        + "stays until the owner deletes it, which needs an unrestricted session. The shared finish routes (complete, poll, code, password) "
        + "renew an existing account only when the guarded renewal start began them";
    private const string BudgetRaiseRefused =
        "the note language may change; a higher daily token budget is refused to a restricted session in the action (403, same mark)";
    private const string UiLanguage =
        "reports the UI language; the note language follows it only while the owner has not chosen one, a change PUT api/settings allows anyway";
    private const string DeviceToken = "device token only (vault extension); no session of any kind reaches it";
    private const string OwnNotice = "deletes only the asking session's own notice of what its sign-in cancelled (F47); a restricted session never has one";
    private const string OpenPoint = "not on the owner's list of 2026-12-06; open point for the owner";

    private static readonly Dictionary<string, string> AllowList = new(StringComparer.Ordinal)
    {
        ["POST api/session/setup"] = Anonymous,
        ["POST api/session/setup/code"] = Anonymous,
        ["POST api/session/setup/authenticator"] = Anonymous,
        ["POST api/session/setup/passkey/options"] = Anonymous,
        ["POST api/session/login"] = Anonymous,
        ["POST api/session/logout"] = Anonymous,
        ["POST api/session/passkey/options"] = Anonymous,
        ["POST api/session/passkey"] = Anonymous,
        ["POST api/session/pending-changes/cancel"] = Anonymous,
        ["DELETE api/session/pending-changes/notice"] = OwnNotice,
        ["POST api/session/password"] = AnnounceGate,
        ["POST api/session/totp/enrolment"] = AnnounceGate,
        ["POST api/session/totp"] = AnnounceGate,
        ["POST api/session/totp/disable"] = AnnounceGate,
        ["POST api/session/recovery-codes"] = AnnounceGate,
        ["POST api/session/passkeys/options"] = AnnounceGate,
        ["POST api/session/passkeys"] = AnnounceGate,
        ["DELETE api/session/passkeys/{id:guid}"] = AnnounceGate,
        ["POST api/session/step-up"] = StepUp,
        ["POST api/session/step-up/passkey/options"] = StepUp,
        ["POST api/session/step-up/passkey"] = StepUp,
        ["POST api/notes/done"] = NormalWork,
        ["POST api/briefing/seen"] = NormalWork,
        ["PUT api/notes/{messageRefId:guid}/done"] = NormalWork,
        ["DELETE api/notes/{messageRefId:guid}/done"] = NormalWork,
        ["PUT api/notes/{messageRefId:guid}/kept-open"] = NormalWork,
        ["DELETE api/notes/{messageRefId:guid}/kept-open"] = NormalWork,
        ["POST api/notes/{messageRefId:guid}/open-link"] = NormalWork,
        ["POST api/notes/{messageRefId:guid}/recheck"] = NormalWork,
        ["PUT api/source-accounts/{id:guid}/display-name"] = NormalWork,
        ["PUT api/source-accounts/{id:guid}/icon"] = NormalWork,
        ["POST api/source-accounts/{id:guid}/test"] = NormalWork,
        ["POST api/source-accounts/{id:guid}/sign-in-halt/release"] = NormalWork,
        ["POST api/assistant/turns"] = NormalWork,
        ["POST api/assistant/welcome"] = NormalWork,
        ["POST api/assistant/actions/{pendingId:guid}/confirm"] = NormalWork,
        ["DELETE api/assistant/actions/{pendingId:guid}"] = NormalWork,
        ["POST api/assistant/actions/log/{logId:guid}/undo"] = NormalWork,
        ["POST api/vault/device/pair"] = Anonymous,
        ["PUT api/vault/device/vault/key"] = DeviceToken,
        ["POST api/vault/device/entries"] = DeviceToken,
        ["PUT api/vault/device/entries/{id:guid}"] = DeviceToken,
        ["DELETE api/vault/device/entries/{id:guid}"] = DeviceToken,
        ["POST api/channel-setup/auto-open"] = NormalWork,
        ["POST api/channel-setup/choose"] = NormalWork,
        ["POST api/channel-setup/skip/{kind}"] = NormalWork,
        ["POST api/channel-setup/postpone"] = NormalWork,
        ["POST api/channel-setup/finish"] = NormalWork,
        ["POST api/setup-playbook/run"] = NormalWork,
        ["DELETE api/setup-playbook/run"] = NormalWork,
        ["POST api/setup-playbook/run/provider"] = NormalWork,
        ["POST api/speech/transcribe"] = NormalWork,
        ["POST api/speech/synthesize"] = NormalWork,
        ["POST api/speech/glossary"] = Additive,
        ["POST api/pipeline/start"] = NormalWork,
        ["POST api/pipeline/run"] = NormalWork,
        ["POST api/owner-notifications/test"] = NormalWork,
        ["POST api/mailbox-settings/proposal"] = NormalWork,
        ["POST api/llm/providers/discover"] = NormalWork,
        ["POST api/llm/models/sync"] = Additive,
        ["POST api/llm/providers/{providerId}/models/sync"] = Additive,
        ["POST api/llm/models"] = Additive,
        ["POST api/source-accounts"] = Additive,
        ["POST api/hacker-news-accounts"] = Additive,
        ["POST api/mastodon-accounts"] = Additive,
        ["POST api/slack-accounts"] = Additive,
        ["POST api/linked-device-links"] = Additive,
        ["POST api/discourse-accounts/authorisations"] = Additive,
        ["POST api/discourse-accounts/authorisations/{attemptId:guid}/poll"] = Additive,
        ["DELETE api/discourse-accounts/authorisations/{attemptId:guid}"] = Additive,
        ["POST api/misskey-accounts/authorisations"] = Additive,
        ["POST api/misskey-accounts/authorisations/{attemptId:guid}/poll"] = Additive,
        ["DELETE api/misskey-accounts/authorisations/{attemptId:guid}"] = Additive,
        ["POST api/microsoft-sign-ins"] = Additive,
        ["POST api/microsoft-sign-ins/{signInId:guid}/complete"] = Additive,
        ["POST api/telegram-sign-ins"] = Additive,
        ["POST api/telegram-sign-ins/{signInId:guid}/code"] = Additive,
        ["POST api/telegram-sign-ins/{signInId:guid}/code/resend"] = Additive,
        ["POST api/telegram-sign-ins/{signInId:guid}/password"] = Additive,
        ["POST api/telegram-sign-ins/{signInId:guid}/cancel"] = Additive,
        ["PUT api/settings"] = BudgetRaiseRefused,
        ["PUT api/settings/note-language/ui-language"] = UiLanguage,
        ["PUT api/settings/polling"] = OpenPoint,
        ["PUT api/settings/briefing"] = OpenPoint,
        ["PUT api/speech/settings"] = OpenPoint,
        ["PUT api/profile/picture"] = OpenPoint,
    };

    [Test]
    public void Every_write_route_needs_an_unrestricted_session_or_is_listed_with_a_reason()
    {
        var unguarded = WriteRouteScan.Routes.Where(route => !route.Unrestricted && !AllowList.ContainsKey(route.Key)).Select(route => route.Key);

        unguarded.ShouldBeEmpty();
    }

    [Test]
    public void Every_listed_route_exists_is_unguarded_and_anonymous_exactly_when_listed_so()
    {
        var routes = WriteRouteScan.Routes.ToDictionary(route => route.Key, StringComparer.Ordinal);

        AllowList.Keys.Where(key => !routes.TryGetValue(key, out var route) || route.Unrestricted).ShouldBeEmpty();
        AllowList.Where(entry => routes[entry.Key].Anonymous != (entry.Value == Anonymous)).Select(entry => entry.Key).ShouldBeEmpty();
        AllowList.Values.ShouldAllBe(reason => !string.IsNullOrWhiteSpace(reason));
    }
}
