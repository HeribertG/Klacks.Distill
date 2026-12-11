// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Infrastructure.Mail;
using Klacks.Distill.Api.Infrastructure.Security;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Security;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ImapConnectionFailureMapperTests
{
    private const string Text = "text";

    private static IEnumerable<TestCaseData> Failures()
    {
        yield return Case(new AuthenticationException(Text), SourceConnectionTestKind.AuthenticationFailed);
        yield return Case(new MailboxLoginRejectedException(), SourceConnectionTestKind.AuthenticationFailed);
        yield return Case(new SocketException(), SourceConnectionTestKind.ServerUnreachable);
        yield return Case(new PrivateNetworkAccessBlockedException("mail.example.org"), SourceConnectionTestKind.HostNotAllowed);
        yield return Case(new IOException(Text), SourceConnectionTestKind.ServerUnreachable);
        yield return Case(new TimeoutException(), SourceConnectionTestKind.ServerUnreachable);
        yield return Case(new OperationCanceledException(), SourceConnectionTestKind.ServerUnreachable);
        yield return Case(new SslHandshakeException(Text, new InvalidOperationException()), SourceConnectionTestKind.TlsFailed);
        yield return Case(new System.Security.Authentication.AuthenticationException(Text), SourceConnectionTestKind.TlsFailed);
        yield return Case(new FolderNotFoundException(Text), SourceConnectionTestKind.FolderNotFound);
        yield return Case(new ImapProtocolException(Text), SourceConnectionTestKind.Failed);
        yield return Case(new InvalidOperationException(Text), SourceConnectionTestKind.Failed);
    }

    [TestCaseSource(nameof(Failures))]
    public void An_exception_maps_to_its_result_kind(Exception exception, SourceConnectionTestKind expected)
    {
        ImapConnectionFailureMapper.Map(exception).ShouldBe(expected);
    }

    private static TestCaseData Case(Exception exception, SourceConnectionTestKind expected) =>
        new TestCaseData(exception, expected).SetArgDisplayNames(exception.GetType().Name);
}
