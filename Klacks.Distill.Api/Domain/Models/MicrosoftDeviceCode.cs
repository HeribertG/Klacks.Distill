// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Microsoft's answer to a device code request. A class, not a record, so that its text form never shows the device code.
/// </summary>
/// <param name="deviceCode">The code Distill polls with; it never leaves the server</param>
/// <param name="userCode">The code the user types on Microsoft's page</param>
/// <param name="verificationUri">Microsoft's page for the code (https)</param>
/// <param name="expiresInSeconds">Lifetime of both codes</param>
/// <param name="intervalSeconds">Minimum wait between two polls</param>
public sealed class MicrosoftDeviceCode(
    string deviceCode, string userCode, string verificationUri, int expiresInSeconds, int intervalSeconds)
{
    public string DeviceCode { get; } = deviceCode;

    public string UserCode { get; } = userCode;

    public string VerificationUri { get; } = verificationUri;

    public int ExpiresInSeconds { get; } = expiresInSeconds;

    public int IntervalSeconds { get; } = intervalSeconds;
}
