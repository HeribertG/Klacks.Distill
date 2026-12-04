// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The one-time setup code of the internet mode: <see cref="Length"/> characters from <see cref="Alphabet"/> (32 symbols, 5 bits
/// each, 80 bits), shown in groups of <see cref="GroupLength"/> separated by <see cref="GroupSeparator"/>. Spaces and separators are
/// ignored and letters may be typed in lower case. After <see cref="MaxFailedAttempts"/> wrong codes a new code replaces it.
/// </summary>
public static class SetupCodeRules
{
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int Length = 16;
    public const int GroupLength = 4;
    public const char GroupSeparator = '-';
    public const int MaxInputLength = 64;
    public const int MaxFailedAttempts = 6;
    public const string FileName = "setup-code.txt";
}
