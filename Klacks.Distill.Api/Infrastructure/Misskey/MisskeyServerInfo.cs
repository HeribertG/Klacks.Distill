// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// What a Misskey server says about itself on the tokenless meta route, after the trust boundary: the cleaned name (empty when the
/// server has none) and the version. The string form shows the version only, never the name.
/// </summary>
/// <param name="Name">The cleaned server name, at most <see cref="MisskeyApiConstants.MaxServerNameChars"/> characters, or empty</param>
/// <param name="Version">The version text, at most <see cref="MisskeyApiConstants.MaxVersionChars"/> characters</param>
internal sealed record MisskeyServerInfo(string Name, string Version)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Version)).Append(" = ").Append(Version);
        return true;
    }
}
