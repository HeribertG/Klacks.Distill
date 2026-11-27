// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The subject of a chat message reference is a conversation label, never text of the message: the DM partner's name, the fixed
/// group label, or <c>#channel</c>, with <see cref="ThreadSuffix"/> when the message sits in a thread. Labels are stored as Slack
/// names them and are not translated.
/// </summary>
public static class ChatSubject
{
    public const string ThreadSuffix = " (Thread)";
    public const string GroupMessageLabel = "Gruppennachricht";
    public const string ChannelPrefix = "#";

    public static string Build(string label, bool inThread) => inThread ? label + ThreadSuffix : label;

    public static string LabelOf(string subject) =>
        subject.EndsWith(ThreadSuffix, StringComparison.Ordinal) ? subject[..^ThreadSuffix.Length] : subject;

    public static string Channel(string channelName) => ChannelPrefix + channelName;
}
