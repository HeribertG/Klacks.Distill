// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// One pending Discourse authorisation, in memory only: the forum host and title, the client id, the nonce, the RSA private key, the
/// device code, the deadline, when the forum may be asked next, the owner's options, the account a renewal is for, and, once the key
/// was collected, the key in protected form. At most one poll runs at a time (<see cref="TryBeginPoll"/>); the private key is used
/// and disposed under one lock, so a sweep never disposes it in the middle of a decryption; it is also disposed right after the first
/// successful decryption, as it has no further use. Its string form shows the attempt id and
/// the renewed account id only.
/// </summary>
internal sealed class PendingDiscourseAuthorisation : IDisposable
{
    private readonly Lock _keyGate = new();
    private readonly RSA _privateKey;
    private int _polling;
    private bool _disposed;
    private bool _keyReleased;

    /// <param name="id">The opaque attempt id</param>
    /// <param name="host">The normalised forum host</param>
    /// <param name="forumTitle">The cleaned forum title; may be empty</param>
    /// <param name="clientId">The client id the key is requested for</param>
    /// <param name="nonce">The nonce the payload must carry</param>
    /// <param name="privateKey">The RSA private key; owned and disposed by this attempt</param>
    /// <param name="deviceCode">The device code of the forum</param>
    /// <param name="expiresUtc">The deadline of the attempt</param>
    /// <param name="nextForumPollUtc">The earliest time the forum may be asked</param>
    /// <param name="intervalSeconds">Seconds between two polls of the forum</param>
    /// <param name="options">What the owner chose for a new account</param>
    /// <param name="renewAccountId">The account whose key is renewed, or null</param>
    internal PendingDiscourseAuthorisation(
        Guid id, string host, string forumTitle, string clientId, string nonce, RSA privateKey, string deviceCode, DateTime expiresUtc,
        DateTime nextForumPollUtc, int intervalSeconds, DiscourseAuthorisationOptions options, Guid? renewAccountId)
    {
        Id = id;
        Host = host;
        ForumTitle = forumTitle;
        ClientId = clientId;
        Nonce = nonce;
        _privateKey = privateKey;
        DeviceCode = deviceCode;
        ExpiresUtc = expiresUtc;
        NextForumPollUtc = nextForumPollUtc;
        IntervalSeconds = intervalSeconds;
        Options = options;
        RenewAccountId = renewAccountId;
    }

    internal Guid Id { get; }

    internal string Host { get; }

    internal string ForumTitle { get; }

    internal string ClientId { get; }

    internal string Nonce { get; }

    internal string DeviceCode { get; }

    internal DateTime ExpiresUtc { get; }

    internal DateTime NextForumPollUtc { get; set; }

    internal int IntervalSeconds { get; }

    internal DiscourseAuthorisationOptions Options { get; }

    internal Guid? RenewAccountId { get; }

    internal string? ProtectedKey { get; set; }

    internal bool HandedOn { get; set; }

    internal bool IsDisposed
    {
        get
        {
            lock (_keyGate)
            {
                return _disposed;
            }
        }
    }

    internal bool TryBeginPoll() => Interlocked.CompareExchange(ref _polling, 1, 0) == 0;

    internal void EndPoll() => Interlocked.Exchange(ref _polling, 0);

    /// <summary>
    /// Decrypts and checks a forum payload with the private key (<see cref="DiscourseKeyPayload.DecryptKey"/>); null when the key is
    /// already disposed or the payload fails any check.
    /// </summary>
    /// <param name="payload">The base64 payload of the forum</param>
    internal string? DecryptKey(string payload)
    {
        lock (_keyGate)
        {
            if (_disposed || _keyReleased)
            {
                return null;
            }

            var key = DiscourseKeyPayload.DecryptKey(_privateKey, payload, Nonce);
            if (key is not null)
            {
                _keyReleased = true;
                _privateKey.Dispose();
            }

            return key;
        }
    }

    public void Dispose()
    {
        lock (_keyGate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _privateKey.Dispose();
        }
    }

    public override string ToString() => $"{nameof(PendingDiscourseAuthorisation)} {{ {nameof(Id)} = {Id}, {nameof(RenewAccountId)} = {RenewAccountId} }}";
}
