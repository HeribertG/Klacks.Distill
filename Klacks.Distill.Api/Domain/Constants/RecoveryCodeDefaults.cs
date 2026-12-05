// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The recovery codes (login design §7.1): <see cref="Count"/> codes of <see cref="Length"/> characters each, drawn uniformly from
/// <see cref="Alphabet"/> (no 0, 1, I, L, O, U, so nothing can be mistaken when it is read from paper; 30 symbols, about 49 bits per
/// code). Shown in two groups of <see cref="GroupLength"/> joined by <see cref="GroupSeparator"/>; a typed code is at most
/// <see cref="InputLength"/> characters, and letter case, spaces and separators do not matter.
/// </summary>
public static class RecoveryCodeDefaults
{
    public const int Count = 10;
    public const int Length = 10;
    public const int GroupLength = 5;
    public const char GroupSeparator = '-';
    public const int InputLength = 32;
    public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTVWXYZ";
}
