// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class HelperStoreFoldersTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp() => _root = Path.Combine(Path.GetTempPath(), $"distill-helpers-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Test]
    public void A_link_folder_is_the_account_and_link_id_and_holds_the_store_path()
    {
        var folders = new HelperStoreFolders(_root);
        var account = Guid.NewGuid();
        var link = Guid.NewGuid();

        var storePath = folders.PrepareLinkFolder(account, link);

        storePath.ShouldBe(Path.Combine(_root, account.ToString("N"), link.ToString("N"), HelperStoreFolders.StoreFileName));
        folders.Exists(account, link).ShouldBeTrue();
        folders.Exists(account, Guid.NewGuid()).ShouldBeFalse();
        folders.DeleteLink(account, link);
        folders.Exists(account, link).ShouldBeFalse();
        folders.PrepareLinkFolder(account, link);
        folders.DeleteAccount(account);
        Directory.Exists(Path.Combine(_root, account.ToString("N"))).ShouldBeFalse();
    }

    [Test]
    [Platform(Include = "Win")]
    [SupportedOSPlatform("windows")]
    public void The_store_folder_grants_only_the_service_account_and_system_on_windows()
    {
        var folders = new HelperStoreFolders(_root);
        var storePath = folders.PrepareLinkFolder(Guid.NewGuid(), Guid.NewGuid());

        var security = new DirectoryInfo(Path.GetDirectoryName(storePath)!).GetAccessControl();
        security.AreAccessRulesProtected.ShouldBeTrue();
        var identities = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .Select(rule => rule.IdentityReference).Distinct().ToList();
        identities.ShouldBe(
            [WindowsIdentity.GetCurrent().User!, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null)], ignoreOrder: true);
    }

    [Test]
    [Platform(Include = "Win")]
    [SupportedOSPlatform("windows")]
    public void An_account_and_a_link_folder_that_already_exist_with_inherited_rights_are_made_private_on_windows()
    {
        var folders = new HelperStoreFolders(_root);
        var account = Guid.NewGuid();
        var link = Guid.NewGuid();
        var accountFolder = Path.Combine(_root, account.ToString("N"));
        var linkFolder = Path.Combine(accountFolder, link.ToString("N"));
        Directory.CreateDirectory(linkFolder);

        folders.PrepareLinkFolder(account, link);

        foreach (var folder in new[] { accountFolder, linkFolder })
        {
            var security = new DirectoryInfo(folder).GetAccessControl();
            security.AreAccessRulesProtected.ShouldBeTrue(folder);
            security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .Select(rule => rule.IdentityReference).Distinct().ToList()
                .ShouldBe([WindowsIdentity.GetCurrent().User!, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null)], ignoreOrder: true);
        }
    }

    [Test]
    [Platform(Include = "Linux")]
    [UnsupportedOSPlatform("windows")]
    public void An_account_and_a_link_folder_that_already_exist_open_to_others_are_made_0700_on_linux()
    {
        var folders = new HelperStoreFolders(_root);
        var account = Guid.NewGuid();
        var link = Guid.NewGuid();
        var accountFolder = Path.Combine(_root, account.ToString("N"));
        var linkFolder = Path.Combine(accountFolder, link.ToString("N"));
        Directory.CreateDirectory(linkFolder);
        File.SetUnixFileMode(accountFolder, (UnixFileMode)Convert.ToInt32("777", 8));
        File.SetUnixFileMode(linkFolder, (UnixFileMode)Convert.ToInt32("777", 8));

        folders.PrepareLinkFolder(account, link);

        File.GetUnixFileMode(accountFolder).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.GetUnixFileMode(linkFolder).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    [Test]
    [Platform(Include = "Linux")]
    [UnsupportedOSPlatform("windows")]
    public void The_store_folder_is_0700_on_linux()
    {
        var folders = new HelperStoreFolders(_root);
        var storePath = folders.PrepareLinkFolder(Guid.NewGuid(), Guid.NewGuid());

        File.GetUnixFileMode(Path.GetDirectoryName(storePath)!)
            .ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.GetUnixFileMode(_root).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
