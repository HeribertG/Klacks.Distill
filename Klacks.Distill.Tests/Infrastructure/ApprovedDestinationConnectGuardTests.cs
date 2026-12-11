// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Application;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The connect guard with the owner's approvals: a private address is refused by default, passes only when it is approved for the
/// port, and one unapproved private address among the resolved ones still means that no socket is opened. An approval is an
/// address, so a name that later resolves to another private address is refused. The approvals are asked at every connection. A
/// noted proxy endpoint of the server's own configuration is connected to without the check; a destination behind a proxy is
/// checked as far as this server can see it.
/// </summary>
[TestFixture]
public class ApprovedDestinationConnectGuardTests
{
    private const int ImapsPort = 993;
    private const int ProxyPort = 3128;
    private const string MailName = "mail.office.example";
    private const string ProxyName = "proxy.office.example";

    private static readonly IPAddress MailAddress = IPAddress.Parse("192.168.1.20");
    private static readonly IPAddress OtherPrivateAddress = IPAddress.Parse("192.168.1.99");
    private static readonly IPAddress PublicAddress = IPAddress.Parse("203.0.113.9");
    private static readonly IPAddress ProxyAddress = IPAddress.Parse("10.20.0.3");
    private static readonly SignInDevice Device = new(DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.7");

    private NamedHostAddressResolver _resolver = null!;
    private ApprovedPrivateDestinations _approvals = null!;
    private OperatorProxyEndpoints _proxies = null!;
    private List<(IPAddress Address, int Port)> _opened = null!;
    private List<ApprovedPrivateDestination> _stored = null!;

    [SetUp]
    public void SetUp()
    {
        _resolver = new NamedHostAddressResolver();
        _approvals = new ApprovedPrivateDestinations(new FixedLocalAddressSource());
        _proxies = new OperatorProxyEndpoints();
        _opened = [];
        _stored = [];
    }

    [Test]
    public async Task A_private_address_is_refused_by_default_and_no_socket_is_opened()
    {
        _resolver.Names[MailName] = [MailAddress];

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None));

