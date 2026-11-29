// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Starts a helper only to send <c>unlink</c> for an account that has no running helper: from the pinned binary with the stored
/// secret on the store folder of its link id; an account that is gone, has no network, no readable secret, no store folder or no
/// usable binary, a helper that cannot be started or opened, and an unconfirmed unlink all answer failed. The keys are zeroed after use.
/// </summary>
/// <param name="scopes">One scope per repository and key-store read</param>
/// <param name="launcher">Starts the helper process</param>
/// <param name="verifier">Checks and pins the configured binary</param>
/// <param name="folders">The store folders</param>
/// <param name="protector">Decrypts the stored secret</param>
/// <param name="options">The <c>Helpers</c> section</param>
/// <param name="environment">The complete environment of a helper</param>
/// <param name="timeProvider">Every limit of the session</param>
/// <param name="logger">Logs codes</param>
public sealed class UnlinkOnlyHelper(
    IServiceScopeFactory scopes,
    IHelperProcessLauncher launcher,
    HelperBinaryVerifier verifier,
    HelperStoreFolders folders,
    ISecretProtector protector,
    IOptions<LinkedDeviceHelperOptions> options,
    Func<IReadOnlyDictionary<string, string>> environment,
    TimeProvider timeProvider,
    ILogger<UnlinkOnlyHelper> logger)
{
    /// <summary>
    /// Starts the account's helper for the unlink only and sends it.
    /// </summary>
    /// <param name="accountId">The account to unlink</param>
    /// <param name="handler">Handles the lines the helper sends while it runs</param>
    /// <param name="cancellationToken">Ends the wait</param>
    public async Task<RemoteLogoutResult> UnlinkWithOwnHelperAsync(Guid accountId, IHelperLineHandler handler, CancellationToken cancellationToken)
    {
        SourceAccount? account;
        await using (var scope = scopes.CreateAsyncScope())
        {
            account = await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().FindAsync(accountId, cancellationToken);
        }

        if (account is null || SourceAccountKinds.NetworkOf(account) is not { } network
            || !LinkedDeviceSecretReader.TryRead(protector, account.ProtectedSecret, out var secret) || !folders.Exists(account.Id, secret.LinkId))
        {
            return RemoteLogoutResult.Failed;
        }

        byte[] idKey;
        await using (var scope = scopes.CreateAsyncScope())
        {
            idKey = await scope.ServiceProvider.GetRequiredService<ILinkedDeviceIdKeyStore>().GetAsync(cancellationToken);
        }

        var storeKey = secret.StoreKey;
        try
        {
            var storePath = folders.StorePathOf(account.Id, secret.LinkId);
            IHelperProcess process;
            using (var pin = verifier.Pin(options.Value.BinaryFor(network)))
            {
                if (!pin.Check.IsUsable)
                {
                    return RemoteLogoutResult.Failed;
                }

                try
                {
                    process = launcher.Start(new HelperLaunchRequest(pin.Check.VerifiedPath!, Path.GetDirectoryName(storePath)!, environment()));
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
                {
                    logger.LogWarning("Helper of account {AccountId} could not be started ({ExceptionType})", accountId, exception.GetType().Name);
                    return RemoteLogoutResult.Failed;
                }
            }

            await using var session = new HelperSession(
                process, new HelperSessionStart(account.Id, network, storePath, storeKey, idKey, account.NotifyPreviewEnabled),
                handler, new UnlinkOnlyObserver(), timeProvider, logger);
            if (await session.OpenAsync(cancellationToken) is not null)
            {
                return RemoteLogoutResult.Failed;
            }

            return await session.UnlinkAsync(cancellationToken) == true ? RemoteLogoutResult.Done : RemoteLogoutResult.Failed;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(idKey);
            CryptographicOperations.ZeroMemory(storeKey);
        }
    }
}
