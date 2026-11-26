// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using MailKit;
using MailKit.Security;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Maps the exception of a failed connection test to a result kind by its type only, so no message text can reach a response.
/// </summary>
internal static class ImapConnectionFailureMapper
{
    internal static SourceConnectionTestKind Map(Exception exception) => exception switch
    {
        SslHandshakeException => SourceConnectionTestKind.TlsFailed,
        System.Security.Authentication.AuthenticationException => SourceConnectionTestKind.TlsFailed,
        AuthenticationException or MailboxLoginRejectedException => SourceConnectionTestKind.AuthenticationFailed,
        FolderNotFoundException => SourceConnectionTestKind.FolderNotFound,
        SocketException or IOException or TimeoutException or OperationCanceledException => SourceConnectionTestKind.ServerUnreachable,
        _ => SourceConnectionTestKind.Failed,
    };
}
