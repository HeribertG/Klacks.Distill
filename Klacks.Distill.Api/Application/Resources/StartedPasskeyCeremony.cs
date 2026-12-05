// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A started passkey ceremony: the random id for the cookie and the options for the browser. The string form names the type only, so
/// a log line never shows the id.
/// </summary>
/// <param name="CeremonyId">The random id the browser keeps in the HttpOnly cookie</param>
/// <param name="OptionsJson">The options for <c>navigator.credentials</c></param>
public sealed record StartedPasskeyCeremony(string CeremonyId, string OptionsJson)
{
    public override string ToString() => nameof(StartedPasskeyCeremony);
}
