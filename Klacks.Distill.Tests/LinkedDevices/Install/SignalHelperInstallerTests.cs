// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;
using Microsoft.Extensions.Logging.Abstractions;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.LinkedDevices.Install;

[TestFixture]
public sealed class SignalHelperInstallerTests
{
    private FakeSignalRelease _release = null!;
    private const UnixFileMode OpenFolderMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private FakeReleaseHttpHandler _handler = null!;
    private LinkedDeviceHelperOptions _options = null!;
    private string _data = null!;
    private HelperStoreFolders _folders = null!;
    private ManagedSignalHelper _managed = null!;
    private SignalHelperReleaseDiscovery _discovery = null!;
    private HelperBinaryLocator _locator = null!;

    [SetUp]
    public void SetUp()
    {
        _release = new FakeSignalRelease();
        _handler = new FakeReleaseHttpHandler();
        _data = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"distill-sm-install-{Guid.NewGuid():N}");
        _options = new LinkedDeviceHelperOptions { DataPath = _data };
        _folders = new HelperStoreFolders(_data);
        _discovery = new SignalHelperReleaseDiscovery(
            new SignalHelperDownloader(_handler.Factory()), new ManualTimeProvider(DateTimeOffset.UtcNow),
            NullLogger<SignalHelperReleaseDiscovery>.Instance);
        UseManaged(new ManagedSignalHelper(_folders, _release.Pin, _release.Reader(), FakeSignalRelease.Asset));
    }

    [TearDown]
    public void TearDown()
    {
        _handler.Dispose();
        _release.Dispose();
        if (Directory.Exists(_data))
        {
            if (!OperatingSystem.IsWindows())
            {
                foreach (var folder in Directory.EnumerateDirectories(_data, "*", SearchOption.AllDirectories))
                {
                    File.SetUnixFileMode(folder, OpenFolderMode);
                }
            }

            Directory.Delete(_data, recursive: true);
        }
    }

    [Test]
    public async Task The_pinned_release_is_put_in_place_and_used_without_a_restart()
    {
        _locator.Verify(HelperNetwork.Signal).Reason.ShouldBe(HelperUnavailableReason.FileMissing);
        _locator.InstallStateOf(HelperNetwork.Signal, binaryUsable: false).ShouldBe(new HelperInstallState(true, false));
        _release.ServeOn(_handler);

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);

        var folder = Path.Combine(_data, "bin", FakeSignalRelease.Tag);
        File.ReadAllBytes(Path.Combine(folder, FakeSignalRelease.Asset)).ShouldBe(_release.Binary);
        File.ReadAllBytes(Path.Combine(folder, "THIRD-PARTY-NOTICES.txt")).ShouldBe(_release.Notices);
        File.ReadAllBytes(Path.Combine(folder, "SHA256SUMS")).ShouldBe(_release.Checksums);
        Directory.GetDirectories(Path.Combine(_data, "bin")).ShouldBe([folder]);
        _locator.Verify(HelperNetwork.Signal).ShouldBe(HelperBinaryCheck.Usable(Path.Combine(folder, FakeSignalRelease.Asset)));
        _locator.Sha256Of(HelperNetwork.Signal).ShouldBe(FakeSignalRelease.Hash(_release.Binary));
    }

    [Test]
    public async Task A_newer_signed_release_from_the_list_is_installed_and_replaces_the_pinned_one()
    {
        _release.ServeOn(_handler);
        await InstallAsync();
        FakeSignalRelease.ServeReleaseList(_handler, FakeSignalRelease.Tag, FakeSignalRelease.NewerTag);
        _release.ServeNewer(_handler);
        await _discovery.RefreshAsync(CancellationToken.None);
        _locator.InstallStateOf(HelperNetwork.Signal, binaryUsable: true).ShouldBe(new HelperInstallState(false, true));

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);

        var folder = Path.Combine(_data, "bin", FakeSignalRelease.NewerTag);
        Directory.GetDirectories(Path.Combine(_data, "bin")).ShouldBe([folder]);
        File.Exists(Path.Combine(folder, "manifest.json.sig")).ShouldBeTrue();
        _locator.Verify(HelperNetwork.Signal).IsUsable.ShouldBeTrue();
        _locator.Sha256Of(HelperNetwork.Signal).ShouldBe(FakeSignalRelease.Hash(_release.NewerBinary));
        _locator.InstallStateOf(HelperNetwork.Signal, binaryUsable: true).ShouldBe(HelperInstallState.None);
    }

    [Test]
    public async Task An_update_while_the_old_binary_is_held_open_installs_the_new_one_and_removes_the_old_folder_later()
    {
        _release.ServeOn(_handler);
        await InstallAsync();
        var oldFolder = Path.Combine(_data, "bin", FakeSignalRelease.Tag);
        FakeSignalRelease.ServeReleaseList(_handler, FakeSignalRelease.Tag, FakeSignalRelease.NewerTag);
        _release.ServeNewer(_handler);

        using (new FileStream(Path.Combine(oldFolder, FakeSignalRelease.Asset), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);
            _locator.Sha256Of(HelperNetwork.Signal).ShouldBe(FakeSignalRelease.Hash(_release.NewerBinary));
            _locator.InstallStateOf(HelperNetwork.Signal, binaryUsable: true).ShouldBe(HelperInstallState.None);
        }

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.AlreadyInstalled);
        Directory.GetDirectories(Path.Combine(_data, "bin")).ShouldBe([Path.Combine(_data, "bin", FakeSignalRelease.NewerTag)]);
    }

    [Test]
    public async Task An_installed_and_verified_release_is_not_downloaded_again()
    {
        _release.ServeOn(_handler);
        await InstallAsync();
        _handler.Asked.Clear();

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.AlreadyInstalled);
        _handler.Asked.ShouldBe([FakeSignalRelease.ReleaseList]);
    }

    [Test]
    public async Task A_manifest_with_a_bad_signature_is_refused()
    {
        ServeNewerOnly(signature: Encoding.UTF8.GetBytes("not a signature"));
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task A_newer_release_that_fails_its_check_falls_back_to_the_pinned_release_when_nothing_usable_is_installed()
    {
        _release.ServeOn(_handler);
        ServeNewerOnly(signature: Encoding.UTF8.GetBytes("not a signature"));

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);

        Directory.GetDirectories(Path.Combine(_data, "bin")).ShouldBe([Path.Combine(_data, "bin", FakeSignalRelease.Tag)]);
        _locator.Sha256Of(HelperNetwork.Signal).ShouldBe(FakeSignalRelease.Hash(_release.Binary));
    }

    [Test]
    [Platform(Include = "Win")]
    public async Task On_windows_a_symbolic_link_in_place_of_the_installed_binary_is_refused()
    {
        _release.ServeOn(_handler);
        await InstallAsync();
        var binary = Path.Combine(_data, "bin", FakeSignalRelease.Tag, FakeSignalRelease.Asset);
        var elsewhere = Path.Combine(_data, "elsewhere.exe");
        UnlockTagFolder();
        File.Move(binary, elsewhere);
        try
        {
            File.CreateSymbolicLink(binary, elsewhere);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Assert.Ignore("This machine does not allow symbolic links for the test account.");
        }

        _locator.Verify(HelperNetwork.Signal).Reason.ShouldBe(HelperUnavailableReason.Writable);
    }

    [Test]
    public async Task A_manifest_signed_with_another_key_is_refused()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var manifest = _release.ManifestOf(FakeSignalRelease.NewerTag, _release.NewerBinary);
        ServeNewerOnly(manifest: manifest, signature: _release.Sign(manifest, other));
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task A_manifest_changed_after_signing_is_refused()
    {
        var manifest = _release.ManifestOf(FakeSignalRelease.NewerTag, _release.NewerBinary);
        var signature = _release.Sign(manifest);
        var tampered = _release.ManifestOf(FakeSignalRelease.NewerTag, [6, 6, 6]);
        ServeNewerOnly(manifest: tampered, signature: signature, binary: [6, 6, 6]);
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task A_binary_that_differs_from_the_signed_manifest_leaves_nothing_behind()
    {
        ServeNewerOnly(binary: [6, 6, 6]);
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task Without_a_compiled_in_key_only_the_pinned_release_is_installed_and_no_newer_one_is_offered()
    {
        UseManaged(new ManagedSignalHelper(_folders, _release.Pin, new SignalHelperManifestReader(null), FakeSignalRelease.Asset));
        _release.ServeOn(_handler);
        FakeSignalRelease.ServeReleaseList(_handler, FakeSignalRelease.Tag, FakeSignalRelease.NewerTag);
        _release.ServeNewer(_handler);

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);

        Directory.GetDirectories(Path.Combine(_data, "bin")).ShouldBe([Path.Combine(_data, "bin", FakeSignalRelease.Tag)]);
        _handler.Asked.ShouldNotContain(address => address.Contains(FakeSignalRelease.NewerTag, StringComparison.Ordinal));
        _locator.InstallStateOf(HelperNetwork.Signal, binaryUsable: true).ShouldBe(HelperInstallState.None);
    }

    [Test]
    public async Task A_broken_newer_folder_is_removed_when_the_pinned_release_is_installed_as_the_fallback()
    {
        var broken = Path.Combine(_data, "bin", FakeSignalRelease.NewerTag);
        Directory.CreateDirectory(broken);
        File.WriteAllBytes(Path.Combine(broken, FakeSignalRelease.Asset), [6, 6, 6]);
        _release.ServeOn(_handler);
        ServeNewerOnly(signature: Encoding.UTF8.GetBytes("not a signature"));
        _locator.Verify(HelperNetwork.Signal).IsUsable.ShouldBeFalse();

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);

        Directory.GetDirectories(Path.Combine(_data, "bin")).ShouldBe([Path.Combine(_data, "bin", FakeSignalRelease.Tag)]);
        _locator.Verify(HelperNetwork.Signal).IsUsable.ShouldBeTrue();
        _locator.Sha256Of(HelperNetwork.Signal).ShouldBe(FakeSignalRelease.Hash(_release.Binary));
    }

    [Test]
    public async Task A_binary_that_passed_its_check_is_never_offered_for_install_even_when_its_probe_failed()
    {
        _release.ServeOn(_handler);
        await InstallAsync();

        _locator.InstallStateOf(HelperNetwork.Signal, binaryUsable: true).Installable.ShouldBeFalse();
    }

    [Test]
    public async Task Leftover_staging_folders_of_a_cut_off_install_are_removed()
    {
        var leftover = Path.Combine(_data, "bin", ".staging-cutoff");
        Directory.CreateDirectory(leftover);
        File.WriteAllBytes(Path.Combine(leftover, FakeSignalRelease.Asset), [1, 2, 3]);
        _release.ServeOn(_handler);

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);

        Directory.Exists(leftover).ShouldBeFalse();
    }

    [Test]
    public async Task An_older_signed_manifest_served_under_a_newer_tag_is_refused_as_a_rollback()
    {
        var older = _release.ManifestOf("distill-sm-v2026.12.10", _release.NewerBinary);
        ServeNewerOnly(manifest: older, signature: _release.Sign(older));
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task A_release_list_naming_a_tag_older_than_the_pin_installs_the_pinned_release()
    {
        FakeSignalRelease.ServeReleaseList(_handler, "distill-sm-v2026.11.1");
        _release.ServeOn(_handler);
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);
        Directory.GetDirectories(Path.Combine(_data, "bin")).ShouldBe([Path.Combine(_data, "bin", FakeSignalRelease.Tag)]);
        _handler.Asked.ShouldNotContain(FakeSignalRelease.AddressOf("distill-sm-v2026.11.1", "manifest.json"));
    }

    [Test]
    public async Task A_release_list_naming_an_older_tag_than_the_installed_one_changes_nothing()
    {
        FakeSignalRelease.ServeReleaseList(_handler, FakeSignalRelease.NewerTag);
        _release.ServeNewer(_handler);
        await InstallAsync();
        FakeSignalRelease.ServeReleaseList(_handler, FakeSignalRelease.Tag);
        _handler.Asked.Clear();

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.AlreadyInstalled);
        _handler.Asked.ShouldBe([FakeSignalRelease.ReleaseList]);
        _locator.Sha256Of(HelperNetwork.Signal).ShouldBe(FakeSignalRelease.Hash(_release.NewerBinary));
    }

    [Test]
    public async Task An_install_below_the_pinned_minimum_is_not_run_and_offers_the_update()
    {
        var older = Path.Combine(_data, "bin", "distill-sm-v2026.11.1");
        Directory.CreateDirectory(older);
        File.WriteAllBytes(Path.Combine(older, FakeSignalRelease.Asset), [4, 4]);

        _locator.Verify(HelperNetwork.Signal).IsUsable.ShouldBeFalse();
        _locator.InstallStateOf(HelperNetwork.Signal, binaryUsable: false).ShouldBe(new HelperInstallState(true, true));

        _release.ServeOn(_handler);
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Installed);
        Directory.Exists(older).ShouldBeFalse();
    }

    [Test]
    public async Task A_pinned_binary_that_differs_from_its_checksum_line_leaves_nothing_behind()
    {
        _release.ServeOn(_handler, binary: [6, 6, 6]);
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task Notices_other_than_the_pinned_ones_leave_nothing_behind()
    {
        _release.ServeOn(_handler, notices: Encoding.UTF8.GetBytes("other"));
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task A_checksums_file_other_than_the_pinned_one_stops_before_the_binary_is_downloaded()
    {
        _release.ServeOn(_handler, checksums: Encoding.UTF8.GetBytes("forged"));
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        _handler.Asked.ShouldNotContain(FakeSignalRelease.Address(FakeSignalRelease.Asset));
        AssertNothingInstalled();
    }

    [Test]
    public async Task A_release_that_is_not_published_says_so()
    {
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.NotPublished);
        AssertNothingInstalled();
    }

    [Test]
    public async Task An_oversized_binary_is_refused()
    {
        _release.ServeOn(_handler, binary: new byte[(128 * 1024 * 1024) + 1]);
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CheckFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task A_redirect_to_a_foreign_host_fails_the_download()
    {
        _release.ServeOn(_handler);
        _handler.Redirect(FakeSignalRelease.Address(FakeSignalRelease.Asset), "https://evil.example/distill-sm");
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.DownloadFailed);
        AssertNothingInstalled();
    }

    [Test]
    public async Task A_configured_own_path_is_never_overwritten()
    {
        _options.Signal = new HelperBinaryOptions { Path = Path.Combine(_data, "own", "distill-sm"), Sha256 = new string('0', 64) };
        _release.ServeOn(_handler);

        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.CustomPath);
        _handler.Asked.ShouldBeEmpty();
        _locator.InstallStateOf(HelperNetwork.Signal, binaryUsable: false).ShouldBe(HelperInstallState.None);
    }

    [Test]
    public async Task A_machine_without_a_build_is_refused()
    {
        UseManaged(new ManagedSignalHelper(_folders, _release.Pin, _release.Reader(), null));
        (await InstallAsync()).ShouldBe(SignalHelperInstallOutcome.Unsupported);
    }

    [Test]
    public void WhatsApp_is_never_installable()
    {
        _locator.IsManaged(HelperNetwork.WhatsApp).ShouldBeFalse();
        _locator.InstallStateOf(HelperNetwork.WhatsApp, binaryUsable: false).ShouldBe(HelperInstallState.None);
    }

    [Test]
    public async Task An_installed_binary_changed_afterwards_is_refused()
    {
        _release.ServeOn(_handler);
        await InstallAsync();
        var binary = Path.Combine(_data, "bin", FakeSignalRelease.Tag, FakeSignalRelease.Asset);
        UnlockTagFolder();
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(binary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.WriteAllBytes(binary, [6, 6, 6]);

        _locator.Verify(HelperNetwork.Signal).Reason.ShouldBe(HelperUnavailableReason.HashMismatch);
    }

    [Test]
    [Platform(Include = "Win")]
    [SupportedOSPlatform("windows")]
    public async Task On_windows_the_binary_distill_wrote_fails_the_write_check_of_d8_and_passes_the_pinned_check()
    {
        _release.ServeOn(_handler);
        await InstallAsync();
        var binary = Path.Combine(_data, "bin", FakeSignalRelease.Tag, FakeSignalRelease.Asset);
        var verifier = new HelperBinaryVerifier(new WindowsFileWriteAccessInspector());

        verifier.Verify(new HelperBinaryOptions { Path = binary, Sha256 = FakeSignalRelease.Hash(_release.Binary) }).Reason
            .ShouldBe(HelperUnavailableReason.Writable);
        new HelperBinaryLocator(verifier, Microsoft.Extensions.Options.Options.Create(_options), _managed, _discovery)
            .Verify(HelperNetwork.Signal).IsUsable.ShouldBeTrue();
    }

    [Test]
    [Platform(Include = "Linux")]
    [UnsupportedOSPlatform("windows")]
    public async Task On_linux_the_installed_binary_passes_every_write_check_of_d8_and_fails_it_once_its_folder_is_writable()
    {
        _release.ServeOn(_handler);
        await InstallAsync();
        var locator = new HelperBinaryLocator(
            new HelperBinaryVerifier(new UnixFileWriteAccessInspector()), Microsoft.Extensions.Options.Options.Create(_options), _managed,
            _discovery);

        locator.Verify(HelperNetwork.Signal).IsUsable.ShouldBeTrue();

        UnlockTagFolder();
        locator.Verify(HelperNetwork.Signal).Reason.ShouldBe(HelperUnavailableReason.Writable);
    }

    private void UnlockTagFolder()
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(_data, "bin", FakeSignalRelease.Tag), OpenFolderMode);
        }
    }

    private void UseManaged(ManagedSignalHelper managed)
    {
        _managed = managed;
        _locator = new HelperBinaryLocator(
            new HelperBinaryVerifier(new PermissiveFileWriteAccessInspector()), Microsoft.Extensions.Options.Options.Create(_options), _managed,
            _discovery);
    }

    private void ServeNewerOnly(byte[]? manifest = null, byte[]? signature = null, byte[]? binary = null)
    {
        FakeSignalRelease.ServeReleaseList(_handler, FakeSignalRelease.NewerTag);
        _release.ServeNewer(_handler, manifest, signature, binary);
    }

    private Task<SignalHelperInstallOutcome> InstallAsync() =>
        new SignalHelperInstaller(
                _locator, _managed, _folders, new SignalHelperDownloader(_handler.Factory()), _discovery,
                NullLogger<SignalHelperInstaller>.Instance)
            .InstallAsync(CancellationToken.None);

    private void AssertNothingInstalled()
    {
        var root = Path.Combine(_data, "bin");
        (Directory.Exists(root) ? Directory.GetFileSystemEntries(root) : []).ShouldBeEmpty();
        _locator.Verify(HelperNetwork.Signal).IsUsable.ShouldBeFalse();
    }
}
