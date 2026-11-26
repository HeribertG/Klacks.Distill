// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;
using MailKit;
using MailKit.Net.Imap;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// The one list of exception types that describe a broken connection rather than a broken message.
/// </summary>
internal static class ImapConnectionFailures
{
    internal static bool IsConnectionLevel(Exception exception) =>
        exception is IOException
            or ServiceNotConnectedException
            or ImapProtocolException
            or SocketException
            or TimeoutException;
}
