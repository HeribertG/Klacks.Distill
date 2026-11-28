// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The list time of the notes page: the moment the counts were read, which "mark all shown done" sends back so that only notes
/// created on the server up to then can be marked. <see cref="Now"/> takes the clock and cuts it down to whole milliseconds, so the
/// value survives a JavaScript <c>Date</c> unchanged and the database compares exactly the value the client sends back.
/// <see cref="TryParseUtc"/> reads the text form of <see cref="NoteStateLimits.ListedAtFormat"/> and refuses a value without
/// <c>Z</c> or an offset (it would have to be guessed in some zone).
/// </summary>
public static class ListedInstant
{
    public static DateTime Now(TimeProvider timeProvider)
    {
        var ticks = timeProvider.GetUtcNow().UtcTicks;
        return new DateTime(ticks - (ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
    }

    /// <summary>
    /// Reads a list time.
    /// </summary>
    /// <param name="text">The value as sent</param>
    /// <param name="utc">The instant in UTC when the value is valid</param>
    /// <returns>False for null, another form, or a value without <c>Z</c> or an offset</returns>
    public static bool TryParseUtc(string? text, out DateTime utc)
    {
        utc = default;
        if (text is null
            || !DateTime.TryParseExact(
                text, NoteStateLimits.ListedAtFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var withKind)
            || withKind.Kind == DateTimeKind.Unspecified
            || !DateTimeOffset.TryParseExact(
                text, NoteStateLimits.ListedAtFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant))
        {
            return false;
        }

        utc = instant.UtcDateTime;
        return true;
    }
}
