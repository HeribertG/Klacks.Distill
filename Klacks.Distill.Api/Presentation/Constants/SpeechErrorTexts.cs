// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Texts of the validation errors the speech routes add themselves. Like every rule text of this API they name the field and the rule
/// only and never repeat a submitted value.
/// </summary>
public static class SpeechErrorTexts
{
    public const string BodyKey = "$";
    public const string TextKey = "Text";
    public const string TextTooLong = "The field Text is too long once it is prepared for the voice.";
    public const string BodyNotValid = "The body is not a valid synthesis request.";
    public const string AddressNotAllowed = "The field LocalSttUrl is not an allowed address.";
    public const string ReplyVoiceNotAllowed = "The field ReplyVoice is not an allowed voice.";
    public const string AddressRequired = "The field LocalSttUrl is required for this engine.";
}
