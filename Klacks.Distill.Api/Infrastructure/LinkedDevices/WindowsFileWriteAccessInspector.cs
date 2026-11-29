// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The Windows check: a path counts as writable when its owner is the current account or one of its groups (an owner can always change
/// the ACL), or when an allow rule grants a write-type right (write data, append, delete, change permissions, take ownership) to the
/// current account, one of its groups, Everyone, Users or Authenticated Users that no deny rule of the same identities takes back. A
/// folder above the helper counts as replaceable under the same owner rule, or when such an allow rule that applies to the folder
/// itself (inherit-only rules do not) grants a right to swap an existing entry: delete the folder, delete its children, change its
/// permissions or take its ownership. Creating new entries does not count there, because <c>C:\</c> lets every user create folders.
/// Approximation stated in the design (D8, "honest limit"): it does not evaluate privileges such as backup or restore.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsFileWriteAccessInspector : IFileWriteAccessInspector
{
    private const FileSystemRights WriteRights = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    private const FileSystemRights ReplaceRights = FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    public bool IsWritable(string path)
    {
        FileSystemSecurity security = File.Exists(path)
            ? new FileInfo(path).GetAccessControl()
            : new DirectoryInfo(path).GetAccessControl();
        return Grants(security, WriteRights, countInheritOnly: true);
    }

    public bool IsReplaceable(string folder) => Grants(new DirectoryInfo(folder).GetAccessControl(), ReplaceRights, countInheritOnly: false);

    private static bool Grants(FileSystemSecurity security, FileSystemRights rights, bool countInheritOnly)
    {
        var identity = WindowsIdentity.GetCurrent();
        var everyone = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
        var identities = new HashSet<IdentityReference>
        {
            identity.User!,
            everyone,
            new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
            new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
        };
        foreach (var group in identity.Groups ?? [])
        {
            identities.Add(group);
        }

        if (security.GetOwner(typeof(SecurityIdentifier)) is { } owner && identities.Contains(owner) && !owner.Equals(everyone))
        {
            return true;
        }

        FileSystemRights allowed = 0;
        FileSystemRights denied = 0;
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (!identities.Contains(rule.IdentityReference)
                || (!countInheritOnly && rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly)))
            {
                continue;
            }

            if (rule.AccessControlType == AccessControlType.Allow)
            {
                allowed |= rule.FileSystemRights & rights;
            }
            else
            {
                denied |= rule.FileSystemRights & rights;
            }
        }

        return (allowed & ~denied) != 0;
    }
}
