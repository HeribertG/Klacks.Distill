// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Process-wide store of pending Telegram sign-ins behind one lock, modelled on the Microsoft sign-in store. Singleton. The expiry sweep
/// in <see cref="TryReserve"/> takes an expired sign-in only when it can take its gate without waiting, so a running step (which may
/// have just signed the session in) is never disposed under its feet. Disposed by the container when the application stops: every
/// sign-in still held is dropped and its connection disposed.
/// </summary>
public sealed class InMemoryPendingTelegramSignInStore : IPendingTelegramSignInStore, IAsyncDisposable, IDisposable
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, PendingTelegramSignIn> _signIns = [];
    private int _reserved;

    public bool TryReserve(DateTime nowUtc)
    {
        var expired = new List<PendingTelegramSignIn>();
        bool reserved;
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

            reserved = _signIns.Count + _reserved < TelegramDefaults.MaxPendingSignIns;
            if (reserved)
            {
                _reserved++;
            }
        }

        foreach (var entry in expired)
        {
            _ = DisposeAndReleaseAsync(entry);
        }

        return reserved;
    }

    public void AddReserved(PendingTelegramSignIn signIn)
    {
        lock (_gate)
        {
            _reserved = Math.Max(0, _reserved - 1);
            _signIns[signIn.Id] = signIn;
        }
    }

    public void ReleaseReservation()
    {
        lock (_gate)
        {
            _reserved = Math.Max(0, _reserved - 1);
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
            return all;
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
