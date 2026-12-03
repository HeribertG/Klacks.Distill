// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// What a Misskey server says about itself on the tokenless meta route, after the trust boundary: the version. The server's own name
/// is never taken, because it is text the server chose and must not reach a stored name or the assistant.
/// </summary>
/// <param name="Version">The version text, at most <see cref="MisskeyApiConstants.MaxVersionChars"/> characters</param>
internal sealed record MisskeyServerInfo(string Version)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Version)).Append(" = ").Append(Version);
        return true;
    }
}
