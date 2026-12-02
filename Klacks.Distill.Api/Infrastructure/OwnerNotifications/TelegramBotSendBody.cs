// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The body of the send call: the stored chat, the fixed text and the switch that turns link previews off. There is no markup mode,
/// so nothing in the text is interpreted. The string form names the type only.
/// </summary>
/// <param name="ChatId">The paired chat</param>
/// <param name="Text">The finished notification text</param>
/// <param name="LinkPreviewOptions">The link preview switch</param>
internal sealed record TelegramBotSendBody(
    [property: JsonPropertyName("chat_id")] long ChatId,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("link_preview_options")] TelegramBotLinkPreviewOptions LinkPreviewOptions)
{
    public override string ToString() => nameof(TelegramBotSendBody);
}
