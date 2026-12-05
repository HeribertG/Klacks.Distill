// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The fixed texts of the security alerts in one language. A title per kind of the sign-in log, the names of the sign-in methods, the
/// words for an unknown platform and another browser, the closing advice of a change and of a lock, and the summary (<c>{0}</c> is the count of events).
/// </summary>
/// <param name="Titles">The first words of an alert per kind of the sign-in log</param>
/// <param name="FallbackTitle">The title of a kind without a title of its own</param>
/// <param name="Methods">The name of each sign-in method</param>
/// <param name="UnknownPlatform">The word for a platform that is not known</param>
/// <param name="Advice">The last line of a sign-in or a change: what to do when it was not the owner</param>
/// <param name="LockAdvice">The last line of a lock of the password way: somebody tries passwords, and where the log is</param>
/// <param name="RecoveryLockAdvice">The last line of a lock of the recovery-code way, which counts only attempts with the right password</param>
/// <param name="Summary">The message that sums up the events past the limit, with their count</param>
public sealed record SecurityAlertTemplateSet(
    IReadOnlyDictionary<SignInEventKind, string> Titles,
    string FallbackTitle,
    IReadOnlyDictionary<OwnerAuthMethod, string> Methods,
    string UnknownPlatform,
    string Advice,
    string LockAdvice,
    string RecoveryLockAdvice,
    string Summary)
{
    public override string ToString() => nameof(SecurityAlertTemplateSet);
}
