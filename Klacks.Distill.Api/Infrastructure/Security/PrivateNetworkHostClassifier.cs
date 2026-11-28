// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Classifies the addresses an outbound probe must not reach (taken over from the reference implementation): loopback, private
/// (RFC 1918), link-local (RFC 3927, also the cloud metadata address), the unspecified address, IPv6 unique-local, link-local, site-local
/// and multicast, CGNAT 100.64.0.0/10, 0.0.0.0/8, 192.0.0.0/24, benchmarking 198.18.0.0/15, multicast and reserved 224.0.0.0/3
/// (broadcast included), and IPv4 addresses embedded in IPv4-mapped, NAT64 (64:ff9b::/96), 6to4 (2002::/16) and IPv4-compatible
/// (::/96) IPv6 addresses.
/// </summary>
public static class PrivateNetworkHostClassifier
{
    private const int IPv4AddressByteLength = 4;
    private const int IPv6AddressByteLength = 16;
    private const byte ClassAPrivateFirstOctet = 10;
    private const byte ClassBPrivateFirstOctet = 172;
    private const byte ClassBPrivateSecondOctetLow = 16;
    private const byte ClassBPrivateSecondOctetHigh = 31;
    private const byte ClassCPrivateFirstOctet = 192;
    private const byte ClassCPrivateSecondOctet = 168;
    private const byte LinkLocalFirstOctet = 169;
    private const byte LinkLocalSecondOctet = 254;
    private const byte ThisNetworkFirstOctet = 0;
    private const byte CgnatFirstOctet = 100;
    private const byte CgnatSecondOctetLow = 64;
    private const byte CgnatSecondOctetHigh = 127;
    private const byte IetfProtocolFirstOctet = 192;
    private const byte IetfProtocolSecondOctet = 0;
    private const byte IetfProtocolThirdOctet = 0;
    private const byte BenchmarkFirstOctet = 198;
    private const byte BenchmarkSecondOctetLow = 18;
    private const byte BenchmarkSecondOctetHigh = 19;
    private const byte MulticastAndReservedFirstOctetLow = 224;
    private const int EmbeddedIPv4Offset = 12;
    private const int EmbeddedPrefixLength = 12;
    private const byte SixToFourFirstByte = 0x20;
    private const byte SixToFourSecondByte = 0x02;
    private const int SixToFourEmbeddedIPv4Offset = 2;

    private static readonly byte[] Nat64Prefix = [0x00, 0x64, 0xFF, 0x9B, 0, 0, 0, 0, 0, 0, 0, 0];

    public static bool IsBlockedForOutboundRequest(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address)
            || address.Equals(IPAddress.Any)
            || address.Equals(IPAddress.IPv6Any)
            || address.IsIPv6LinkLocal
            || address.IsIPv6UniqueLocal
            || address.IsIPv6SiteLocal
            || address.IsIPv6Multicast)
        {
            return true;
        }

        var bytes = address.GetAddressBytes();
        if (bytes.Length == IPv4AddressByteLength)
        {
            return IsPrivateIPv4(bytes) || IsReservedIPv4(bytes);
        }

        return TryGetEmbeddedIPv4(bytes, out var embedded) && IsBlockedForOutboundRequest(embedded);
    }

    private static bool IsPrivateIPv4(byte[] bytes) =>
        bytes[0] == ClassAPrivateFirstOctet
        || (bytes[0] == ClassBPrivateFirstOctet && bytes[1] >= ClassBPrivateSecondOctetLow && bytes[1] <= ClassBPrivateSecondOctetHigh)
        || (bytes[0] == ClassCPrivateFirstOctet && bytes[1] == ClassCPrivateSecondOctet)
        || (bytes[0] == LinkLocalFirstOctet && bytes[1] == LinkLocalSecondOctet);

    private static bool IsReservedIPv4(byte[] bytes) =>
        bytes[0] == ThisNetworkFirstOctet
        || (bytes[0] == CgnatFirstOctet && bytes[1] >= CgnatSecondOctetLow && bytes[1] <= CgnatSecondOctetHigh)
        || (bytes[0] == IetfProtocolFirstOctet && bytes[1] == IetfProtocolSecondOctet && bytes[2] == IetfProtocolThirdOctet)
        || (bytes[0] == BenchmarkFirstOctet && bytes[1] >= BenchmarkSecondOctetLow && bytes[1] <= BenchmarkSecondOctetHigh)
        || bytes[0] >= MulticastAndReservedFirstOctetLow;

    private static bool TryGetEmbeddedIPv4(byte[] bytes, out IPAddress embedded)
    {
        embedded = IPAddress.None;
        if (bytes.Length != IPv6AddressByteLength)
        {
            return false;
        }

        int offset;
        if (bytes.AsSpan(0, EmbeddedPrefixLength).SequenceEqual(Nat64Prefix)
            || bytes.AsSpan(0, EmbeddedPrefixLength).IndexOfAnyExcept((byte)0) < 0)
        {
            offset = EmbeddedIPv4Offset;
        }
        else if (bytes[0] == SixToFourFirstByte && bytes[1] == SixToFourSecondByte)
        {
            offset = SixToFourEmbeddedIPv4Offset;
        }
        else
        {
            return false;
        }

        embedded = new IPAddress(bytes.AsSpan(offset, IPv4AddressByteLength));
        return true;
    }
}
