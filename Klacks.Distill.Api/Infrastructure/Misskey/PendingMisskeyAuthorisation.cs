// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// One pending Misskey authorisation, in memory only: the server host and name, the MiAuth session, the deadline, when the server may
/// be asked next, the owner's options, the account a renewal is for and, once the server handed the token out, the token in protected
/// form and the identity from the check answer. The plain token is never kept here. At most one poll runs at a time
/// (<see cref="TryBeginPoll"/>). Its string form shows the attempt id and the renewed account id only.
/// </summary>
internal sealed class PendingMisskeyAuthorisation
{
    private int _polling;

    /// <param name="id">The opaque attempt id</param>
    /// <param name="host">The normalised server host</param>
    /// <param name="session">The lower-case UUID v4 of the MiAuth session</param>
    /// <param name="serverName">The cleaned server name from the probe; may be empty</param>
    /// <param name="expiresUtc">The deadline of the attempt</param>
    /// <param name="nextCheckUtc">The earliest time the server may be asked</param>
    /// <param name="options">What the owner chose for a new account</param>
    /// <param name="renewAccountId">The account whose token is renewed, or null</param>
    internal PendingMisskeyAuthorisation(
        Guid id, string host, string session, string serverName, DateTime expiresUtc, DateTime nextCheckUtc,
        MisskeyAuthorisationOptions options, Guid? renewAccountId)
    {
        Id = id;
        Host = host;
        Session = session;
        ServerName = serverName;
        ExpiresUtc = expiresUtc;
        NextCheckUtc = nextCheckUtc;
        Options = options;
        RenewAccountId = renewAccountId;
    }

    internal Guid Id { get; }

    internal string Host { get; }

    internal string Session { get; }

    internal string ServerName { get; }

    internal DateTime ExpiresUtc { get; }

    internal DateTime NextCheckUtc { get; set; }

    internal MisskeyAuthorisationOptions Options { get; }

    internal Guid? RenewAccountId { get; }

    internal string? ProtectedToken { get; set; }

    internal MisskeyIdentity? Identity { get; set; }

    internal bool LastCheckFailed { get; set; }

    internal bool HandedOn { get; set; }

    internal bool TryBeginPoll() => Interlocked.CompareExchange(ref _polling, 1, 0) == 0;

    internal void EndPoll() => Interlocked.Exchange(ref _polling, 0);

    public override string ToString() =>
        $"{nameof(PendingMisskeyAuthorisation)} {{ {nameof(Id)} = {Id}, {nameof(RenewAccountId)} = {RenewAccountId} }}";
}
