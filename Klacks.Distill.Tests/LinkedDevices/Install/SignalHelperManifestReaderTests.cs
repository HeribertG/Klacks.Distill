// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;
using Shouldly;

namespace Klacks.Distill.Tests.LinkedDevices.Install;

[TestFixture]
public sealed class SignalHelperManifestReaderTests
{
    private FakeSignalRelease _release = null!;

    [SetUp]
    public void SetUp() => _release = new FakeSignalRelease();

    [TearDown]
    public void TearDown() => _release.Dispose();

    [Test]
    public void A_manifest_signed_with_the_key_is_read()
    {
        var manifest = _release.ManifestOf(FakeSignalRelease.NewerTag, _release.NewerBinary);

        var read = _release.Reader().Read(manifest, _release.Sign(manifest));

        read.ShouldNotBeNull();
        read.Tag.ShouldBe(FakeSignalRelease.NewerTag);
        read.Assets[FakeSignalRelease.Asset].ShouldBe(FakeSignalRelease.Hash(_release.NewerBinary));
        read.NoticesSha256.ShouldBe(FakeSignalRelease.Hash(_release.Notices));
    }

    [Test]
    public void A_bad_signature_another_key_or_a_changed_byte_is_refused()
    {
        var manifest = _release.ManifestOf(FakeSignalRelease.NewerTag, _release.NewerBinary);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var changed = manifest.ToArray();
        changed[^2] ^= 1;

        _release.Reader().Read(manifest, [1, 2, 3]).ShouldBeNull();
        _release.Reader().Read(manifest, _release.Sign(manifest, other)).ShouldBeNull();
        _release.Reader().Read(changed, _release.Sign(manifest)).ShouldBeNull();
        new SignalHelperManifestReader(null).Read(manifest, _release.Sign(manifest)).ShouldBeNull();
        new SignalHelperManifestReader(other.ExportSubjectPublicKeyInfo()).Read(manifest, _release.Sign(manifest)).ShouldBeNull();
    }

    [Test]
    public void A_signed_manifest_for_another_helper_or_with_a_wrong_version_or_hash_is_refused()
    {
        var otherHelper = _release.ManifestOf(FakeSignalRelease.NewerTag, _release.NewerBinary, helper: "distill-wa");
        _release.Reader().Read(otherHelper, _release.Sign(otherHelper)).ShouldBeNull();

        var wrongVersion = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(_release.ManifestOf(FakeSignalRelease.NewerTag, _release.NewerBinary))
            .Replace("\"version\":\"2027.01.1\"", "\"version\":\"2027.01.2\""));
        _release.Reader().Read(wrongVersion, _release.Sign(wrongVersion)).ShouldBeNull();

        var badJson = Encoding.UTF8.GetBytes("{\"helper\":");
        _release.Reader().Read(badJson, _release.Sign(badJson)).ShouldBeNull();
    }

    [Test]
    public void A_signature_made_by_openssl_with_a_der_sequence_verifies()
    {
        var manifest = _release.ManifestOf(FakeSignalRelease.NewerTag, _release.NewerBinary);
        var der = _release.Key.SignData(manifest, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        der[0].ShouldBe((byte)0x30);
        _release.Reader().Read(manifest, der).ShouldNotBeNull();
    }

    [Test]
    public void The_compiled_in_key_is_empty_or_a_p256_public_key()
    {
        var key = SignalHelperManifestReader.EmbeddedKey();
        if (key is null)
        {
            Assert.Pass("No signing key compiled in yet (deploy/distill-sm-signing.pub is empty).");
        }

        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(key, out _);
        ecdsa.KeySize.ShouldBe(256);
    }
}