        _opened.ShouldBeEmpty();
    }

    [Test]
    public async Task An_approved_address_is_connected_to_and_the_socket_goes_to_the_checked_address()
    {
        _resolver.Names[MailName] = [MailAddress];
        Approve("192.168.1.20/32", ImapsPort);

        using var socket = await Guard().ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None);

        _opened.ShouldBe([(MailAddress, ImapsPort)]);
        _resolver.Asked.ShouldBe([MailName]);
    }

    [Test]
    public async Task An_approval_for_another_port_does_not_open_this_port()
    {
        _resolver.Names[MailName] = [MailAddress];
        Approve("192.168.1.20/32", ImapsPort);

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().ConnectSocketAsync(MailName, 5432, CancellationToken.None));

        _opened.ShouldBeEmpty();
    }

    [Test]
    public async Task One_unapproved_private_address_among_the_resolved_ones_means_no_address_is_tried()
    {
        _resolver.Names[MailName] = [PublicAddress, MailAddress, OtherPrivateAddress];
        Approve("192.168.1.20/32");

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None));

        _opened.ShouldBeEmpty();
    }

    [Test]
    public async Task A_public_and_an_approved_private_address_are_tried_one_after_the_other()
    {
        _resolver.Names[MailName] = [PublicAddress, MailAddress];
        Approve("192.168.1.0/24");
        var guard = new PrivateNetworkBlockingConnectCallback(_resolver, _approvals, null, (address, port, _) =>
        {
            _opened.Add((address, port));
            return address.Equals(PublicAddress)
                ? throw new SocketException((int)SocketError.ConnectionRefused)
                : ValueTask.FromResult(new Socket(SocketType.Stream, ProtocolType.Tcp));
        });

        using var socket = await guard.ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None);

        _opened.ShouldBe([(PublicAddress, ImapsPort), (MailAddress, ImapsPort)]);
    }

    [Test]
    public async Task A_never_approvable_address_is_refused_even_when_a_stored_row_covers_it()
    {
        _resolver.Names[MailName] = [IPAddress.Parse("169.254.169.254")];
        Approve("169.254.0.0/16");
        Approve("0.0.0.0/0");

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().ConnectSocketAsync(MailName, 80, CancellationToken.None));

        _opened.ShouldBeEmpty();
    }

    [Test]
    public async Task The_approvals_are_asked_at_every_connection()
    {
        _resolver.Names[MailName] = [MailAddress];
        var guard = Guard();
        Approve("192.168.1.20/32");
        (await guard.ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None)).Dispose();

        _approvals.Replace([]);

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await guard.ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None));
        _opened.Count.ShouldBe(1);
    }

    [Test]
    public async Task Approving_a_name_stores_its_address_and_a_later_answer_with_another_private_address_is_refused()
    {
        _resolver.Names[MailName] = [MailAddress];
        var repository = new InMemoryApprovedPrivateDestinationRepository();
        var internet = Options.Create(new DeploymentOptions { Mode = DeploymentMode.Internet });
        var events = new SignInEventRecorder(new InMemorySignInEventRepository(), TimeProvider.System, NullLogger<SignInEventRecorder>.Instance);
        var lookedUp = await new LookUpPrivateDestinationQueryHandler(new ResolverDestinationNameLookup(_resolver), _approvals, internet)
            .Handle(new LookUpPrivateDestinationQuery(new PrivateDestinationLookupInput { Destination = MailName }), CancellationToken.None);
        var candidate = lookedUp.Candidates.ShouldHaveSingleItem();
        candidate.ShouldBe(new PrivateDestinationCandidate("192.168.1.20", PrivateDestinationClass.Approvable));
        (await new AddPrivateDestinationCommandHandler(repository, _approvals, internet, events, TimeProvider.System)
                .Handle(
                    new AddPrivateDestinationCommand(new PrivateDestinationInput { Network = candidate.Network, Port = ImapsPort }, Device, null),
                    CancellationToken.None))
            .Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);
        repository.Rows.Single().Network.ShouldBe("192.168.1.20/32");
        var guard = Guard();
        (await guard.ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None)).Dispose();
        _opened.ShouldBe([(MailAddress, ImapsPort)]);

        _resolver.Names[MailName] = [OtherPrivateAddress];

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await guard.ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None));
        _resolver.Names[MailName] = [IPAddress.Loopback];
        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await guard.ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None));
        _opened.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_guard_without_approvals_refuses_a_private_address_whatever_the_list_holds()
    {
        _resolver.Names[MailName] = [MailAddress];
        Approve("192.168.1.0/24");
        var guard = new PrivateNetworkBlockingConnectCallback(_resolver, Open);

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await guard.ConnectSocketAsync(MailName, ImapsPort, CancellationToken.None));

        _opened.ShouldBeEmpty();
    }

    [Test]
    public async Task A_noted_proxy_endpoint_with_a_private_address_is_connected_to_and_the_same_host_on_another_port_is_not()
    {
        _resolver.Names[ProxyName] = [ProxyAddress];
        _proxies.Note(ProxyName, ProxyPort);

        using var socket = await Guard().ConnectSocketAsync(ProxyName, ProxyPort, CancellationToken.None);

        _opened.ShouldBe([(ProxyAddress, ProxyPort)]);
        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().ConnectSocketAsync(ProxyName, ImapsPort, CancellationToken.None));
        _opened.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_proxy_endpoint_that_was_not_noted_is_refused_like_any_private_address()
    {
        _resolver.Names[ProxyName] = [ProxyAddress];

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().ConnectSocketAsync(ProxyName, ProxyPort, CancellationToken.None));
    }

    [TestCase("10.0.0.5")]
    [TestCase("127.0.0.1")]
    [TestCase("169.254.169.254")]
    [TestCase("::1")]
    [TestCase("fd00::1")]
    public async Task A_destination_behind_a_proxy_that_is_a_private_address_is_refused(string address) =>
        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().EnsureAllowedAsync(address, 80, true, CancellationToken.None));

    [Test]
    public async Task A_destination_behind_a_proxy_is_refused_when_its_name_leads_to_a_private_address_here()
    {
        _resolver.Names[MailName] = [PublicAddress, MailAddress];

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().EnsureAllowedAsync(MailName, 443, true, CancellationToken.None));
    }

    [Test]
    public async Task A_destination_behind_a_proxy_passes_when_it_is_public_approved_or_only_the_proxy_can_resolve_it()
    {
        _resolver.Names["api.example.org"] = [PublicAddress];
        _resolver.Names[MailName] = [MailAddress];
        Approve("192.168.1.20/32", 443);
        var guard = Guard();

        await guard.EnsureAllowedAsync("api.example.org", 443, true, CancellationToken.None);
        await guard.EnsureAllowedAsync(MailName, 443, true, CancellationToken.None);
        await guard.EnsureAllowedAsync("192.168.1.20", 443, true, CancellationToken.None);
        await guard.EnsureAllowedAsync("only-the-proxy-knows.example", 443, true, CancellationToken.None);

        _opened.ShouldBeEmpty();
        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await guard.EnsureAllowedAsync("192.168.1.20", 8443, true, CancellationToken.None));
    }

    [Test]
    public async Task A_destination_behind_a_proxy_that_only_the_proxy_can_resolve_is_refused_when_the_caller_did_not_get_it_from_the_owner()
    {
        _resolver.Names["api.example.org"] = [PublicAddress];
        var guard = new PrivateNetworkBlockingConnectCallback(_resolver, _proxies);

        await guard.EnsureAllowedAsync("api.example.org", 443, false, CancellationToken.None);

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await guard.EnsureAllowedAsync("only-the-proxy-knows.example", 443, false, CancellationToken.None));
    }

    [Test]
    public async Task A_guard_with_the_proxy_endpoints_and_without_approvals_refuses_an_approved_private_address()
    {
        _resolver.Names[MailName] = [MailAddress];
        Approve("192.168.1.0/24");
        var guard = new PrivateNetworkBlockingConnectCallback(_resolver, _proxies);

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await guard.EnsureAllowedAsync(MailName, 443, true, CancellationToken.None));
        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await guard.ConnectSocketAsync(MailName, 443, CancellationToken.None));
    }

    [Test]
    public async Task A_public_address_of_the_server_itself_is_refused_until_it_is_approved_with_the_port_and_another_public_address_passes()
    {
        var own = IPAddress.Parse("203.0.113.40");
        _approvals = new ApprovedPrivateDestinations(new FixedLocalAddressSource("203.0.113.40"));
        _resolver.Names["same.server.example"] = [own];
        _resolver.Names["api.example.org"] = [PublicAddress];

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().ConnectSocketAsync("same.server.example", ImapsPort, CancellationToken.None));
        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().EnsureAllowedAsync("same.server.example", ImapsPort, true, CancellationToken.None));
        _opened.ShouldBeEmpty();

        Approve("203.0.113.40", ImapsPort);
        (await Guard().ConnectSocketAsync("same.server.example", ImapsPort, CancellationToken.None)).Dispose();
        (await Guard().ConnectSocketAsync("api.example.org", ImapsPort, CancellationToken.None)).Dispose();

        _opened.ShouldBe([(own, ImapsPort), (PublicAddress, ImapsPort)]);
        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await Guard().ConnectSocketAsync("same.server.example", ImapsPort + 1, CancellationToken.None));
    }

    [Test]
    public async Task While_the_own_addresses_are_unknown_a_public_destination_still_connects()
    {
        var local = new FixedLocalAddressSource();
        local.OwnButNotOnAnInterface.Add(PublicAddress);
        _approvals = new ApprovedPrivateDestinations(local);
        _resolver.Names["api.example.org"] = [PublicAddress];

        (await Guard().ConnectSocketAsync("api.example.org", 443, CancellationToken.None)).Dispose();

        _opened.ShouldBe([(PublicAddress, 443)]);
    }

    [Test]
    public async Task A_guard_without_approvals_refuses_a_public_address_of_the_server_itself_only_when_it_was_given_the_own_addresses()
    {
        _resolver.Names["same.server.example"] = [IPAddress.Parse("203.0.113.40")];
        var withOwn = new PrivateNetworkBlockingConnectCallback(_resolver, _proxies, new FixedLocalAddressSource("203.0.113.40"));
        var without = new PrivateNetworkBlockingConnectCallback(_resolver, _proxies);

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await withOwn.EnsureAllowedAsync("same.server.example", 443, false, CancellationToken.None));
        await without.EnsureAllowedAsync("same.server.example", 443, false, CancellationToken.None);
    }

    private PrivateNetworkBlockingConnectCallback Guard() => new(_resolver, _approvals, _proxies, Open);

    private ValueTask<Socket> Open(IPAddress address, int port, CancellationToken cancellationToken)
    {
        _opened.Add((address, port));
        return ValueTask.FromResult(new Socket(SocketType.Stream, ProtocolType.Tcp));
    }

    private void Approve(string network, int? port = null)
    {
        _stored.Add(new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = network, Port = port });
        _approvals.Replace(_stored);
    }
}
