// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.Network;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The shared log line of a failed network call: route, account id, kind and the exception type name; nothing for an Ok reply.
/// </summary>
[TestFixture]
public class NetworkCallLogTests
{
    private const string Route = "item";

    private static readonly Guid AccountId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    [Test]
    public void An_ok_reply_logs_nothing()
    {
        var logs = new LogCapture();
        using var reply = NetworkReply.Success(JsonDocument.Parse("{}"), false);

        NetworkCallLog.EndedIfFailed(new CapturingLogger<NetworkCallLogTests>(logs), Route, AccountId, reply);

        logs.Entries.ShouldBeEmpty();
    }

    [Test]
    public void A_failure_logs_route_account_and_kind()
    {
        var logs = new LogCapture();

        NetworkCallLog.EndedIfFailed(
            new CapturingLogger<NetworkCallLogTests>(logs), Route, AccountId, NetworkReply.Failure(NetworkCallKind.Gone));

        var line = logs.Messages.Single();
        line.ShouldContain(Route);
        line.ShouldContain(AccountId.ToString());
        line.ShouldContain(nameof(NetworkCallKind.Gone));
    }

    [Test]
    public void An_exception_logs_its_type_name()
    {
        var logs = new LogCapture();

        NetworkCallLog.EndedIfFailed(
            new CapturingLogger<NetworkCallLogTests>(logs), Route, AccountId,
            NetworkReply.Failure(NetworkCallKind.Failed, nameof(HttpRequestException)));

        logs.Messages.Single().ShouldContain(nameof(HttpRequestException));
    }
}
