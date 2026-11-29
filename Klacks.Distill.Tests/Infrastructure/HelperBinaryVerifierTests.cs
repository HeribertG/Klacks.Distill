// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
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

    [Test]
    public void A_folder_above_the_binary_whose_entries_could_be_swapped_refuses_it()
    {
        _inspector.ReplaceablePaths.Add(Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(_folder)!));
        Verify(_binary, _hash).Reason.ShouldBe(HelperUnavailableReason.Writable);

        _inspector.ReplaceablePaths.Clear();
        _inspector.ReplaceablePaths.Add(Path.GetPathRoot(Path.GetFullPath(_folder))!);
        Verify(_binary, _hash).Reason.ShouldBe(HelperUnavailableReason.Writable);
    }

    [Test]
    [Platform(Include = "Win")]
    public void While_pinned_the_binary_cannot_be_written_deleted_or_renamed_nor_its_folder_moved_on_windows()
    {
        var moved = _folder + "-moved";
        using (var pin = Pin(_binary, _hash))
        {
            pin.Check.ShouldBe(HelperBinaryCheck.Usable(_binary));
            Should.Throw<IOException>(() => File.Delete(_binary));
            Should.Throw<IOException>(() => File.Move(_binary, _binary + "-swapped"));
            Should.Throw<IOException>(() => new FileStream(_binary, FileMode.Open, FileAccess.Write, FileShare.ReadWrite).Dispose());
            Should.Throw<IOException>(() => Directory.Move(_folder, moved));
        }

        Directory.Move(_folder, moved);
        Directory.Move(moved, _folder);
    }

    [Test]
    public void A_refused_binary_is_not_held_open()
    {
        using (var pin = Pin(_binary, new string('0', 64)))
        {
            pin.Check.Reason.ShouldBe(HelperUnavailableReason.HashMismatch);
            File.Move(_binary, _binary + "-moved");
        }

        File.Move(_binary + "-moved", _binary);
    }

    [Test]
    [Platform(Include = "Win")]
    public void A_binary_reached_through_a_junction_is_verified_at_its_real_place_and_the_folders_above_that_place_count_on_windows()
    {
        var realParent = Path.Combine(_folder, "real");
        var realFolder = Path.Combine(realParent, "bin");
        Directory.CreateDirectory(realFolder);
        var target = Path.Combine(realFolder, "distill-wa");
        File.Copy(_binary, target);
        var linkParent = Path.Combine(_folder, "links");
        Directory.CreateDirectory(linkParent);
        var junction = Path.Combine(linkParent, "bin");
        CreateJunction(junction, realFolder);
        var viaJunction = Path.Combine(junction, "distill-wa");
        try
        {
            Verify(viaJunction, _hash).ShouldBe(HelperBinaryCheck.Usable(target));

            _inspector.ReplaceablePaths.Add(realParent);
            Verify(viaJunction, _hash).Reason.ShouldBe(HelperUnavailableReason.Writable);
        }
        finally
        {
            Directory.Delete(junction);
        }
    }

    [Test]
    [Platform(Include = "Linux")]
    public void A_binary_reached_through_a_symbolic_link_is_verified_at_its_real_place_and_the_folders_above_that_place_count_on_linux()
    {
        var realParent = Path.Combine(_folder, "real");
        var realFolder = Path.Combine(realParent, "bin");
        Directory.CreateDirectory(realFolder);
        var target = Path.Combine(realFolder, "distill-wa");
        File.Copy(_binary, target);
        var linkParent = Path.Combine(_folder, "links");
        Directory.CreateDirectory(linkParent);
        Directory.CreateSymbolicLink(Path.Combine(linkParent, "bin"), realFolder);
        File.CreateSymbolicLink(Path.Combine(linkParent, "helper"), Path.Combine(linkParent, "bin", "distill-wa"));
        var viaLinks = Path.Combine(linkParent, "helper");

        Verify(viaLinks, _hash).ShouldBe(HelperBinaryCheck.Usable(target));

        _inspector.ReplaceablePaths.Add(realParent);
        Verify(viaLinks, _hash).Reason.ShouldBe(HelperUnavailableReason.Writable);
    }

    private static void CreateJunction(string junction, string target)
    {
        var info = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (var argument in new[] { "/c", "mklink", "/J", junction, target })
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info)!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        process.ExitCode.ShouldBe(0);
    }

    private HelperBinaryPin Pin(string? path, string? sha) =>
        new HelperBinaryVerifier(_inspector).Pin(new HelperBinaryOptions { Path = path, Sha256 = sha });

    private HelperBinaryCheck Verify(string? path, string? sha) =>
        new HelperBinaryVerifier(_inspector).Verify(new HelperBinaryOptions { Path = path, Sha256 = sha });
}
