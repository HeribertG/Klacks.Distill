// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The description of one read-only web-source client for the shared guards of <see cref="ReadOnlyClientGuardTests"/>. The files of
/// the provider are every API file in <see cref="Folder"/> and in <c>Infrastructure/Network</c> and every API file whose name holds
/// <see cref="Marker"/>.
/// </summary>
/// <param name="Name">The provider's name, shown in the test name</param>
/// <param name="Folder">The provider's infrastructure folder, such as <c>Infrastructure/Mastodon/</c></param>
/// <param name="Marker">The text every provider file name outside the folders holds</param>
/// <param name="ClientFile">The one file that builds requests</param>
/// <param name="ConstantsFile">The file that declares the name of the HTTP client</param>
/// <param name="HttpClientNameConstant">The constant that names the HTTP client, as <c>Class.Member</c></param>
/// <param name="Templates">The allowed path templates</param>
/// <param name="UserAgent">The user agent the client sends</param>
public sealed record ReadOnlyClientGuardCase(
    string Name,
    string Folder,
    string Marker,
    string ClientFile,
    string ConstantsFile,
    string HttpClientNameConstant,
    IReadOnlyList<string> Templates,
    string UserAgent)
{
    public override string ToString() => Name;
}
