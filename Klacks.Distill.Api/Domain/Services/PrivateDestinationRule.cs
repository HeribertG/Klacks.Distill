// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// What can be approved as a private destination of the internet mode. Approvable are addresses and networks that lie wholly in a
/// private range (RFC 1918, the shared range 100.64.0.0/10, IPv6 unique-local) and a single loopback address, which needs a port.
/// Never approvable are link-local addresses (169.254.0.0/16 and fe80::/10, where cloud providers keep their internal services), the
/// service addresses cloud providers keep inside otherwise approvable ranges (<see cref="ServiceAddresses"/>), the unspecified
/// address, multicast, broadcast and reserved ranges, and IPv6 forms that carry an IPv4 address (the plain IPv4 address is entered
/// instead). Everything else is a public address and needs no approval. An IPv4-mapped IPv6 address counts as its IPv4 address.
/// </summary>
public static class PrivateDestinationRule
{
    private const char PrefixSeparator = '/';
    private const char ScopeSeparator = '%';
    private const char OpeningBracket = '[';
    private const char ClosingBracket = ']';
    private const int IPv4Bits = 32;
    private const int IPv6Bits = 128;
    private const int MappedPrefixBits = 96;
    private const int BitsPerByte = 8;
    private const byte FullByte = 0xFF;

    private static readonly IPNetwork[] ApprovableRanges =
        Networks("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "100.64.0.0/10", "fc00::/7");

    private static readonly IPNetwork[] LoopbackRanges = Networks("127.0.0.0/8", "::1/128");

    private static readonly IPNetwork[] NeverApprovableRanges = Networks(
        "0.0.0.0/8", "169.254.0.0/16", "192.0.0.0/24", "198.18.0.0/15", "224.0.0.0/3",
        "::/96", "64:ff9b::/96", "2002::/16", "fe80::/10", "fec0::/10", "ff00::/8");

    private static readonly IPNetwork[] ServiceAddresses =
        Networks("100.100.100.200/32", "fd00:ec2::/32", "fd20:ce::254/128", "fd00:c1::a9fe:a9fe/128");

    /// <summary>
    /// The address as the rule compares it: an IPv4-mapped IPv6 address becomes its IPv4 address, and an IPv6 address loses its
    /// scope (a scope names an interface of this machine, not another address).
    /// </summary>
    /// <param name="address">The address to compare</param>
    public static IPAddress Normalise(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4();
        }

        return address is { AddressFamily: AddressFamily.InterNetworkV6, ScopeId: not 0 } ? new IPAddress(address.GetAddressBytes()) : address;
    }

    public static PrivateDestinationClass Classify(IPAddress address)
    {
        address = Normalise(address);
        if (ContainedIn(address, LoopbackRanges))
        {
            return PrivateDestinationClass.ApprovableWithPort;
        }

        if (ContainedIn(address, ServiceAddresses) || ContainedIn(address, NeverApprovableRanges))
        {
            return PrivateDestinationClass.NeverApprovable;
        }

        return ContainedIn(address, ApprovableRanges) ? PrivateDestinationClass.Approvable : PrivateDestinationClass.NotPrivate;
    }

    /// <summary>
    /// The class of an entry. A network of more than one address is approvable only when it lies wholly inside one approvable range
    /// (a service address inside it stays refused when a connection is opened); a network that only touches a private, loopback or
    /// reserved range is never approvable, and loopback is approvable as a single address only.
    /// </summary>
    /// <param name="network">The network of the entry</param>
    public static PrivateDestinationClass Classify(IPNetwork network)
    {
        if (IsSingleAddress(network))
        {
            return Classify(network.BaseAddress);
        }

        if (ApprovableRanges.Any(range => Within(network, range)) && !ServiceAddresses.Any(range => Within(network, range)))
        {
            return PrivateDestinationClass.Approvable;
        }

        IPNetwork[][] special = [ApprovableRanges, LoopbackRanges, NeverApprovableRanges];
        return special.Any(ranges => ranges.Any(range => Overlaps(network, range)))
            ? PrivateDestinationClass.NeverApprovable
            : PrivateDestinationClass.NotPrivate;
    }

