// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Process-wide store of pending Telegram sign-ins behind one lock, modelled on the Microsoft sign-in store. Singleton. The expiry sweep
/// in <see cref="TryReserve"/> takes an expired sign-in only when it can take its gate without waiting, so a running step (which may
/// have just signed the session in) is never disposed under its feet. The accounts with a reserved place are remembered under the same
/// lock until the place is filled or given back, so a second renewal of one account is refused even before the first is added.
/// Disposed by the container when the application stops: every
/// sign-in still held is dropped and its connection disposed.
/// </summary>
public sealed class InMemoryPendingTelegramSignInStore : IPendingTelegramSignInStore, IAsyncDisposable, IDisposable
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, PendingTelegramSignIn> _signIns = [];
    private readonly HashSet<Guid> _reservedAccounts = [];
    private int _reserved;

    public TelegramSignInReservation TryReserve(DateTime nowUtc, Guid? accountId)
    {
        var expired = new List<PendingTelegramSignIn>();
        var reservation = TelegramSignInReservation.Full;
        lock (_gate)
        {
            foreach (var entry in _signIns.Values.Where(entry => entry.ExpiresUtc <= nowUtc).ToList())
            {
                if (entry.Gate.Wait(0))
                {
                    _signIns.Remove(entry.Id);
                    expired.Add(entry);
                }
            }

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

    public PendingTelegramSignIn? Remove(Guid signInId)
    {
        lock (_gate)
        {
            return _signIns.Remove(signInId, out var removed) ? removed : null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var entry in TakeAll())
        {
            await entry.Connection.DisposeAsync();
        }
    }

    public void Dispose()
    {
        foreach (var entry in TakeAll())
        {
            _ = entry.Connection.DisposeAsync().AsTask();
        }
    }

    private List<PendingTelegramSignIn> TakeAll()
    {
        lock (_gate)
        {
            var all = _signIns.Values.ToList();
            _signIns.Clear();
            _reserved = 0;
            _reservedAccounts.Clear();
            return all;
        }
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
