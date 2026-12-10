// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The one-time setup code of the internet mode: <see cref="Length"/> characters from <see cref="Alphabet"/> (32 symbols, 5 bits
/// each, 80 bits), shown in groups of <see cref="GroupLength"/> separated by <see cref="GroupSeparator"/>. Spaces and separators are
/// ignored and letters may be typed in lower case. The code stays the same until the setup is done (no rotation), also across
/// restarts: it is kept in the code file, which the setup deletes and the owner reset deletes too (the next start makes a new one). A
/// code older than <see cref="MaxAgeDays"/> days is replaced by a new one (owner decision 2026-12-10); after
/// <see cref="MaxFailedAttempts"/> wrong codes every check is refused for <see cref="BlockMinutes"/> (one window for all callers),
/// also the right code. The code itself never goes to the log; the server command <see cref="LinkCommand"/> shows it as the setup link.
/// </summary>
public static class SetupCodeRules
{
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int Length = 16;
    public const int GroupLength = 4;
    public const char GroupSeparator = '-';
    public const int MaxInputLength = 64;
    public const int MaxFailedAttempts = 6;
    public const int BlockMinutes = 15;
    public const int MaxAgeDays = 7;
    public const string FileName = "setup-code.txt";
    public const string TemporaryFileSuffix = ".tmp";
    public const string LinkCommand = "distill-setup-link";
}
