// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using System.Net.Http;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Decides whether a failure raised while one mail was processed counts against that mail (toward
/// <see cref="PipelineDefaults.MaxFailedPassesPerMail"/>) or is a known infrastructure failure that counts nothing. The line, walked over
/// the exception and all its inner exceptions: the first database exception (<see cref="DbException"/>, read through its
/// <see cref="DbException.SqlState"/>, which PostgreSQL's error overrides) decides alone: PostgreSQL class 22 (data error) or 23
/// (constraint violation) counts, whatever table it came from; every other class (connection, timeout, serialization, deadlock,
/// resources, shutdown, a missing table) and a database exception without a state (a client-side connection failure) do not. Without a
/// database exception, an HTTP, socket, I/O or timeout failure or a cancellation anywhere in the chain does not count. A
/// <see cref="MessageStorageException"/> or an EF Core <see cref="DbUpdateException"/> (also its concurrency subclass) without a
/// database exception inside, wrapped or raw from any table (the database layer refused the write before or without PostgreSQL
/// answering, for example a concurrency conflict or a value the client library cannot send) does not count either:
/// it is a doubtful case, and a mailbox that stays blocked is visible while a skipped mail is not. Every other exception (a platform
/// mismatch, an argument, format or invalid-operation exception raised for this mail) counts.
/// </summary>
public static class MailFailureClassifier
{
    private const int SqlStateClassLength = 2;
    private const string DataExceptionClass = "22";
    private const string IntegrityConstraintViolationClass = "23";

    /// <param name="failure">The exception that left the processing of one mail</param>
    /// <returns>True when the failure counts against the mail</returns>
    public static bool CountsAgainstMail(Exception failure)
    {
        var chain = new List<Exception>();
        for (Exception? current = failure; current is not null; current = current.InnerException)
        {
            chain.Add(current);
        }

        if (chain.OfType<DbException>().FirstOrDefault() is { } database)
        {
            return database.SqlState is { Length: >= SqlStateClassLength } state
                && (state.StartsWith(DataExceptionClass, StringComparison.Ordinal)
                    || state.StartsWith(IntegrityConstraintViolationClass, StringComparison.Ordinal));
        }

        return !chain.Any(exception => exception is OperationCanceledException or TimeoutException or HttpRequestException
            or SocketException or IOException or MessageStorageException or DbUpdateException);
    }
}
