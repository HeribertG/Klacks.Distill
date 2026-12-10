// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using DnsClient;
using DnsClient.Protocol;
using Klacks.Distill.Api.Infrastructure.MailExchangers;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The mail exchanger lookup answers the exchanger names by preference and an empty list for any failure; a cancellation by the caller
/// propagates.
/// </summary>
[TestFixture]
public class DnsMailExchangerLookupTests
{
    private const string Domain = "klacks-software.ch";
    private const int TimeToLive = 3600;

    [Test]
    public async Task The_exchangers_come_back_most_preferred_first()
    {
        var client = Substitute.For<ILookupClient>();
        var response = Substitute.For<IDnsQueryResponse>();
        response.HasError.Returns(false);
        response.Answers.Returns([Mx(20, "mx2.mail.hostpoint.ch."), Mx(10, "mx1.mail.hostpoint.ch.")]);
        client.QueryAsync(Domain, QueryType.MX, QueryClass.IN, Arg.Any<CancellationToken>()).Returns(response);

        var exchangers = await Lookup(client).LookupAsync(Domain, CancellationToken.None);

        exchangers.ShouldBe(["mx1.mail.hostpoint.ch.", "mx2.mail.hostpoint.ch."]);
    }

    [Test]
    public async Task An_error_answer_is_an_empty_list()
    {
        var client = Substitute.For<ILookupClient>();
        var response = Substitute.For<IDnsQueryResponse>();
        response.HasError.Returns(true);
        client.QueryAsync(Domain, QueryType.MX, QueryClass.IN, Arg.Any<CancellationToken>()).Returns(response);

        (await Lookup(client).LookupAsync(Domain, CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_timeout_is_an_empty_list()
    {
        var client = Substitute.For<ILookupClient>();
        client.QueryAsync(Domain, QueryType.MX, QueryClass.IN, Arg.Any<CancellationToken>())
            .ThrowsAsync(new DnsResponseException(DnsResponseCode.ConnectionTimeout));

        (await Lookup(client).LookupAsync(Domain, CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var client = Substitute.For<ILookupClient>();
        client.QueryAsync(Domain, QueryType.MX, QueryClass.IN, Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(cancelled.Token));

        await Should.ThrowAsync<OperationCanceledException>(() => Lookup(client).LookupAsync(Domain, cancelled.Token));
    }

    private static DnsMailExchangerLookup Lookup(ILookupClient client) => new(client, NullLogger<DnsMailExchangerLookup>.Instance);

    private static MxRecord Mx(ushort preference, string exchange) =>
        new(new ResourceRecordInfo(Domain, ResourceRecordType.MX, QueryClass.IN, TimeToLive, 0), preference, DnsString.Parse(exchange));
}
