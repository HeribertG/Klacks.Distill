// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The cookie that binds a passkey ceremony to the browser that started it (login design §5): only the random ceremony id, HttpOnly,
/// always Secure (passkeys exist only in the internet mode), <c>SameSite=Strict</c> (the ceremony is same-origin), <see cref="Path"/>
/// and no domain, as the <c>__Host-</c> prefix demands. It lives as long as the ceremony and is deleted with the answer.
/// </summary>
public static class PasskeyCookie
{
    public const string Name = "__Host-distill_webauthn";
    public const string Path = "/";
}