    public static bool IsSingleAddress(IPNetwork network) => network.PrefixLength == BitsOf(network.BaseAddress);

    /// <summary>The last address of a network.</summary>
    /// <param name="network">The network</param>
    public static IPAddress LastAddress(IPNetwork network)
    {
        var bytes = network.BaseAddress.GetAddressBytes();
        for (var index = 0; index < bytes.Length; index++)
        {
            var keptBits = Math.Clamp(network.PrefixLength - (index * BitsPerByte), 0, BitsPerByte);
            bytes[index] |= (byte)(FullByte >> keptBits);
        }

        return new IPAddress(bytes);
    }

    /// <summary>The text shown for an entry: a single address without its prefix length, a network with it.</summary>
    /// <param name="network">The network of the entry</param>
    public static string Display(IPNetwork network) => IsSingleAddress(network) ? network.BaseAddress.ToString() : network.ToString();

    /// <summary>
    /// Reads an address or a network in CIDR form. An IPv4 address counts only in its four-number form, an address with a scope or
    /// in brackets (the form with a port behind it, whose port would be dropped unseen) is refused, bits behind the prefix length are cleared, and an IPv4-mapped IPv6 address is read as its IPv4 address.
    /// </summary>
    /// <param name="text">The text of the owner or of a stored row</param>
    /// <param name="network">The network that was read</param>
    public static bool TryParse(string? text, out IPNetwork network)
    {
        network = default;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Length > PrivateDestinationLimits.MaxDestinationLength
            || trimmed.Contains(ScopeSeparator)
            || trimmed.Contains(OpeningBracket)
            || trimmed.Contains(ClosingBracket))
        {
            return false;
        }

        var separator = trimmed.IndexOf(PrefixSeparator);
        var addressText = separator < 0 ? trimmed : trimmed[..separator];
        if (!IPAddress.TryParse(addressText, out var address)
            || (address.AddressFamily == AddressFamily.InterNetwork && !string.Equals(address.ToString(), addressText, StringComparison.Ordinal)))
        {
            return false;
        }

        var prefixLength = BitsOf(address);
        if (separator >= 0
            && (!int.TryParse(trimmed[(separator + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out prefixLength)
                || prefixLength > BitsOf(address)))
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            if (prefixLength < MappedPrefixBits)
            {
                return false;
            }

            address = address.MapToIPv4();
            prefixLength -= MappedPrefixBits;
        }

        network = new IPNetwork(Masked(address, prefixLength), prefixLength);
        return true;
    }

    private static int BitsOf(IPAddress address) => address.AddressFamily == AddressFamily.InterNetwork ? IPv4Bits : IPv6Bits;

    private static bool ContainedIn(IPAddress address, IPNetwork[] ranges) => ranges.Any(range => range.Contains(address));

    private static bool Within(IPNetwork network, IPNetwork range) =>
        network.PrefixLength >= range.PrefixLength && range.Contains(network.BaseAddress);

    private static bool Overlaps(IPNetwork first, IPNetwork second) =>
        first.Contains(second.BaseAddress) || second.Contains(first.BaseAddress);

    private static IPAddress Masked(IPAddress address, int prefixLength)
    {
        var bytes = address.GetAddressBytes();
        for (var index = 0; index < bytes.Length; index++)
        {
            var keptBits = Math.Clamp(prefixLength - (index * BitsPerByte), 0, BitsPerByte);
            bytes[index] &= (byte)(FullByte << (BitsPerByte - keptBits));
        }

        return new IPAddress(bytes);
    }

    private static IPNetwork[] Networks(params string[] values) => [.. values.Select(value => IPNetwork.Parse(value))];
}
