// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// Reads the release's <c>SHA256SUMS</c> (the output of <c>sha256sum</c>: hash, blank, an optional <c>*</c>, the file name) only after
/// it matched the pin: <see cref="ExpectedSha256"/> answers the hash of one asset, and only when the file's own SHA-256 is the pinned
/// one and its line of <c>distill-sm-linux-amd64</c> agrees with the pinned hash of that binary.
/// </summary>
public static partial class SignalHelperChecksums
{
    private const string HashGroup = "hash";
    private const string NameGroup = "name";

    /// <param name="checksums">The bytes of <c>SHA256SUMS</c></param>
    /// <param name="pin">The built-in pin</param>
    /// <param name="asset">The asset whose hash is asked</param>
    /// <returns>The lower-case hex hash of the asset, or null when the file is not the pinned one or names the asset not exactly once</returns>
    public static string? ExpectedSha256(byte[] checksums, SignalHelperPin pin, string asset)
    {
        if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(checksums)), pin.ChecksumsSha256, StringComparison.Ordinal))
        {
            return null;
        }

        var lines = Encoding.UTF8.GetString(checksums).Split('\n')
            .Select(line => LinePattern().Match(line.TrimEnd('\r')))
            .Where(match => match.Success)
            .Select(match => (Hash: match.Groups[HashGroup].Value, Name: match.Groups[NameGroup].Value))
            .ToList();
        var linux = lines.Where(line => line.Name == SignalHelperInstallDefaults.LinuxAmd64Asset).ToList();
        var wanted = lines.Where(line => line.Name == asset).ToList();
        return linux.Count == 1 && linux[0].Hash == pin.LinuxAmd64Sha256 && wanted.Count == 1 ? wanted[0].Hash : null;
    }

    [GeneratedRegex(@"^(?<hash>[0-9a-f]{64}) [ *](?<name>[A-Za-z0-9._-]+)$")]
    private static partial Regex LinePattern();
}
