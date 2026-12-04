// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Reads the device and the address of a sign-in request: the device from the User-Agent in the closed vocabulary
/// (<see cref="UserAgentClassifier"/>; the header itself goes nowhere), the address from the connection, which the forwarded headers
/// of the trusted proxy have already set in the internet mode. An IPv4 address in IPv6 form is written as IPv4, a scope id is dropped;
/// an unknown address stays null.
/// </summary>
public static class SignInDeviceReader
{
    /// <param name="context">The sign-in request</param>
    public static SignInDevice Read(HttpContext context)
    {
        var (platform, browser) = UserAgentClassifier.Classify(context.Request.Headers[HeaderNames.UserAgent].ToString());
        return new SignInDevice(platform, browser, AddressText(context.Connection.RemoteIpAddress));
    }

    private static string? AddressText(IPAddress? address)
    {
        if (address is null)
        {
            return null;
        }

        var plain = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : new IPAddress(address.GetAddressBytes());
        return plain.ToString();
    }
}
