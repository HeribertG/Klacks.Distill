// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Only the failure paths run here, in the local mode, against a closed or silent port on the loopback address; no mail server is
/// contacted. The successful connection and the login cannot be tested without a real IMAP server. The internet mode has its own
/// tests (<see cref="ImapInternetModeConnectionTests"/>).
/// </summary>
[TestFixture]
public class ImapConnectionTesterTests
{
    private const string Secret = "mailbox-secret-5d41402a";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string UserName = "user-marker-4c7e";
    private const int SilentServerTimeoutMilliseconds = 500;
    private const int GenerousTimeoutSeconds = 30;

    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp() => _logs = new LogCapture();

    [Test]
    public async Task A_port_nobody_listens_on_is_reported_as_server_unreachable_and_leaks_nothing()
    {
        var port = FindClosedPort();
        var tester = new ImapConnectionTester(LocalConnector(), new CapturingLogger<ImapConnectionTester>(_logs), TimeSpan.FromSeconds(GenerousTimeoutSeconds));

        var result = await tester.TestAsync(NewAccount(port), MailboxCredential.Password(Secret), CancellationToken.None);

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(SourceConnectionTestKind.ServerUnreachable);
        result.MessageCount.ShouldBeNull();
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Secret);
        logged.ShouldNotContain(UserName);
        logged.ShouldContain(nameof(SocketException));
    }

    [Test]
    public async Task An_access_token_credential_fails_the_same_way_and_the_token_is_not_logged()
    {
        var port = FindClosedPort();
        var tester = new ImapConnectionTester(LocalConnector(), new CapturingLogger<ImapConnectionTester>(_logs), TimeSpan.FromSeconds(GenerousTimeoutSeconds));

        var result = await tester.TestAsync(NewAccount(port), MailboxCredential.AccessToken(AccessToken), CancellationToken.None);

        result.Kind.ShouldBe(SourceConnectionTestKind.ServerUnreachable);
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(AccessToken);
        logged.ShouldNotContain(UserName);
    }

    [Test]
    public async Task A_server_that_accepts_but_never_answers_ends_as_server_unreachable_after_the_timeout()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var tester = new ImapConnectionTester(
            LocalConnector(), new CapturingLogger<ImapConnectionTester>(_logs), TimeSpan.FromMilliseconds(SilentServerTimeoutMilliseconds));

        var result = await tester.TestAsync(NewAccount(port, useSsl: false), MailboxCredential.Password(Secret), CancellationToken.None);

        result.Ok.ShouldBeFalse();
        result.Kind.ShouldBe(SourceConnectionTestKind.ServerUnreachable);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates_instead_of_becoming_a_result()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var tester = new ImapConnectionTester(LocalConnector(), new CapturingLogger<ImapConnectionTester>(_logs), TimeSpan.FromSeconds(GenerousTimeoutSeconds));

        await Should.ThrowAsync<OperationCanceledException>(() => tester.TestAsync(NewAccount(FindClosedPort()), MailboxCredential.Password(Secret), source.Token));
    }

    private static ImapFolderConnector LocalConnector() =>
        new(Options.Create(new DeploymentOptions()), new DnsHostAddressResolver(), new ApprovedPrivateDestinations(new FixedLocalAddressSource()));

    private static int FindClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static SourceAccount NewAccount(int port, bool useSsl = true) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, DisplayName = "Test", Host = IPAddress.Loopback.ToString(), Port = port,
        UseSsl = useSsl, UserName = UserName, ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true,
    };
}
