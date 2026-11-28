// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using TL;
using WTelegram;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// The MTProto methods Distill must never send (design 5.1), named here only (never in the API source, where the source guards would
/// trip on the list itself), each as a call of its generated helper. A test proves that the read-only client refuses every one for
/// every purpose before anything is sent.
/// </summary>
internal static class TelegramRefusedMethods
{
    private static readonly InputPeer Peer = InputPeer.Self;
    private static readonly InputChannel Channel = new(1, 1);

    internal static IReadOnlyDictionary<string, Func<Client, Task>> All { get; } = new Dictionary<string, Func<Client, Task>>
    {
        ["messages.readHistory"] = client => client.Messages_ReadHistory(Peer, 1),
        ["channels.readHistory"] = client => client.Channels_ReadHistory(Channel, 1),
        ["messages.readMentions"] = client => client.Messages_ReadMentions(Peer),
        ["messages.readMessageContents"] = client => client.Messages_ReadMessageContents([1]),
        ["channels.readMessageContents"] = client => client.Channels_ReadMessageContents(Channel, [1]),
        ["messages.readReactions"] = client => client.Messages_ReadReactions(Peer),
        ["messages.readEncryptedHistory"] = client => client.Messages_ReadEncryptedHistory(new InputEncryptedChat(), DateTime.UtcNow),
        ["messages.receivedMessages"] = client => client.Messages_ReceivedMessages(1),
        ["messages.receivedQueue"] = client => client.Messages_ReceivedQueue(1),
        ["messages.getMessagesViews"] = client => client.Messages_GetMessagesViews(Peer, [1], false),
        ["account.updateStatus"] = client => client.Account_UpdateStatus(true),
        ["messages.setTyping"] = client => client.Messages_SetTyping(Peer, new SendMessageTypingAction()),
        ["auth.signUp"] = client => client.Auth_SignUp("+41790000000", "hash", "A", "B"),
        ["messages.sendMessage"] = client => client.Messages_SendMessage(Peer, "x", 1),
        ["messages.forwardMessages"] = client => client.Messages_ForwardMessages(Peer, [1], [1], Peer),
        ["messages.editMessage"] = client => client.Messages_EditMessage(Peer, 1, "x"),
        ["messages.deleteMessages"] = client => client.Messages_DeleteMessages([1]),
        ["messages.saveDraft"] = client => client.Messages_SaveDraft(Peer, "x"),
        ["account.resetAuthorization"] = client => client.Account_ResetAuthorization(1),
        ["upload.getFile"] = client => client.Upload_GetFile(new InputDocumentFileLocation(), 0, 1),
        ["updates.getDifference"] = client => client.Updates_GetDifference(1, DateTime.UtcNow, 1),
        ["messages.getUnreadMentions"] = client => client.Messages_GetUnreadMentions(Peer, 0, 0, 1, 0, 0),
        ["contacts.resolveUsername"] = client => client.Contacts_ResolveUsername("x"),
    };
}
