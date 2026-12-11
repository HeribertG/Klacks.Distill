// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The fixed texts of the security alerts in one language. A title per kind of the sign-in log, the names of the sign-in methods, the
/// words for an unknown platform and another browser, the closing advice (one per kind of change where the steps differ, a general one
/// for the rest, one for a lock), and the summary (<c>{0}</c> is the count of events).
/// </summary>
/// <param name="Titles">The first words of an alert per kind of the sign-in log</param>
/// <param name="FallbackTitle">The title of a kind without a title of its own</param>
/// <param name="Methods">The name of each sign-in method</param>
/// <param name="UnknownPlatform">The word for a platform that is not known</param>
/// <param name="Advice">The last line of a sign-in or a change without an advice of its own: what to do when it was not the owner</param>
/// <param name="KindAdvice">The last line of a change whose kind needs its own steps (check the passkeys, set up the app again, ...)</param>
/// <param name="LockAdvice">The last line of a lock of the password way: somebody tries passwords, and where the log is</param>
/// <param name="RecoveryLockAdvice">The last line of a lock of the recovery-code way, which counts only attempts with the right password</param>
/// <param name="RecoveryAdvice">The last line of a sign-in with a recovery code: how to end that session and its announcements</param>
/// <param name="AnnouncedTitles">The first words of a change announced by a restricted session, per kind</param>
/// <param name="AnnouncedEffective">The line that names when an announced change may be done (<c>{0}</c> is the local date and time)</param>
/// <param name="AnnouncedAdvice">The last line of an announced change: how to cancel it</param>
/// <param name="ReminderPrefix">The first words of a reminder of a change or passkey that still waits</param>
/// <param name="PasskeyTrustedFrom">The line that names when a waiting passkey counts as the owner's (<c>{0}</c> as above)</param>
/// <param name="ReminderAdvice">The last line of a reminder: how to cancel now</param>
/// <param name="CancelLink">The line under an announced change or a reminder with the page that cancels without a sign-in (<c>{0}</c> is
/// its address); left out when Distill has no address to link to</param>
/// <param name="Summary">The message that sums up the events past the limit, with their count</param>
public sealed record SecurityAlertTemplateSet(
    IReadOnlyDictionary<SignInEventKind, string> Titles,
    string FallbackTitle,
    IReadOnlyDictionary<OwnerAuthMethod, string> Methods,
    string UnknownPlatform,
    string Advice,
    IReadOnlyDictionary<SignInEventKind, string> KindAdvice,
    string LockAdvice,
    string RecoveryLockAdvice,
    string RecoveryAdvice,
    IReadOnlyDictionary<SignInEventKind, string> AnnouncedTitles,
    string AnnouncedEffective,
    string AnnouncedAdvice,
    string ReminderPrefix,
    string PasskeyTrustedFrom,
    string ReminderAdvice,
    string CancelLink,
    string Summary)
{
    public override string ToString() => nameof(SecurityAlertTemplateSet);
}
