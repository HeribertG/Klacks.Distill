// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The limits of the AI correction of a recognised text: the seconds the model gets, its output tokens and sampling temperature,
/// how many glossary terms and characters of terms go with the text, and how far a correction may move away from the recognised text
/// before it is discarded (the share of words that may change, at least <see cref="MinChangedWords"/>; the share of characters that
/// may change, at least <see cref="MinChangedChars"/>; and the share by which the length may grow or shrink, plus a fixed slack in
/// characters for very short texts).
/// </summary>
public static class SpeechCorrectionLimits
{
    public const int ModelTimeLimitSeconds = 3;
    public const int MaxOutputTokens = 1024;
    public const double Temperature = 0;
    public const int MaxTerms = 120;
    public const int MaxTermChars = 3000;
    public const double MaxChangedWordShare = 0.4;
    public const int MinChangedWords = 1;
    public const double MaxChangedCharShare = 0.3;
    public const int MinChangedChars = 4;
    public const int ShortTextMaxWords = 2;
    public const int ShortTextMaxChars = 8;
    public const double MaxLengthChangeShare = 0.4;
    public const int LengthSlackChars = 12;
}
