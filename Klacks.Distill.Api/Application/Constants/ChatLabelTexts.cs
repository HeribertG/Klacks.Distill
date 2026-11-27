// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The conversation label stored as the subject of a group message (a group conversation has no name Distill may read), in the four
/// core languages; English serves every other note language. It is chosen by the note language when the message is captured.
/// </summary>
public static class ChatLabelTexts
{
    public const string GroupMessageGerman = "Gruppennachricht";
    public const string GroupMessageEnglish = "Group message";
    public const string GroupMessageFrench = "Message de groupe";
    public const string GroupMessageItalian = "Messaggio di gruppo";
}
