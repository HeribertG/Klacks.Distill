// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The text of one notification message. Only <see cref="OwnerNotificationTemplates"/> constructs it, from fixed templates, counts
/// and the validated link; nothing a note, a mail, an account or a model says can become part of it. The string form names the type
/// only.
/// </summary>
public sealed class OwnerNotificationText
{
    internal OwnerNotificationText(string value) => Value = value;

    public string Value { get; }

    public override string ToString() => nameof(OwnerNotificationText);
}
