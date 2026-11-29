// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed codes Distill logs about a helper line or a helper process (design D7: never text, names, keys or a library message).
/// A malformed line is logged by its field name and one of these codes only.
/// </summary>
public static class HelperFaultCodes
{
    public const string FromMe = "fromMe";
    public const string BadContext = "badContext";
    public const string BadKey = "badKey";
    public const string BadExternalId = "badExternalId";
    public const string PreviewTooLong = "previewTooLong";
    public const string NameTooLong = "nameTooLong";
    public const string NetworkMismatch = "networkMismatch";
    public const string ForbiddenPreview = "forbiddenPreview";
    public const string WindowExceeded = "windowExceeded";
    public const string LineTooLong = "lineTooLong";
    public const string NotJson = "notJson";
    public const string MissingField = "missingField";
    public const string BadField = "badField";
    public const string UnknownType = "unknownType";
    public const string UnexpectedLine = "unexpectedLine";
    public const string AckUndelivered = "ackUndelivered";
    public const string RevokedUnknown = "revokedUnknown";
    public const string HelloTimeout = "helloTimeout";
    public const string StartTimeout = "startTimeout";
    public const string WrongNetwork = "wrongNetwork";
    public const string UnsupportedContract = "unsupportedContract";
    public const string StderrDropped = "stderrDropped";
    public const string UnknownStderrCode = "unknownStderrCode";
    public const string HeartbeatMissing = "heartbeatMissing";
    public const string StdinBroken = "stdinBroken";
    public const string HandlerFailed = "handlerFailed";
    public const string LineFlood = "lineFlood";
}
