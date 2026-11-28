// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The table of Amendment U, I-2: which failure raised while one mail is processed counts against that mail. A database error of
/// PostgreSQL class 22 (data) or 23 (constraint) counts, read from <see cref="System.Data.Common.DbException.SqlState"/> also through
/// inner exceptions; every other database error, a database refusal without a PostgreSQL error inside, an HTTP, socket, I/O or timeout
/// failure and a cancellation do not; any other exception counts. An aggregate counts when any one of its inner exceptions, walked
/// the same way, counts (so it does not count only when all of them are infrastructure failures); a failure deeper than
/// <see cref="MailFailureClassifier.MaxExceptionDepth"/> or beyond <see cref="MailFailureClassifier.MaxExceptionsWalked"/> walked
/// exceptions does not count.
/// </summary>
[TestFixture]
public class MailFailureClassifierTests
{
    private const string Severity = "ERROR";

    private static IEnumerable<TestCaseData> Cases()
    {
        yield return Case("platform mismatch", new SourcePlatformMismatchException(SourceKind.Imap, MessagePlatform.Slack), true);
        yield return Case("format", new FormatException(), true);
        yield return Case("argument", new ArgumentException(), true);
        yield return Case("invalid operation without a cause", new InvalidOperationException(), true);
        yield return Case("stored reference, value too long (22001)", Stored(Postgres("22001")), true);
        yield return Case("stored reference, invalid text (22P02)", Stored(Postgres("22P02")), true);
        yield return Case("stored reference, unique violation (23505)", Stored(Postgres("23505")), true);
        yield return Case("stored reference, check violation (23514)", Stored(Postgres("23514")), true);
        yield return Case("usage table, foreign key violation (23503)", Usage(Postgres("23503")), true);
        yield return Case("bare data error (22003)", Postgres("22003"), true);
        yield return Case("stored reference, deadlock (40P01)", Stored(Postgres("40P01")), false);
        yield return Case("stored reference, serialization (40001)", Stored(Postgres("40001")), false);
        yield return Case("stored reference, connection failure (08006)", Stored(Postgres("08006")), false);
        yield return Case("stored reference, disk full (53100)", Stored(Postgres("53100")), false);
        yield return Case("stored reference, statement timeout (57014)", Stored(Postgres("57014")), false);
        yield return Case("stored reference, server shutting down (57P01)", Stored(Postgres("57P01")), false);
        yield return Case("stored reference, undefined table (42P01)", Stored(Postgres("42P01")), false);
        yield return Case("usage table, disk full (53100)", Usage(Postgres("53100")), false);
        yield return Case("usage table, disk full raised by a set-based statement", new UsageStorageException(Postgres("53100")), false);
        yield return Case("stored reference, broken connection", Stored(new NpgsqlException("x", new IOException())), false);
        yield return Case("query, transient failure wrapped by the execution strategy",
            new InvalidOperationException("x", new NpgsqlException("x", new TimeoutException())), false);
        yield return Case("query, connection refused", new NpgsqlException("x", new SocketException()), false);
        yield return Case("stored reference refused without a PostgreSQL error (client-side cast)",
            new MessageStorageException(new DbUpdateException("x", new InvalidCastException())), false);
        yield return Case("stored reference, concurrency", new MessageStorageException(new DbUpdateConcurrencyException("x")), false);
        yield return Case("usage table refused without a PostgreSQL error (client-side cast)",
            new UsageStorageException(new DbUpdateException("x", new InvalidCastException())), false);
        yield return Case("usage table, concurrency", new UsageStorageException(new DbUpdateConcurrencyException("x")), false);
        yield return Case("storage exception around an invalid operation", new MessageStorageException(new InvalidOperationException()), false);
        yield return Case("usage storage exception around an invalid operation", new UsageStorageException(new InvalidOperationException()), false);
        yield return Case("an EF refusal without a PostgreSQL error that reaches the classifier unwrapped",
            new DbUpdateException("x", new InvalidCastException()), true);
        yield return Case("http", new HttpRequestException(), false);
        yield return Case("socket", new SocketException(), false);
        yield return Case("io", new IOException(), false);
        yield return Case("timeout", new TimeoutException(), false);
        yield return Case("cancellation", new OperationCanceledException(), false);
        yield return Case("task cancellation", new TaskCanceledException(), false);
        yield return Case("invalid operation around an io failure", new InvalidOperationException("x", new IOException()), false);
        yield return Case("aggregate, infrastructure first and a format failure second",
            new AggregateException(new IOException(), new FormatException()), true);
        yield return Case("aggregate, a format failure first and infrastructure second",
            new AggregateException(new FormatException(), new IOException()), true);
        yield return Case("aggregate of infrastructure failures only", new AggregateException(new IOException(), new HttpRequestException()), false);
        yield return Case("aggregate, a deadlock first and a constraint violation second",
            new AggregateException(Stored(Postgres("40P01")), Stored(Postgres("23505"))), true);
        yield return Case("aggregate of a deadlock and a disk-full refusal", new AggregateException(Stored(Postgres("40P01")), Usage(Postgres("53100"))), false);
        yield return Case("aggregate nested in an aggregate, the counting failure inside",
            new AggregateException(new IOException(), new AggregateException(new TimeoutException(), new ArgumentException())), true);
        yield return Case("storage exception around an aggregate with a format failure",
            new MessageStorageException(new AggregateException(new FormatException())), false);
        yield return Case("aggregate without inner exceptions", new AggregateException(), true);
        yield return Case("a format failure within the depth limit",
            Nested(MailFailureClassifier.MaxExceptionDepth - 1, new FormatException()), true);
        yield return Case("a format failure below the depth limit", Nested(MailFailureClassifier.MaxExceptionDepth, new FormatException()), false);
        yield return Case("an aggregate too wide to walk", new AggregateException(
            Enumerable.Range(0, MailFailureClassifier.MaxExceptionsWalked).Select(_ => (Exception)new IOException())
                .Append(new FormatException())), false);
    }

    private static Exception Nested(int wrappers, Exception innermost)
    {
        var current = innermost;
        for (var wrapper = 0; wrapper < wrappers; wrapper++)
        {
            current = new InvalidOperationException("x", current);
        }

        return current;
    }

    [TestCaseSource(nameof(Cases))]
    public void Classifies(Exception failure, bool counts) =>
        MailFailureClassifier.CountsAgainstMail(failure).ShouldBe(counts);

    [Test]
    public void A_postgres_error_reports_its_class_through_the_common_database_exception() =>
        ((System.Data.Common.DbException)Postgres("23505")).SqlState.ShouldBe("23505");

    private static TestCaseData Case(string name, Exception failure, bool counts) =>
        new TestCaseData(failure, counts).SetName($"{name} counts: {counts}");

    private static PostgresException Postgres(string sqlState) => new("x", Severity, Severity, sqlState);

    private static MessageStorageException Stored(Exception cause) => new(new DbUpdateException("x", cause));

    private static UsageStorageException Usage(Exception cause) => new(new DbUpdateException("x", cause));
}
