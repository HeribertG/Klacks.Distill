// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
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
