// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The response header of a removed Telegram, WhatsApp or Signal account (design 7.4, D12): whether Distill ended its own Telegram
/// session or its linked device at the source first.
/// </summary>
public static class RemoteLogoutHeaders
{
    public const string HeaderName = "X-Distill-Remote-Logout";
    public const string Done = "done";
    public const string Failed = "failed";
}
