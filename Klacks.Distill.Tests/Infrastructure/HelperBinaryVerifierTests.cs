// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class HelperBinaryVerifierTests
{
    private string _folder = null!;
    private string _binary = null!;
    private string _hash = null!;
    private PermissiveFileWriteAccessInspector _inspector = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"distill-helper-bin-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        _binary = Path.Combine(_folder, "distill-wa");
        File.WriteAllBytes(_binary, [1, 2, 3, 4]);
        _hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(_binary)));
        _inspector = new PermissiveFileWriteAccessInspector();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void A_protected_file_with_the_configured_hash_is_usable_also_with_a_lower_case_hash()
    {
        Verify(_binary, _hash.ToLowerInvariant()).ShouldBe(HelperBinaryCheck.Usable(_binary));
    }

    [Test]
    public void Each_refusal_has_its_own_reason()
    {
        Verify(null, _hash).Reason.ShouldBe(HelperUnavailableReason.NotConfigured);
        Verify(_binary, null).Reason.ShouldBe(HelperUnavailableReason.NotConfigured);
        Verify("distill-wa", _hash).Reason.ShouldBe(HelperUnavailableReason.PathNotAbsolute);
        Verify(Path.Combine(_folder, "missing"), _hash).Reason.ShouldBe(HelperUnavailableReason.FileMissing);
        Verify(_binary, new string('0', 64)).Reason.ShouldBe(HelperUnavailableReason.HashMismatch);
        Verify(_binary, "not-a-hash").Reason.ShouldBe(HelperUnavailableReason.HashMismatch);
    }

    [Test]
    public void A_writable_file_or_folder_is_refused_before_its_hash_is_read()
    {
        _inspector.WritablePaths.Add(Path.GetFullPath(_binary));
        Verify(_binary, _hash).Reason.ShouldBe(HelperUnavailableReason.Writable);

        _inspector.WritablePaths.Clear();
        _inspector.WritablePaths.Add(Path.GetFullPath(_folder));
        Verify(_binary, _hash).Reason.ShouldBe(HelperUnavailableReason.Writable);
    }

    private HelperBinaryCheck Verify(string? path, string? sha) =>
        new HelperBinaryVerifier(_inspector).Verify(new HelperBinaryOptions { Path = path, Sha256 = sha });
}
