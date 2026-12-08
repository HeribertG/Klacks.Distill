// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The store folders of the helpers (design D14, decision P5): <c>&lt;data&gt;/&lt;accountId:N&gt;/&lt;linkId:N&gt;/store.db</c>. Every
/// account and link folder is private: on Windows an ACL without inheritance that grants only the current account and SYSTEM; on
/// Unix mode <c>0700</c>; an account or link folder that already exists gets these rights again (whatever it had), and one whose
/// rights cannot be set makes the preparation throw. Deleting a link or an account removes its folder with everything in it (a link's
/// account folder goes with it when nothing else is left in it); after a re-link every link folder of the account but the kept one is
/// removed. The
/// helper itself checks the store file's rights again (contract error <c>storeModeTooWide</c>). The data root is made private only
/// when this class creates it; a root the owner created beforehand keeps its rights.
/// </summary>
/// <param name="dataPath">The resolved <c>Helpers:DataPath</c></param>
public sealed class HelperStoreFolders(string dataPath)
{
    public const string StoreFileName = "store.db";

    private const string FolderFormat = "N";
    private const UnixFileMode PrivateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public string PrepareLinkFolder(Guid accountId, Guid linkId)
    {
        var root = Path.GetFullPath(dataPath);
        var account = Path.Combine(root, accountId.ToString(FolderFormat));
        var link = Path.Combine(account, linkId.ToString(FolderFormat));
        if (!Directory.Exists(root))
        {
            CreatePrivate(root);
        }

        foreach (var folder in new[] { account, link })
        {
            if (Directory.Exists(folder))
            {
                MakePrivate(folder);
            }
            else
            {
                CreatePrivate(folder);
            }
        }

        return Path.Combine(link, StoreFileName);
    }

    /// <summary>
    /// The folder of the helper binaries Distill installs itself (<c>&lt;data&gt;/bin</c>, one folder per release tag below it).
    /// </summary>
    public string BinaryRoot => Path.Combine(Path.GetFullPath(dataPath), SignalHelperInstallDefaults.BinaryFolderName);

    /// <summary>
    /// Creates the data root and <see cref="BinaryRoot"/> as private folders when they are missing and answers <see cref="BinaryRoot"/>.
    /// </summary>
    public string PrepareBinaryRoot()
    {
        foreach (var folder in new[] { Path.GetFullPath(dataPath), BinaryRoot }.Where(folder => !Directory.Exists(folder)))
        {
            CreatePrivate(folder);
        }

        return BinaryRoot;
    }

    public string StorePathOf(Guid accountId, Guid linkId) =>
        Path.Combine(Path.GetFullPath(dataPath), accountId.ToString(FolderFormat), linkId.ToString(FolderFormat), StoreFileName);

    public bool Exists(Guid accountId, Guid linkId) => Directory.Exists(Path.GetDirectoryName(StorePathOf(accountId, linkId)));

    public void DeleteLink(Guid accountId, Guid linkId)
    {
        var link = Path.GetDirectoryName(StorePathOf(accountId, linkId))!;
        DeleteIfExists(link);
        var account = Path.GetDirectoryName(link)!;
        if (Directory.Exists(account) && !Directory.EnumerateFileSystemEntries(account).Any())
        {
            Directory.Delete(account);
        }
    }

    public void DeleteOtherLinks(Guid accountId, Guid keptLinkId)
    {
        var account = Path.Combine(Path.GetFullPath(dataPath), accountId.ToString(FolderFormat));
        if (!Directory.Exists(account))
        {
            return;
        }

        foreach (var folder in Directory.EnumerateDirectories(account)
                     .Where(folder => !string.Equals(Path.GetFileName(folder), keptLinkId.ToString(FolderFormat), StringComparison.OrdinalIgnoreCase))
                     .ToList())
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    public void DeleteAccount(Guid accountId) =>
        DeleteIfExists(Path.Combine(Path.GetFullPath(dataPath), accountId.ToString(FolderFormat)));

    private static void CreatePrivate(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            new DirectoryInfo(folder).Create(PrivateSecurity());
        }
        else
        {
            Directory.CreateDirectory(folder, PrivateMode);
        }
    }

    private static void MakePrivate(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            new DirectoryInfo(folder).SetAccessControl(PrivateSecurity());
        }
        else
        {
            File.SetUnixFileMode(folder, PrivateMode);
        }
    }

    [SupportedOSPlatform("windows")]
    private static DirectorySecurity PrivateSecurity()
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        var inheritance = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        security.AddAccessRule(new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl, inheritance, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, inheritance, PropagationFlags.None,
            AccessControlType.Allow));
        return security;
    }

    private static void DeleteIfExists(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
