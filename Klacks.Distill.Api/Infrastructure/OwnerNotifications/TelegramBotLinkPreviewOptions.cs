// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The link preview switch of the send call.
/// </summary>
/// <param name="IsDisabled">True when no preview of a link in the text is shown</param>
internal sealed record TelegramBotLinkPreviewOptions([property: JsonPropertyName("is_disabled")] bool IsDisabled);
