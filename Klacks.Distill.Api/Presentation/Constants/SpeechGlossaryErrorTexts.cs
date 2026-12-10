// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Texts of the validation errors of the name list routes. They name the field and the rule only and never repeat a submitted value.
/// </summary>
public static class SpeechGlossaryErrorTexts
{
    public const string TermKey = "Term";
    public const string MishearingsKey = "Mishearings";
    public const string TermNotValid = "The field Term is empty once it is cleaned.";
    public const string TermTaken = "The field Term is already in the name list.";
    public const string MishearingNotValid = "Every entry of the field Mishearings must hold 1 to 60 characters once it is cleaned.";
}
