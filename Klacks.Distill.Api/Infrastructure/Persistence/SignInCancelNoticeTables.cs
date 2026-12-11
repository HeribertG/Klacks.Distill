// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The table <c>sign_in_cancel_notice</c>: what a sign-in cancelled on the recovery way, per session (cascade with the session). A kind
/// from the six that can wait (<see cref="SecurityAlertTriggers.Waiting"/>) or <see cref="SignInEventKind.SignIn"/> for a signed-out
/// restricted session.
/// </summary>
public static class SignInCancelNoticeTables
{
    public const string Table = "sign_in_cancel_notice";
    public const string SessionIndexName = "ix_sign_in_cancel_notice_session_id";
    public const string KindName = "ck_sign_in_cancel_notice_kind";

    public static string Kind { get; } =
        $"kind IN ({string.Join(", ", SecurityAlertTriggers.Waiting.Append(SignInEventKind.SignIn).Select(kind => (int)kind).Order().Select(kind => kind.ToString(CultureInfo.InvariantCulture)))})";
}
