// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Design D8, decision (b): a helper runs only when its path and SHA-256 are configured, the path is absolute, the file exists, neither
/// the file nor its folder can be written by Distill's account, its groups or everyone, and the file's SHA-256 equals the configured
/// one (hex, any letter case). Checked in that order; the hash is read only from a protected file. The contract version and the
/// network are checked afterwards from <c>hello</c> (by the helper session). Honest limit: whoever can write Distill's configuration
/// can also change the hash.
/// </summary>
/// <param name="inspector">The write check of the current platform</param>
public sealed class HelperBinaryVerifier(IFileWriteAccessInspector inspector)
{
    public HelperBinaryCheck Verify(HelperBinaryOptions? options)
    {
        if (options is null || string.IsNullOrWhiteSpace(options.Path) || string.IsNullOrWhiteSpace(options.Sha256))
        {
            return HelperBinaryCheck.Refused(HelperUnavailableReason.NotConfigured);
        }

        if (!Path.IsPathFullyQualified(options.Path))
        {
            return HelperBinaryCheck.Refused(HelperUnavailableReason.PathNotAbsolute);
        }

        if (!File.Exists(options.Path))
        {
            return HelperBinaryCheck.Refused(HelperUnavailableReason.FileMissing);
        }

        if (inspector.IsWritable(options.Path) || inspector.IsWritable(Path.GetDirectoryName(options.Path)!))
        {
            return HelperBinaryCheck.Refused(HelperUnavailableReason.Writable);
        }

        using var file = File.OpenRead(options.Path);
        var actual = Convert.ToHexString(SHA256.HashData(file));
        return string.Equals(actual, options.Sha256.Trim(), StringComparison.OrdinalIgnoreCase)
            ? HelperBinaryCheck.Usable(Path.GetFullPath(options.Path))
            : HelperBinaryCheck.Refused(HelperUnavailableReason.HashMismatch);
    }
}
