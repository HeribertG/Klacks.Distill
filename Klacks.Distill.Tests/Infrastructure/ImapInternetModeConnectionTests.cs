// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mail;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Application;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The mail connection of a server installation (the internet mode): a mail server in a private, loopback, link-local or reserved
/// network is not connected to, whatever its port answers, unless the owner approved that address for the port, and the
/// connection goes to the address that was checked, without a second look-up of the name. The same account in the local mode is
/// connected to as before, with nothing approved.
/// </summary>
[TestFixture]
public class ImapInternetModeConnectionTests
{
    private const string Secret = "mailbox-secret-7f3a91c2";
    private const string UserName = "user-marker-9b1d";
    private const string PublicName = "mail.example.org";
    private const int ImapsPort = 993;
    private const int GenerousTimeoutSeconds = 30;
    private const int SilentServerTimeoutMilliseconds = 500;

    private static readonly IPAddress PublicAddress = IPAddress.Parse("203.0.113.9");

    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp() => _logs = new LogCapture();

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_loopback_server_gets_the_same_answer_for_an_open_and_a_closed_port_and_is_never_connected_to(bool open)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        if (!open)
        {
            listener.Stop();
        }

        var result = await Tester(new DnsHostAddressResolver())
            .TestAsync(Account(IPAddress.Loopback.ToString(), port), MailboxCredential.Password(Secret), CancellationToken.None);

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(SourceConnectionTestKind.HostNotAllowed);
        if (open)
        {
            listener.Pending().ShouldBeFalse();
        }

        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldContain(nameof(PrivateNetworkAccessBlockedException));
        logged.ShouldNotContain(Secret);
        logged.ShouldNotContain(UserName);
    }

    [TestCase("10.0.0.5")]
    [TestCase("172.16.4.1")]
    [TestCase("192.168.1.20")]
    [TestCase("169.254.169.254")]
    [TestCase("100.64.0.1")]
    [TestCase("::1")]
    [TestCase("fd00::1")]
    [TestCase("fe80::1")]
    [TestCase("::ffff:192.168.1.1")]
    public async Task A_public_name_that_leads_to_a_private_or_reserved_address_is_refused(string address)
    {
        var result = await Tester(Resolving(IPAddress.Parse(address)))
            .TestAsync(Account(PublicName, ImapsPort), MailboxCredential.Password(Secret), CancellationToken.None);

        result.Kind.ShouldBe(SourceConnectionTestKind.HostNotAllowed);
    }

    [Test]
    public async Task A_name_that_leads_to_a_public_and_a_private_address_is_refused()
    {
        var result = await Tester(Resolving(PublicAddress, IPAddress.Parse("10.0.0.5")))
            .TestAsync(Account(PublicName, ImapsPort), MailboxCredential.Password(Secret), CancellationToken.None);

        result.Kind.ShouldBe(SourceConnectionTestKind.HostNotAllowed);
    }

    [Test]
    public async Task The_mail_library_talks_over_the_connection_to_the_checked_address_and_the_name_is_resolved_once()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var serverPort = ((IPEndPoint)server.LocalEndpoint).Port;
        var resolver = Resolving(PublicAddress);
        var opened = new List<(IPAddress Address, int Port)>();
        var guard = new PrivateNetworkBlockingConnectCallback(resolver, async (address, port, token) =>
        {
            opened.Add((address, port));
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(IPAddress.Loopback, serverPort, token);
            return socket;
        });
        var tester = new ImapConnectionTester(
            new ImapFolderConnector(InternetMode(), guard),
            new CapturingLogger<ImapConnectionTester>(_logs),
            TimeSpan.FromMilliseconds(SilentServerTimeoutMilliseconds));

        var result = await tester.TestAsync(Account(PublicName, ImapsPort, useSsl: false), MailboxCredential.Password(Secret), CancellationToken.None);

        result.Kind.ShouldBe(SourceConnectionTestKind.ServerUnreachable);
        opened.ShouldBe([(PublicAddress, ImapsPort)]);
        server.Pending().ShouldBeTrue();
        await resolver.Received(1).ResolveAsync(PublicName, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_local_mode_still_connects_to_a_server_on_the_own_computer()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var port = ((IPEndPoint)server.LocalEndpoint).Port;
        var tester = new ImapConnectionTester(
            new ImapFolderConnector(Options.Create(new DeploymentOptions()), new DnsHostAddressResolver(), NothingApproved()),
            new CapturingLogger<ImapConnectionTester>(_logs),
            TimeSpan.FromMilliseconds(SilentServerTimeoutMilliseconds));

        var result = await tester.TestAsync(
            Account(IPAddress.Loopback.ToString(), port, useSsl: false), MailboxCredential.Password(Secret), CancellationToken.None);

        result.Kind.ShouldBe(SourceConnectionTestKind.ServerUnreachable);
        server.Pending().ShouldBeTrue();
    }

    [Test]
    public async Task An_approved_server_on_the_own_computer_is_connected_to_on_the_approved_port_only()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        using var other = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        other.Start();
        var port = ((IPEndPoint)server.LocalEndpoint).Port;
        var otherPort = ((IPEndPoint)other.LocalEndpoint).Port;
        var approvals = NothingApproved();
        approvals.Replace([new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = "127.0.0.1/32", Port = port }]);
        var tester = new ImapConnectionTester(
            new ImapFolderConnector(InternetMode(), new DnsHostAddressResolver(), approvals),
            new CapturingLogger<ImapConnectionTester>(_logs),
            TimeSpan.FromMilliseconds(SilentServerTimeoutMilliseconds));

        var approved = await tester.TestAsync(
            Account(IPAddress.Loopback.ToString(), port, useSsl: false), MailboxCredential.Password(Secret), CancellationToken.None);
        var notApproved = await tester.TestAsync(
            Account(IPAddress.Loopback.ToString(), otherPort, useSsl: false), MailboxCredential.Password(Secret), CancellationToken.None);

        approved.Kind.ShouldBe(SourceConnectionTestKind.ServerUnreachable);
        server.Pending().ShouldBeTrue();
        notApproved.Kind.ShouldBe(SourceConnectionTestKind.HostNotAllowed);
        other.Pending().ShouldBeFalse();
    }

    [Test]
    public async Task An_approved_network_lets_a_name_through_only_while_it_leads_into_that_network()
    {
        var approvals = NothingApproved();
        approvals.Replace([new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = "192.168.1.0/24", Port = ImapsPort }]);
        var opened = new List<IPAddress>();
        ImapConnectionTester TesterFor(IPAddress resolved) => new(
            new ImapFolderConnector(
                InternetMode(),
                new PrivateNetworkBlockingConnectCallback(Resolving(resolved), approvals, null, (address, _, _) =>
                {
                    opened.Add(address);
                    throw new SocketException((int)SocketError.ConnectionRefused);
                })),
            new CapturingLogger<ImapConnectionTester>(_logs),
            TimeSpan.FromSeconds(GenerousTimeoutSeconds));

        var inside = await TesterFor(IPAddress.Parse("192.168.1.20"))
            .TestAsync(Account(PublicName, ImapsPort), MailboxCredential.Password(Secret), CancellationToken.None);
        var outside = await TesterFor(IPAddress.Parse("192.168.2.20"))
            .TestAsync(Account(PublicName, ImapsPort), MailboxCredential.Password(Secret), CancellationToken.None);

        inside.Kind.ShouldBe(SourceConnectionTestKind.ServerUnreachable);
        outside.Kind.ShouldBe(SourceConnectionTestKind.HostNotAllowed);
        opened.ShouldBe([IPAddress.Parse("192.168.1.20")]);
    }

    [Test]
    public async Task A_server_that_never_accepts_the_connection_ends_at_the_connect_time_limit_as_not_reachable()
    {
        var guard = new PrivateNetworkBlockingConnectCallback(Resolving(PublicAddress), async (_, _, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new Socket(SocketType.Stream, ProtocolType.Tcp);
        });
        var tester = new ImapConnectionTester(
            new ImapFolderConnector(InternetMode(), guard) { ConnectTimeoutMilliseconds = SilentServerTimeoutMilliseconds },
            new CapturingLogger<ImapConnectionTester>(_logs),
            TimeSpan.FromSeconds(GenerousTimeoutSeconds));
        var started = Stopwatch.GetTimestamp();

        var result = await tester.TestAsync(Account(PublicName, ImapsPort), MailboxCredential.Password(Secret), CancellationToken.None);

        result.Kind.ShouldBe(SourceConnectionTestKind.ServerUnreachable);
        Stopwatch.GetElapsedTime(started).ShouldBeLessThan(TimeSpan.FromSeconds(GenerousTimeoutSeconds / 2));
    }

    private ImapConnectionTester Tester(IHostAddressResolver resolver) =>
        new(
            new ImapFolderConnector(InternetMode(), resolver, NothingApproved()),
            new CapturingLogger<ImapConnectionTester>(_logs),
            TimeSpan.FromSeconds(GenerousTimeoutSeconds));

    private static ApprovedPrivateDestinations NothingApproved() => new(new FixedLocalAddressSource());

    private static IOptions<DeploymentOptions> InternetMode() => Options.Create(new DeploymentOptions { Mode = DeploymentMode.Internet });

    private static IHostAddressResolver Resolving(params IPAddress[] addresses)
    {
        var resolver = Substitute.For<IHostAddressResolver>();
        resolver.ResolveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(addresses);
        return resolver;
    }

    private static SourceAccount Account(string host, int port, bool useSsl = true) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, DisplayName = "Test", Host = host, Port = port,
        UseSsl = useSsl, UserName = UserName, ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true,
    };
}
