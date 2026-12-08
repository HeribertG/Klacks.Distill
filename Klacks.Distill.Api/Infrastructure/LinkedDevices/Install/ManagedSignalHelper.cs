// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// The Signal helper Distill installs itself: <c>&lt;helpers&gt;/bin/&lt;tag&gt;/</c> holds the binary of this machine, its
/// <c>THIRD-PARTY-NOTICES.txt</c> and what vouches for it: for the tag of the built-in pin the release's <c>SHA256SUMS</c>, checked
/// against the pin; for every newer tag the signed <c>manifest.json</c> with <c>manifest.json.sig</c>. The folder name is the installed tag. The
/// installed release is the folder with the highest tag that is not older than the pin's tag (the minimum, so a newer Distill never
/// runs an older helper); every other folder is an older install, which is not run. The hash the binary must have is read again on every
/// check: from <c>SHA256SUMS</c> only when that file is exactly the pinned one, from the manifest only when its signature verifies with
/// the compiled-in key and it was signed for exactly that tag (so a manifest of an older release cannot be passed off as a newer one).
/// </summary>
/// <param name="folders">Knows the binary root below the helpers' data path</param>
/// <param name="pin">The built-in pin (minimum tag and fallback hashes)</param>
/// <param name="manifests">Verifies signed manifests with the compiled-in key</param>
/// <param name="asset">The release asset of this machine; null when there is none</param>
public sealed class ManagedSignalHelper(HelperStoreFolders folders, SignalHelperPin pin, SignalHelperManifestReader manifests, string? asset)
{
    private const string TagSearchPattern = SignalHelperInstallDefaults.TagPrefix + "*";

    public SignalHelperPin Pin => pin;

    public string? Asset => asset;

    public SignalHelperVersion Minimum { get; } = SignalHelperVersion.FromTag(pin.Tag)!;

    public string CurrentTag => InstalledTag ?? pin.Tag;

    public string? InstalledTag =>
        ReleaseFolders()
            .Select(Path.GetFileName)
            .Select(tag => (Tag: tag!, Version: SignalHelperVersion.FromTag(tag)))
            .Where(entry => entry.Version is not null && entry.Version >= Minimum)
            .OrderByDescending(entry => entry.Version)
            .Select(entry => entry.Tag)
            .FirstOrDefault();

    public string FolderOf(string tag) => Path.Combine(folders.BinaryRoot, tag);

    public bool CanVerifySignedReleases => manifests.HasKey;

    public string? CurrentBinaryPath => asset is null ? null : Path.Combine(FolderOf(CurrentTag), asset);

    public string? ExpectedSha256() => asset is null ? null : ExpectationOf(CurrentTag)?.BinarySha256;

    /// <summary>
    /// The binary of the installed release and the hash it must have, both from one reading of the installed tag (so a parallel install
    /// cannot pair the path of one release with the hash of another); null without a build for this machine.
    /// </summary>
    public (string Path, string? Sha256)? CurrentBinary()
    {
        if (asset is null)
        {
            return null;
        }

        var tag = CurrentTag;
        return (Path.Combine(FolderOf(tag), asset), ExpectationOf(tag)?.BinarySha256);
    }

    /// <summary>
    /// The hashes for the release files in the folder of <paramref name="tag"/>: for the pinned tag from its <c>SHA256SUMS</c>, for any
    /// other tag from its signed manifest; null when nothing vouches for it.
    /// </summary>
    public SignalHelperExpectation? ExpectationOf(string tag)
    {
        var folder = FolderOf(tag);
        return ExpectationFrom(
            tag,
            ReadBounded(Path.Combine(folder, SignalHelperInstallDefaults.ManifestFileName), SignalHelperInstallDefaults.MaxManifestBytes),
            ReadBounded(Path.Combine(folder, SignalHelperInstallDefaults.SignatureFileName), SignalHelperInstallDefaults.MaxSignatureBytes),
            ReadBounded(Path.Combine(folder, SignalHelperInstallDefaults.ChecksumsFileName), SignalHelperInstallDefaults.MaxChecksumsBytes));
    }

    /// <param name="tag">The tag the files belong to</param>
    /// <param name="manifest">The bytes of <c>manifest.json</c>, or null</param>
    /// <param name="signature">The bytes of <c>manifest.json.sig</c>, or null</param>
    /// <param name="checksums">The bytes of <c>SHA256SUMS</c>, or null</param>
    public SignalHelperExpectation? ExpectationFrom(string tag, byte[]? manifest, byte[]? signature, byte[]? checksums)
    {
        if (asset is null)
        {
            return null;
        }

        if (tag == pin.Tag)
        {
            return checksums is not null && SignalHelperChecksums.ExpectedSha256(checksums, pin, asset) is { } pinned
                ? new SignalHelperExpectation(pinned, pin.NoticesSha256)
                : null;
        }

        return manifest is not null && signature is not null && manifests.Read(manifest, signature) is { } signed
            && signed.Tag == tag && signed.Assets.TryGetValue(asset, out var hash)
                ? new SignalHelperExpectation(hash, signed.NoticesSha256)
                : null;
    }

    public bool HasOtherRelease() =>
        asset is not null && OtherReleaseFolders().Any(folder => File.Exists(Path.Combine(folder, asset)));

    public IReadOnlyList<string> OtherReleaseFolders() => ReleaseFoldersExcept(CurrentTag);

    /// <param name="tag">The tag whose folder is kept</param>
    /// <returns>Every release folder except the one of <paramref name="tag"/></returns>
    public IReadOnlyList<string> ReleaseFoldersExcept(string tag) =>
        ReleaseFolders().Where(folder => !string.Equals(Path.GetFileName(folder), tag, StringComparison.Ordinal)).ToList();

    private IEnumerable<string> ReleaseFolders() =>
        Directory.Exists(folders.BinaryRoot) ? Directory.EnumerateDirectories(folders.BinaryRoot, TagSearchPattern).ToList() : [];

    private static byte[]? ReadBounded(string path, long maxBytes) =>
        File.Exists(path) && new FileInfo(path).Length <= maxBytes ? File.ReadAllBytes(path) : null;
}
