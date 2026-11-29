// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Windows inspector on real files: a system file the current user can only read is not writable; a file the current user owns
/// is writable (its owner can always change its ACL, so a file the service account owns protects nothing).
/// </summary>
[TestFixture]
[Platform(Include = "Win")]
[SupportedOSPlatform("windows")]
public class WindowsFileWriteAccessInspectorTests
{
    [Test]
    public void A_system_file_the_user_can_only_read_is_not_writable()
    {
        var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        File.Exists(notepad).ShouldBeTrue();

        new WindowsFileWriteAccessInspector().IsWritable(notepad).ShouldBeFalse();
    }

    [Test]
    public void No_folder_above_a_system_binary_is_replaceable_and_the_real_verifier_accepts_the_binary()
    {
        var inspector = new WindowsFileWriteAccessInspector();
        var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");

        for (var folder = Path.GetDirectoryName(notepad); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            inspector.IsReplaceable(folder).ShouldBeFalse(folder);
        }

        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(notepad)));
        new HelperBinaryVerifier(inspector).Verify(new HelperBinaryOptions { Path = notepad, Sha256 = hash }).IsUsable.ShouldBeTrue();
    }

    [Test]
    public void A_folder_the_user_owns_is_replaceable()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"distill-acl-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            new WindowsFileWriteAccessInspector().IsReplaceable(folder).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(folder);
        }
    }

    [Test]
    public void A_file_the_user_owns_is_writable()
    {
        var path = Path.Combine(Path.GetTempPath(), $"distill-acl-{Guid.NewGuid():N}");
        File.WriteAllBytes(path, [1]);
        try
        {
            new WindowsFileWriteAccessInspector().IsWritable(path).ShouldBeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
