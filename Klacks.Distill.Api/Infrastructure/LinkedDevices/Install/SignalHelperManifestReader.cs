// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// Reads a release's <c>manifest.json</c> only after its signature (<c>manifest.json.sig</c>, ECDSA P-256 over SHA-256 of the exact
/// manifest bytes, DER as written by <c>openssl dgst -sign</c>) verified with the public key compiled into Distill
/// (<c>deploy/distill-sm-signing.pub</c>, base64 SubjectPublicKeyInfo). Then the manifest must name the helper <c>distill-sm</c>, a tag
/// of the form <c>distill-sm-vYYYY.MM.N</c> with the matching <c>version</c>, and a SHA-256 for every asset and for the notices. Without
/// a compiled-in key no manifest is accepted.
/// </summary>
/// <param name="publicKey">The SubjectPublicKeyInfo bytes of the signing key; null or empty when Distill has none</param>
public sealed partial class SignalHelperManifestReader(byte[]? publicKey)
{
    private const string HelperProperty = "helper";
    private const string TagProperty = "tag";
    private const string VersionProperty = "version";
    private const string AssetsProperty = "assets";
    private const string NoticesProperty = "notices";
    private const int CurveBits = 256;

    public bool HasKey => publicKey is { Length: > 0 };

    /// <summary>
    /// The public key compiled into the Api; null when the resource is empty.
    /// </summary>
    public static byte[]? EmbeddedKey()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(SignalHelperInstallDefaults.SigningKeyResourceName);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd().Trim();
        return text.Length == 0 ? null : Convert.FromBase64String(text);
    }

    /// <param name="manifest">The bytes of <c>manifest.json</c></param>
    /// <param name="signature">The bytes of <c>manifest.json.sig</c></param>
    /// <returns>The manifest, or null when the signature or the content does not hold</returns>
    public SignalHelperManifest? Read(byte[] manifest, byte[] signature)
    {
        if (!HasKey || !Verifies(manifest, signature))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(manifest, new JsonDocumentOptions { MaxDepth = SignalHelperInstallDefaults.ManifestMaxJsonDepth });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || TextOf(root, HelperProperty) != SignalHelperInstallDefaults.HelperName
                || TextOf(root, TagProperty) is not { } tag
                || SignalHelperVersion.FromTag(tag) is null
                || TextOf(root, VersionProperty) != tag[SignalHelperInstallDefaults.TagPrefix.Length..]
                || TextOf(root, NoticesProperty) is not { } notices || !HashPattern().IsMatch(notices)
                || !root.TryGetProperty(AssetsProperty, out var assets) || assets.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var asset in assets.EnumerateObject())
            {
                if (asset.Value.ValueKind != JsonValueKind.String || asset.Value.GetString() is not { } hash || !HashPattern().IsMatch(hash)
                    || !hashes.TryAdd(asset.Name, hash))
                {
                    return null;
                }
            }

            return new SignalHelperManifest(tag, hashes, notices);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private bool Verifies(byte[] manifest, byte[] signature)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(publicKey, out _);
            return key.KeySize == CurveBits
                && key.VerifyData(manifest, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static string? TextOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex HashPattern();
}
