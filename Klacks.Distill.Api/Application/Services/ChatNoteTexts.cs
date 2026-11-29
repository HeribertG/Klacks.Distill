// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The texts of one language for chat notes written without a model and for the stored group label (values from
/// <see cref="Constants.NotifyOnlyNoteTexts"/> and <see cref="Constants.ChatLabelTexts"/>).
/// </summary>
/// <param name="Topic">Topic with the sender's name as <c>{0}</c></param>
/// <param name="TopicWithoutSender">Topic when the sender's name is not known</param>
/// <param name="Someone">Stands for a sender whose name is not known</param>
/// <param name="AConversation">Stands for a conversation whose label is empty</param>
/// <param name="Direct">Gist sentence of a direct message</param>
/// <param name="Group">Gist sentence of a group message</param>
/// <param name="Thread">Gist sentence of a thread reply, label as <c>{1}</c></param>
/// <param name="Mention">Gist sentence of a mention, label as <c>{1}</c></param>
/// <param name="Reply">Gist sentence of a reply to the owner's message in a group (Telegram), label as <c>{1}</c></param>
/// <param name="Other">Gist sentence of any other message</param>
/// <param name="Reason">Reason of the note</param>
/// <param name="GroupMessageLabel">Conversation label stored as the subject of a group message</param>
/// <param name="TopicFromApp">Topic of a message from a bot or an app, its name as <c>{0}</c></param>
/// <param name="TopicFromUnnamedApp">Topic of a message from a bot or an app whose name is not known</param>
/// <param name="AppSender">Stands for a bot or an app as the sender of a gist sentence, its name as <c>{0}</c></param>
/// <param name="SomeApp">Stands for a bot or an app whose name is not known</param>
/// <param name="Ephemeral">Gist sentence of a disappearing or view-once message: who sent it, nothing of it (design S5)</param>
internal sealed record ChatNoteTexts(
    string Topic,
    string TopicWithoutSender,
    string Someone,
    string AConversation,
    string Direct,
    string Group,
    string Thread,
    string Mention,
    string Reply,
    string Other,
    string Reason,
    string GroupMessageLabel,
    string TopicFromApp,
    string TopicFromUnnamedApp,
    string AppSender,
    string SomeApp,
    string Ephemeral);
