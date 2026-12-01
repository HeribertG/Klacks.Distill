// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Distill's only way to Telegram (decision D3): typed, read-only calls with Distill's own result types. The one real implementation
/// wraps the read-only WTelegram client; tests use a fake. Every call may throw <see cref="Domain.Exceptions.TelegramCallException"/>;
/// a cancelled token abandons the call (the library's own request cannot be cancelled) and the caller disposes the connection.
/// <see cref="LatestSession"/> is the newest session the library saved during this connection, null while it saved none.
/// </summary>
public interface ITelegramConnection : IAsyncDisposable
{
    byte[]? LatestSession { get; }

    Task ConnectAsync(CancellationToken cancellationToken);

    Task<TelegramSentCode> SendCodeAsync(string phoneNumber, CancellationToken cancellationToken);

    Task<TelegramSentCode> ResendCodeAsync(string phoneNumber, string phoneCodeHash, CancellationToken cancellationToken);

    Task<TelegramAuthorizationStep> SignInAsync(string phoneNumber, string phoneCodeHash, string code, CancellationToken cancellationToken);

    Task<TelegramAuthorizationStep> CheckPasswordAsync(string password, CancellationToken cancellationToken);

    Task<TelegramSelf> GetSelfAsync(CancellationToken cancellationToken);

    /// <summary>
    /// One page of the main chat list (folder 0, pinned chats left out), from the top or from <paramref name="offset"/>.
    /// </summary>
    Task<TelegramDialogPage> GetDialogsAsync(TelegramDialogOffset? offset, CancellationToken cancellationToken);

    /// <summary>
    /// The pinned chats of the main chat list.
    /// </summary>
    Task<TelegramDialogPage> GetPinnedDialogsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// At most <paramref name="limit"/> of the newest messages of the chat sent before <paramref name="beforeUtc"/>, newest first
    /// (Telegram's date offset), with what Telegram returned (<see cref="TelegramMessagePage.HighestReturnedId"/> is then the newest
    /// message before that date, 0 when there is none).
    /// </summary>
    Task<TelegramMessagePage> GetHistoryBeforeAsync(TelegramPeer peer, DateTime beforeUtc, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// At most one page of the messages of the chat with an id above <paramref name="afterId"/>, oldest first, directly above it.
    /// </summary>
    Task<TelegramMessagePage> GetHistoryAfterAsync(TelegramPeer peer, int afterId, CancellationToken cancellationToken);

    /// <summary>
    /// At most <paramref name="limit"/> messages of the chat with an id at or below <paramref name="messageId"/>, newest first. When the
    /// message itself no longer exists, Telegram answers with the next older ones: the caller checks the id of the first message.
    /// </summary>
    Task<TelegramMessagePage> GetHistoryUpToAsync(TelegramPeer peer, int messageId, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// One page of the messages of a group that mention the user (Telegram's own filter), newest first, with an id above
    /// <paramref name="afterId"/> and below <paramref name="belowId"/> (0 = from the newest), sent at or after <paramref name="sinceUtc"/>
    /// when it is given.
    /// </summary>
    Task<TelegramMessagePage> SearchMentionsAsync(
        TelegramPeer peer, int afterId, int belowId, DateTime? sinceUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Ends this connection's own Telegram session (the only write to Telegram Distill makes, decision D27).
    /// </summary>
    Task LogOutAsync(CancellationToken cancellationToken);
}
