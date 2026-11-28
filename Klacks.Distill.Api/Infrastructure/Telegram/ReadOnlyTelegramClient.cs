// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using TL;
using WTelegram;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// The only WTelegram client of Distill (design 5.1). Every request of the library and of Distill that is not part of the unencrypted
/// key exchange passes the sealed override of <see cref="Invoke{T}"/>, which checks it against <see cref="TelegramMethodAllowList"/> for
/// this connection's purpose and throws <see cref="TelegramMethodRefusedException"/> before anything is handed to the library.
/// Updates are disabled at construction, before and after every connect, and again at the start of every allowed request (T0 result
/// R11, Amendment B item 2: the switch belongs to the current data-centre session, which a migration replaces; turning it on is
/// idempotent). The library retries flood waits only up to <see cref="TelegramDefaults.FloodRetryThresholdSeconds"/> and reconnects at
/// most <see cref="TelegramDefaults.MaxAutoReconnects"/> time; the session lives only in memory (byte-array constructor, T0 result R2).
/// <see cref="SendAllowedAsync{T}"/> and <see cref="ConnectReadOnlyAsync"/> are the two seams a test subclass replaces; no class of the
/// API project derives from this one (guard test). <see cref="InLogOutScopeAsync{T}"/> is the only way the log-out passes.
/// </summary>
public class ReadOnlyTelegramClient : Client
{
    private int _logOutScope;

    /// <param name="config">Answers the library's configuration questions</param>
    /// <param name="session">The stored session, or null for a new sign-in</param>
    /// <param name="saveSession">Receives every new state of the session (kept in memory by the caller)</param>
    /// <param name="purpose">Selects the allowed requests</param>
    public ReadOnlyTelegramClient(
        TelegramClientConfig config, byte[]? session, Action<byte[]> saveSession, TelegramConnectionPurpose purpose)
        : base(what => config.Answer(what)!, session!, saveSession)
    {
        Purpose = purpose;
        FloodRetryThreshold = TelegramDefaults.FloodRetryThresholdSeconds;
        MaxAutoReconnects = TelegramDefaults.MaxAutoReconnects;
        DisableUpdates();
    }

    public TelegramConnectionPurpose Purpose { get; }

    public sealed override async Task<T> Invoke<T>(IMethod<T> query)
    {
        if (TelegramMethodAllowList.RefusedRequestName(query, Purpose, Volatile.Read(ref _logOutScope) > 0) is { } refused)
        {
            throw new TelegramMethodRefusedException(refused);
        }

        DisableUpdates();
        return await SendAllowedAsync(query);
    }

    public virtual async Task ConnectReadOnlyAsync()
    {
        DisableUpdates();
        await ConnectAsync();
        DisableUpdates();
    }

    public async Task<T> InLogOutScopeAsync<T>(Func<Task<T>> call)
    {
        Interlocked.Increment(ref _logOutScope);
        try
        {
            return await call();
        }
        finally
        {
            Interlocked.Decrement(ref _logOutScope);
        }
    }

    protected virtual Task<T> SendAllowedAsync<T>(IMethod<T> query) => base.Invoke(query);
}
