// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Counts the rejected passwords per mailbox, in memory, so a provider is not asked again and again with a wrong password until it
/// locks the account. The mailbox is the lower-case user name and host, so deleting and adding the account again does not reset the
/// count. After <see cref="SignInHaltDefaults.RejectionLimit"/> rejections since the last success no further try is allowed until the
/// owner releases one; a release allows exactly one try, and a rejection after it halts again. A success forgets the count, and so
/// does a restart. There is no time window. <see cref="Count"/> applies a test result to the count in one step: a connected test forgets
/// the rejections, a rejected password counts and the third one in a row turns into <see cref="SourceConnectionTestKind.SignInHalted"/>,
/// any other result counts nothing.
/// </summary>
public sealed class SignInHaltLedger
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public static string KeyOf(string userName, string host) =>
        userName.Trim().ToLowerInvariant() + SignInHaltDefaults.KeySeparator + host.Trim().ToLowerInvariant();

    public bool MayTry(string key)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry) || entry.Rejections < SignInHaltDefaults.RejectionLimit)
            {
                return true;
            }

            if (!entry.Released)
            {
                return false;
            }

            entry.Released = false;
            return true;
        }
    }

    public SignInRejectionOutcome Rejected(string key)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                entry = new Entry();
                _entries[key] = entry;
            }

            entry.Rejections++;
            return entry.Rejections == SignInHaltDefaults.RejectionLimit ? SignInRejectionOutcome.Halted : SignInRejectionOutcome.Counted;
        }
    }

    public SourceConnectionTestResult Count(string key, SourceConnectionTestResult result)
    {
        if (result.Kind == SourceConnectionTestKind.Connected)
        {
            Succeeded(key);
            return result;
        }

        if (result.Kind != SourceConnectionTestKind.AuthenticationFailed)
        {
            return result;
        }

        return Rejected(key) == SignInRejectionOutcome.Halted
            ? SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInHalted)
            : result;
    }

    public void Succeeded(string key)
    {
        lock (_gate)
        {
            _entries.Remove(key);
        }
    }

    public bool Release(string key)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry) || entry.Rejections < SignInHaltDefaults.RejectionLimit)
            {
                return false;
            }

            entry.Released = true;
            return true;
        }
    }

    public bool IsHalted(string key)
    {
        lock (_gate)
        {
            return _entries.TryGetValue(key, out var entry) && entry.Rejections >= SignInHaltDefaults.RejectionLimit && !entry.Released;
        }
    }

    private sealed class Entry
    {
        public int Rejections { get; set; }

        public bool Released { get; set; }
    }
}
