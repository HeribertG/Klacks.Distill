// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Unix inspector on real files (Linux only; the build machine skips it). Must run as a non-root user: root may write anything.
/// </summary>
[TestFixture]
[Platform(Include = "Linux")]
[UnsupportedOSPlatform("windows")]
public class UnixFileWriteAccessInspectorTests
{
    [Test]
    public void A_folder_of_root_or_the_user_that_only_its_owner_may_write_is_not_replaceable_and_one_others_may_write_is_on_linux()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"distill-mode-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        var inspector = new UnixFileWriteAccessInspector();
        try
        {
            inspector.IsReplaceable("/").ShouldBeFalse();
            inspector.IsReplaceable("/usr").ShouldBeFalse();
            inspector.IsReplaceable(Path.GetTempPath()).ShouldBeTrue();
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead
                | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            inspector.IsReplaceable(folder).ShouldBeFalse();
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupWrite);
            inspector.IsReplaceable(folder).ShouldBeTrue();
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.OtherWrite);
            inspector.IsReplaceable(folder).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(folder);
        }
    }

    [Test]
    public void A_read_only_file_in_a_read_only_folder_is_not_writable_on_linux()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"distill-mode-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "helper");
        File.WriteAllBytes(file, [1]);
        var inspector = new UnixFileWriteAccessInspector();
        try
        {
            inspector.IsWritable(file).ShouldBeTrue();
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            inspector.IsWritable(file).ShouldBeFalse();
            inspector.IsWritable(folder).ShouldBeFalse();
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.OtherWrite);
            inspector.IsWritable(folder).ShouldBeTrue();
        }
        finally
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Directory.Delete(folder, recursive: true);
        }
    }
}
