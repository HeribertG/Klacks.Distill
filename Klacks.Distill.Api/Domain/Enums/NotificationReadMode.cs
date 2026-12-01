// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How much of a notification's text a reader hands on: <see cref="Text"/> for an account in distill mode, <see cref="Preview"/> for a
/// notify-only account that shows a short preview, <see cref="None"/> for a notify-only account without preview.
/// </summary>
public enum NotificationReadMode
{
    Text = 0,
    Preview = 1,
    None = 2,
}
