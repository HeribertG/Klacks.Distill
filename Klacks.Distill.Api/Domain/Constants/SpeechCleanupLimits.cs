// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The limits of the cleanup guard: the share of the recognised tokens that may be replaced by a term of the name list (at least
/// one), the largest distance of the phonetic codes of such a replacement, the content words a self-correction may drop, the share of
/// content words that may be lost in all, the texts so short that they may only lose fillers, the longest repetition that may be
/// dropped, and the most tokens a text may have to be judged at all (a longer one is refused, which keeps the alignment fast).
/// </summary>
public static class SpeechCleanupLimits
{
    public const double MaxReplacedShare = 0.15;
    public const int MinReplacedAllowed = 1;
    public const int MaxPhoneticDistance = 1;
    public const int MaxCorrectionWords = 10;
    public const double MaxDeletedShare = 0.5;
    public const int ShortTextMaxTokens = 4;
    public const int MaxRepeatedWords = 3;
    public const int MaxTokens = 200;
}
