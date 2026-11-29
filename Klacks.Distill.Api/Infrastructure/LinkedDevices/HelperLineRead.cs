// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The result of reading one line from a helper: a complete line (without its line feed), the end of the stream (a line without a
/// line feed before it is discarded), a line over the limit, or bytes that are not UTF-8. The string form shows the kind and the
/// length only, never the line (it can carry message text or link data).
/// </summary>
/// <param name="Kind">What was read</param>
/// <param name="Text">The line for <see cref="HelperLineReadKind.Line"/>, otherwise null</param>
public sealed record HelperLineRead(HelperLineReadKind Kind, string? Text)
{
    public static HelperLineRead EndOfStream { get; } = new(HelperLineReadKind.End, null);

    public static HelperLineRead TooLong { get; } = new(HelperLineReadKind.TooLong, null);

    public static HelperLineRead NotUtf8 { get; } = new(HelperLineReadKind.NotUtf8, null);

    public static HelperLineRead Of(string text) => new(HelperLineReadKind.Line, text);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind).Append(", Length = ").Append(Text?.Length ?? 0);
        return true;
    }
}
