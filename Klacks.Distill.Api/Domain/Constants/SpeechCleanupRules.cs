// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The names of the rules of the cleanup guard, as a refusal names them (and the log): R1 nothing added, R2 replacing only by a
/// term of the name list that sounds alike and never a protected word, R3 dropping only fillers, repetitions and self-corrections,
/// R4 the shape of a self-correction, R5 at most half of the content words lost, R6 a short text loses only fillers; "empty" for an
/// empty answer and "length" for a text with more tokens than the guard judges.
/// </summary>
public static class SpeechCleanupRules
{
    public const string NothingAdded = "R1";
    public const string NarrowReplacement = "R2";
    public const string AllowedDeletion = "R3";
    public const string SelfCorrection = "R4";
    public const string HalfKept = "R5";
    public const string ShortText = "R6";
    public const string Empty = "empty";
    public const string TooLong = "length";
}
