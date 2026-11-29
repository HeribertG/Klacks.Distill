// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The Windows check: a path counts as writable when its owner is the current account or one of its groups (an owner can always change
/// the ACL), or when an allow rule grants a write-type right (write data, append, delete, change permissions, take ownership) to the
/// current account, one of its groups, Everyone, Users or Authenticated Users that no deny rule of the same identities takes back.
/// Approximation stated in the design (D8, "honest limit"): it does not evaluate privileges such as backup or restore.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsFileWriteAccessInspector : IFileWriteAccessInspector
{
    private const FileSystemRights WriteRights = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    public bool IsWritable(string path)
    {
        FileSystemSecurity security = File.Exists(path)
            ? new FileInfo(path).GetAccessControl()
            : new DirectoryInfo(path).GetAccessControl();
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
            if (!identities.Contains(rule.IdentityReference))
            {
                continue;
            }

            if (rule.AccessControlType == AccessControlType.Allow)
            {
                allowed |= rule.FileSystemRights & WriteRights;
            }
            else
            {
                denied |= rule.FileSystemRights & WriteRights;
            }
        }

        return (allowed & ~denied) != 0;
    }
}
