// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using MimeKit;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Builds a parsed mail from raw header lines (a line starting with a space continues the previous one), exactly as the IMAP reader
/// gets it: through <see cref="MimeMessage.Load(Stream, CancellationToken)"/>, so header order and raw values are the parser's own.
/// </summary>
internal static class RawMail
{
    private const string LineBreak = "\r\n";
    private const string Body = "Body";

    internal static MimeMessage Load(IEnumerable<string> headerLines)
    {
        var text = string.Join(LineBreak, headerLines) + LineBreak + LineBreak + Body + LineBreak;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return MimeMessage.Load(stream);
    }
}
