// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// What one flags-only fetch came to.
/// </summary>
/// <param name="Checked">Read state per UID of a checked stored note (empty when nothing was asked or the fetch failed)</param>
/// <param name="Captured">Read state per UID of a message read in this pass (empty when nothing was asked or the fetch failed)</param>
/// <param name="CheckedAnswered">Per UID of a checked stored note still in the folder whether it carries <c>\Answered</c> (empty when
/// nothing was asked or the fetch failed; a gone UID has no entry)</param>
/// <param name="CapturedAnswered">Per UID of a message read in this pass whether it carries <c>\Answered</c></param>
/// <param name="ConnectionLost">True when the fetch failed because the connection broke; the session must not be logged out then</param>
/// <param name="ErrorType">Type name of the failure, or null when the fetch worked or was not needed</param>
internal sealed record ImapReadStateResult(
    IReadOnlyDictionary<long, SourceReadState> Checked,
    IReadOnlyDictionary<long, SourceReadState> Captured,
    IReadOnlyDictionary<long, bool> CheckedAnswered,
    IReadOnlyDictionary<long, bool> CapturedAnswered,
    bool ConnectionLost,
    string? ErrorType)
{
    internal static readonly ImapReadStateResult Nothing = new(
        new Dictionary<long, SourceReadState>(), new Dictionary<long, SourceReadState>(), new Dictionary<long, bool>(),
        new Dictionary<long, bool>(), false, null);
}
