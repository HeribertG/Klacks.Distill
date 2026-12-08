// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

namespace Klacks.Distill.Tests.LinkedDevices.Install;

/// <summary>
/// Small Signal helper releases for tests: the pinned one (vouched for by <c>SHA256SUMS</c> and the pin) and newer ones (vouched for by
/// a manifest signed with a test key pair made in memory), served on a fake GitHub with the redirect to the release download host, plus
/// the release list of the GitHub API.
/// </summary>
internal sealed class FakeSignalRelease : IDisposable
{
    internal const string Tag = "distill-sm-v2026.12.9";
    internal const string NewerTag = "distill-sm-v2027.01.1";
    internal const string Asset = "distill-sm-windows-amd64.exe";
    internal const string LinuxAsset = "distill-sm-linux-amd64";
    internal const string DownloadHost = "https://release-assets.githubusercontent.com/github-production-release-asset/1/";
    internal const string ReleaseList = "https://api.github.com/repos/HeribertG/Klacks.Distill/releases?per_page=100";

    internal FakeSignalRelease()
    {
        Checksums = Encoding.UTF8.GetBytes($"{Hash(Linux)}  {LinuxAsset}\n{Hash(Binary)}  {Asset}\n");
        Pin = new SignalHelperPin(Tag, Hash(Linux), Hash(Checksums), Hash(Notices));
        PublicKey = Key.ExportSubjectPublicKeyInfo();
    }

    internal ECDsa Key { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    internal byte[] PublicKey { get; }

    internal byte[] Binary { get; } = [1, 2, 3, 4, 5];

    internal byte[] NewerBinary { get; } = [5, 4, 3, 2, 1];

    internal byte[] Linux { get; } = [9, 8, 7];

    internal byte[] Notices { get; } = Encoding.UTF8.GetBytes("notices");

    internal byte[] Checksums { get; }

    internal SignalHelperPin Pin { get; }

    internal static string Address(string fileName) => AddressOf(Tag, fileName);

    internal static string AddressOf(string tag, string fileName) =>
        $"https://github.com/HeribertG/Klacks.Distill/releases/download/{tag}/{fileName}";

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal byte[] ManifestOf(string tag, byte[] binary, string helper = "distill-sm") =>
        JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["helper"] = helper,
            ["tag"] = tag,
            ["version"] = tag["distill-sm-v".Length..],
            ["built"] = "2027-01-02",
            ["assets"] = new Dictionary<string, string> { [Asset] = Hash(binary), [LinuxAsset] = Hash(Linux) },
            ["notices"] = Hash(Notices),
        });

    internal byte[] Sign(byte[] manifest, ECDsa? key = null) =>
        (key ?? Key).SignData(manifest, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);

    internal SignalHelperManifestReader Reader() => new(PublicKey);

    internal void ServeOn(FakeReleaseHttpHandler handler, byte[]? binary = null, byte[]? notices = null, byte[]? checksums = null)
    {
        ServeFile(handler, Tag, "SHA256SUMS", checksums ?? Checksums);
        ServeFile(handler, Tag, "THIRD-PARTY-NOTICES.txt", notices ?? Notices);
        ServeFile(handler, Tag, Asset, binary ?? Binary);
    }

    internal void ServeNewer(
        FakeReleaseHttpHandler handler, byte[]? manifest = null, byte[]? signature = null, byte[]? binary = null)
    {
        var signedManifest = manifest ?? ManifestOf(NewerTag, NewerBinary);
        ServeFile(handler, NewerTag, "manifest.json", signedManifest);
        ServeFile(handler, NewerTag, "manifest.json.sig", signature ?? Sign(signedManifest));
        ServeFile(handler, NewerTag, "THIRD-PARTY-NOTICES.txt", Notices);
        ServeFile(handler, NewerTag, Asset, binary ?? NewerBinary);
    }

    internal static void ServeReleaseList(FakeReleaseHttpHandler handler, params string[] signedTags) =>
        handler.Serve(ReleaseList, JsonSerializer.SerializeToUtf8Bytes(signedTags.Select(tag => new Dictionary<string, object>
        {
            ["tag_name"] = tag,
            ["draft"] = false,
            ["prerelease"] = false,
            ["assets"] = new[] { new { name = "manifest.json" }, new { name = "manifest.json.sig" }, new { name = Asset } },
        })));

    public void Dispose() => Key.Dispose();

    private static void ServeFile(FakeReleaseHttpHandler handler, string tag, string name, byte[] body)
    {
        var download = $"{DownloadHost}{tag}/{name}?sig=x";
        handler.Redirect(AddressOf(tag, name), download);
        handler.Serve(download, body);
    }
}
