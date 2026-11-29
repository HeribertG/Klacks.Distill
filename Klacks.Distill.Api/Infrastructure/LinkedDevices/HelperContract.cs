// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The helper contract of <c>docs/helper-contract.md</c> as code: its version (Distill supports exactly the major <see cref="Major"/>;
/// a helper with another major is refused), the framing limit (<see cref="MaxLineBytes"/> in both directions, a longer line is a
/// protocol fault), the message type names of both directions, the reasons of <c>linkFailed</c> and the field names Distill reads or
/// writes. Nothing here names a
/// network except the two wire values of <c>hello.network</c>.
/// </summary>
public static class HelperContract
{
    public const int Major = 1;
    public const int Minor = 0;
    public const int MaxLineBytes = 65536;
    public const char LineEnd = '\n';
    public const char VersionSeparator = '.';

    public const string TypeField = "t";

    public const string Start = "start";
    public const string Link = "link";
    public const string CancelLink = "cancelLink";
    public const string Connect = "connect";
    public const string Disconnect = "disconnect";
    public const string Ack = "ack";
    public const string Nack = "nack";
    public const string Configure = "configure";
    public const string Status = "status";
    public const string Unlink = "unlink";
    public const string Shutdown = "shutdown";

    public const string Hello = "hello";
    public const string State = "state";
    public const string LinkStep = "linkStep";
    public const string Linked = "linked";
    public const string LinkFailed = "linkFailed";
    public const string Message = "message";
    public const string Revoked = "revoked";
    public const string Drained = "drained";
    public const string Heartbeat = "heartbeat";
    public const string Unlinked = "unlinked";
    public const string Error = "error";
    public const string Bye = "bye";

    public const string ModeDrain = "drain";
    public const string ModeStay = "stay";
    public const string MethodQr = "qr";
    public const string MethodCode = "code";
    public const string LogLevelWarning = "warning";

    public const string LinkFailedExpired = "expired";
    public const string LinkFailedCancelled = "cancelled";
    public const string LinkFailedBusinessAccount = "businessAccount";
    public const string LinkFailedAlreadyLinked = "alreadyLinked";
    public const string LinkFailedNetworkRefused = "networkRefused";
    public const string LinkFailedOutdated = "outdated";

    public static IReadOnlyList<string> LinkFailedReasons { get; } =
    [
        LinkFailedExpired, LinkFailedCancelled, LinkFailedBusinessAccount, LinkFailedAlreadyLinked, LinkFailedNetworkRefused,
        LinkFailedOutdated,
    ];

    public static IReadOnlyList<string> DistillToHelperTypes { get; } =
        [Start, Link, CancelLink, Connect, Disconnect, Ack, Nack, Configure, Status, Unlink, Shutdown];

    public static IReadOnlyList<string> HelperToDistillTypes { get; } =
        [Hello, State, LinkStep, Linked, LinkFailed, Message, Revoked, Drained, Heartbeat, Unlinked, Error, Bye];

    public static string Version => $"{Major}{VersionSeparator}{Minor}";
}
