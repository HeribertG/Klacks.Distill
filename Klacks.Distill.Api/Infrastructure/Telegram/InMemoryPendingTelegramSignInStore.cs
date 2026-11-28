// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Process-wide store of pending Telegram sign-ins behind one lock, modelled on the Microsoft sign-in store. Singleton. The expiry sweep
/// (in <see cref="TryReserve"/>, in the sweeping <c>Find</c>, and periodically through <see cref="TelegramSignInSweeper"/>) takes an expired sign-in only when it can take its gate without waiting, so a running step (which may
/// have just signed the session in) is never disposed under its feet. The accounts with a reserved place are remembered under the same
/// lock until the place is filled or given back, so a second renewal of one account is refused even before the first is added.
/// Disposed by the container when the application stops: every sign-in still held is ended and its connection disposed under its
/// gate, waiting at most <see cref="TelegramSignInRules.ShutdownStepWaitSeconds"/> (on <paramref name="timeProvider"/>) for a running
/// step, so that step keeps its own log-out attempt; a step still running after that bound is left in the store and ends its sign-in
/// itself. Every way a sign-in leaves the store (removed by its step or by cancel, swept, ended at shutdown) also drops its entry in
/// the <see cref="TelegramCallPacer"/>, so the pacer keeps no entry per ended sign-in.
/// </summary>
/// <param name="timeProvider">Drives the bound of the shutdown wait</param>
/// <param name="pacer">Spaces the calls of a sign-in by its id</param>
public sealed class InMemoryPendingTelegramSignInStore(TimeProvider timeProvider, TelegramCallPacer pacer)
    : IPendingTelegramSignInStore, IAsyncDisposable, IDisposable
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, PendingTelegramSignIn> _signIns = [];
    private readonly HashSet<Guid> _reservedAccounts = [];
    private int _reserved;

    public TelegramSignInReservation TryReserve(DateTime nowUtc, Guid? accountId)
    {
        List<PendingTelegramSignIn> expired;
        var reservation = TelegramSignInReservation.Full;
        lock (_gate)
        {
            expired = TakeExpired(nowUtc);
            if (accountId is { } renewed
                && (_reservedAccounts.Contains(renewed) || _signIns.Values.Any(entry => entry.AccountId == renewed)))
            {
                reservation = TelegramSignInReservation.AccountBusy;
            }
            else if (_signIns.Count + _reserved < TelegramDefaults.MaxPendingSignIns)
            {
                _reserved++;
                if (accountId is { } reserved)
                {
                    _reservedAccounts.Add(reserved);
                }

                reservation = TelegramSignInReservation.Reserved;
            }
        }

        foreach (var entry in expired)
        {
            _ = DisposeAndReleaseAsync(entry);
        }

        return reservation;
    }

    public void AddReserved(PendingTelegramSignIn signIn)
    {
        lock (_gate)
        {
            _reserved = Math.Max(0, _reserved - 1);
            ForgetReservedAccount(signIn.AccountId);
            _signIns[signIn.Id] = signIn;
        }
    }

    public void ReleaseReservation(Guid? accountId)
    {
        lock (_gate)
        {
            _reserved = Math.Max(0, _reserved - 1);
            ForgetReservedAccount(accountId);
        }
    }

    public PendingTelegramSignIn? Find(Guid signInId)
    {
        lock (_gate)
        {
            return _signIns.GetValueOrDefault(signInId);
        }
    }

    public PendingTelegramSignIn? Find(Guid signInId, DateTime nowUtc, out bool expired)
    {
        List<PendingTelegramSignIn> swept;
        PendingTelegramSignIn? found;
        lock (_gate)
        {
            swept = TakeExpired(nowUtc);
            found = _signIns.GetValueOrDefault(signInId);
        }

        expired = swept.Exists(entry => entry.Id == signInId);
        foreach (var entry in swept)
        {
            _ = DisposeAndReleaseAsync(entry);
        }

        return found;
    }

    public async Task SweepExpiredAsync(DateTime nowUtc)
    {
        List<PendingTelegramSignIn> swept;
        lock (_gate)
        {
            swept = TakeExpired(nowUtc);
        }

        await Task.WhenAll(swept.Select(DisposeAndReleaseAsync));
    }

    public PendingTelegramSignIn? Remove(Guid signInId)
    {
        PendingTelegramSignIn? removed;
        lock (_gate)
        {
            removed = _signIns.Remove(signInId, out var found) ? found : null;
        }

        if (removed is not null)
        {
            pacer.Forget(signInId);
        }

        return removed;
    }

    public async ValueTask DisposeAsync()
    {
        List<PendingTelegramSignIn> held;
        lock (_gate)
        {
            held = _signIns.Values.ToList();
            _reserved = 0;
            _reservedAccounts.Clear();
        }

        await Task.WhenAll(held.Select(EndAtShutdownAsync));
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    private async Task EndAtShutdownAsync(PendingTelegramSignIn entry)
    {
        using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(TelegramSignInRules.ShutdownStepWaitSeconds), timeProvider);
        try
        {
            await entry.Gate.WaitAsync(bound.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            if (Remove(entry.Id) is { } removed)
            {
                await removed.Connection.DisposeAsync();
            }
        }
        finally
        {
            entry.Gate.Release();
        }
    }

    private List<PendingTelegramSignIn> TakeExpired(DateTime nowUtc)
    {
        var expired = new List<PendingTelegramSignIn>();
        foreach (var entry in _signIns.Values.Where(entry => entry.ExpiresUtc <= nowUtc).ToList())
        {
            if (entry.Gate.Wait(0))
            {
                _signIns.Remove(entry.Id);
                pacer.Forget(entry.Id);
                expired.Add(entry);
            }
        }

        return expired;
    }

    private void ForgetReservedAccount(Guid? accountId)
    {
        if (accountId is { } reserved)
        {
            _reservedAccounts.Remove(reserved);
        }
    }

    private static async Task DisposeAndReleaseAsync(PendingTelegramSignIn entry)
    {
        try
        {
            await entry.Connection.DisposeAsync();
        }
        finally
        {
            entry.Gate.Release();
        }
    }
}
