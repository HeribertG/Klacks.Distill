// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The subject of a chat message reference is a conversation label, never text of the message and never a raw platform id: the DM
/// partner's name, the group label chosen by the note language, or <c>#channel</c>, with <see cref="ThreadSuffix"/> when the message
/// sits in a thread. A label that cannot be resolved stays empty, also in a thread and as a channel, so a caller shows its own
/// wording. Names are stored as the platform gives them and are not translated.
/// </summary>
public static class ChatSubject
{
    public const string ThreadSuffix = " (Thread)";
    public const string ChannelPrefix = "#";

    public static string Build(string label, bool inThread) =>
        string.IsNullOrWhiteSpace(label) ? string.Empty : inThread ? label + ThreadSuffix : label;

    public static string LabelOf(string subject) =>
        subject.EndsWith(ThreadSuffix, StringComparison.Ordinal) ? subject[..^ThreadSuffix.Length] : subject;

    public static string Channel(string channelName) =>
        string.IsNullOrWhiteSpace(channelName) ? string.Empty : ChannelPrefix + channelName;
}
