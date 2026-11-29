// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Design D8, decision (b): a helper runs only when its path and SHA-256 are configured, the path is absolute, the file exists, its
/// real place is known (every symbolic link and junction on the way is followed, at most <see cref="MaxLinkHops"/> of them), neither
/// the real file nor its folder can be written by Distill's account, its groups or everyone, no folder above it nor above any link on
/// the way could have an entry swapped (<see cref="IFileWriteAccessInspector.IsReplaceable"/>), and the file's SHA-256 equals the
/// configured one (hex, any letter case). Checked in that order; the hash is read only from a protected file, through a handle shared
/// for reading only. <see cref="Pin"/> keeps that handle open for a usable binary, so the caller starts the very file that was
/// hashed: on Windows nobody can write, delete or rename it, nor rename a folder above it, until the pin is disposed; on Unix the
/// ownership and mode checks of every folder on the way carry that guarantee. The verified path is the real place, which is what is
/// started. The contract version and the network are checked afterwards from <c>hello</c> (by the helper session). Honest limit:
/// whoever can write Distill's configuration can also change the hash.
/// </summary>
/// <param name="inspector">The write check of the current platform</param>
public sealed class HelperBinaryVerifier(IFileWriteAccessInspector inspector)
{
    public const int MaxLinkHops = 40;

    private static readonly char[] Separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    public HelperBinaryCheck Verify(HelperBinaryOptions? options)
    {
        using var pin = Pin(options);
        return pin.Check;
    }

    public HelperBinaryPin Pin(HelperBinaryOptions? options)
    {
        if (options is null || string.IsNullOrWhiteSpace(options.Path) || string.IsNullOrWhiteSpace(options.Sha256))
        {
            return Refused(HelperUnavailableReason.NotConfigured);
        }

        if (!Path.IsPathFullyQualified(options.Path))
        {
            return Refused(HelperUnavailableReason.PathNotAbsolute);
        }

        if (!File.Exists(options.Path))
        {
            return Refused(HelperUnavailableReason.FileMissing);
        }

        var folders = new List<string>();
        var hops = 0;
        if (Resolve(Path.GetFullPath(options.Path), folders, ref hops) is not { } target
            || inspector.IsWritable(target) || inspector.IsWritable(Path.GetDirectoryName(target)!)
            || folders.Distinct(StringComparer.OrdinalIgnoreCase).Any(inspector.IsReplaceable))
        {
            return Refused(HelperUnavailableReason.Writable);
        }

        var file = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            var actual = Convert.ToHexString(SHA256.HashData(file));
            if (string.Equals(actual, options.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return new HelperBinaryPin(HelperBinaryCheck.Usable(target), file);
            }
        }
        catch
        {
            file.Dispose();
            throw;
        }

        file.Dispose();
        return Refused(HelperUnavailableReason.HashMismatch);
    }

    private static HelperBinaryPin Refused(HelperUnavailableReason reason) => new(HelperBinaryCheck.Refused(reason), null);

    private static string? Resolve(string fullPath, List<string> folders, ref int hops)
    {
        var root = Path.GetPathRoot(fullPath)!;
        var current = root;
        foreach (var name in fullPath[root.Length..].Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            folders.Add(Path.TrimEndingDirectorySeparator(current));
            var next = Path.Combine(current, name);
            FileSystemInfo entry = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (entry.LinkTarget is { } link)
            {
                if (++hops > MaxLinkHops)
                {
                    return null;
                }

                var resolved = Resolve(Path.GetFullPath(Path.IsPathFullyQualified(link) ? link : Path.Combine(current, link)), folders, ref hops);
                if (resolved is null)
                {
                    return null;
                }

                next = resolved;
            }

            current = next;
        }

        return current;
    }
}
