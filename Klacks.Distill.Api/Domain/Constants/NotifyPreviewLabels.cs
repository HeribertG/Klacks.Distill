// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// Keys stored as the gist of a notify-only note whose message has no text; the UI translates them. Never German text in the API.
/// </summary>
public static class NotifyPreviewLabels
{
    public const string Photo = "preview.photo";
    public const string File = "preview.file";
    public const string Voice = "preview.voice";
    public const string Video = "preview.video";
    public const string Sticker = "preview.sticker";
    public const string Poll = "preview.poll";
    public const string Location = "preview.location";
    public const string Other = "preview.other";
}
