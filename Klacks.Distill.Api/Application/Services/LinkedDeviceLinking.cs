// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The link flow (design D9, D10, 8.3). A start checks its input without contacting anything (method, phone shape, the WhatsApp
/// Business confirmation, display name, icon), reserves the one pending place (a re-link of an account that is being removed then
/// gives the place back and answers as for an unknown account), and has the supervisor start a fresh helper on a new
/// private store with a new random store key. The helper's steps are kept for <see cref="GetAsync"/> (the only place that hands out
/// the link data). When the helper reports the linked own account: a new link stores the account under the application-wide creation
/// lock (an existing account of the same kind and own key logs the new device out again and ends as AlreadyLinked); a re-link, under
/// the account's lock, accepts only the same own key (another one logs the new device out and ends as WrongAccount) and replaces the
/// secret conditionally on the one read at its start; then the supervisor adopts the running helper, the link is Done, and a
/// re-link's older store folders are deleted (a folder that cannot be deleted is logged by the exception type and changes nothing).
/// Every other ending (failed, cancelled, expired: <see cref="LinkedDeviceDefaults.LinkExpiryWhatsAppSeconds"/> or
/// <see cref="LinkedDeviceDefaults.LinkExpirySignalSeconds"/>, or Distill stopping: <see cref="EndAllAsync"/>) ends the helper and
/// deletes the new store folder; once the helper has reported the linked device, that device is unlinked first (never cancelled), and
/// so it is when storing the result throws (the link then ends as HelperFailed). A finished link is answered for
/// <see cref="LinkedDeviceDefaults.FinishedLinkKeepSeconds"/>, then forgotten. A link past its expiry ends at the next look, whatever the sweep did. The removal of an account ends its pending links
/// first (<see cref="EndLinksOfAccountAsync"/>): a link whose helper has reported the linked device is unlinked, any other is
/// cancelled, and a link whose result is being stored is waited for (the supervisor then refuses its adoption and unlinks it). Work that outlives the request runs in scopes of
/// its own and without the request's token. Singleton. Log lines carry ids and kinds only: never the link data, the phone number, a
/// name or a key.
/// </summary>
/// <param name="scopes">Scopes for the repositories</param>
/// <param name="helpers">The supervisor</param>
/// <param name="store">The pending links</param>
/// <param name="protector">Protects the new secret</param>
/// <param name="creationLock">Serialises the creation of accounts</param>
/// <param name="accountLock">The account's lock for a re-link</param>
/// <param name="timeProvider">"Now" and the expiries</param>
/// <param name="logger">Logs kinds</param>
public sealed class LinkedDeviceLinking(
    IServiceScopeFactory scopes,
    ILinkedDeviceHelpers helpers,
    IPendingLinkStore store,
    ISecretProtector protector,
    IMailboxCreationLock creationLock,
    ILinkedDeviceLock accountLock,
    TimeProvider timeProvider,
    ILogger<LinkedDeviceLinking> logger) : ILinkedDeviceLinkRemoval
{
    private const string UserNameFormat = "{0} (…{1})";
    private const int UserNameSuffixLength = 8;

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<StartLinkOutcome> StartAsync(StartLinkInput input, CancellationToken cancellationToken)
    {
        if (input.Network is not { } network || input.Method is not { } method || !MethodFits(network, method, input.Phone)
            || (network == HelperNetwork.WhatsApp && !input.NotBusinessConfirmed)
            || (input.IconKey is not null && !AccountIconKeys.IsAllowed(input.IconKey)))
        {
            return StartLinkOutcome.Of(StartLinkResult.Invalid);
        }

        var displayName = input.DisplayName is null ? network.ToString() : AccountDisplayNameRule.Normalize(input.DisplayName);
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return StartLinkOutcome.Of(StartLinkResult.Invalid);
        }

        var link = new PendingLink(
            Guid.NewGuid(), Guid.NewGuid(), network, displayName, input.IconKey, null,
            RandomNumberGenerator.GetBytes(LinkedDeviceStoredSecret.StoreKeyBytes), Now.AddSeconds(ExpirySecondsOf(network)));
        return await OpenAsync(link, method, input.Phone);
    }

    public async Task<StartLinkOutcome> StartRelinkAsync(Guid accountId, RelinkInput input, CancellationToken cancellationToken)
    {
        SourceAccount? account;
        await using (var scope = scopes.CreateAsyncScope())
        {
            account = await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().FindAsync(accountId, cancellationToken);
        }

        if (account is null)
        {
            return StartLinkOutcome.Of(StartLinkResult.UnknownAccount);
        }

        if (SourceAccountKinds.NetworkOf(account) is not { } network)
        {
            return StartLinkOutcome.Of(StartLinkResult.NotLinkedDeviceAccount);
        }

        if (!account.NeedsSignIn)
        {
            return StartLinkOutcome.Of(StartLinkResult.StillLinked);
        }

        if (input.Method is not { } method || !MethodFits(network, method, input.Phone))
        {
            return StartLinkOutcome.Of(StartLinkResult.Invalid);
        }

        var link = new PendingLink(
            Guid.NewGuid(), account.Id, network, account.DisplayName, account.IconKey, account.ProtectedSecret,
            RandomNumberGenerator.GetBytes(LinkedDeviceStoredSecret.StoreKeyBytes), Now.AddSeconds(ExpirySecondsOf(network)));
        return await OpenAsync(link, method, input.Phone);
    }

    public async Task<LinkStatus?> GetAsync(Guid linkId)
    {
        if (store.Find(linkId) is not { } link)
        {
            return null;
        }

        if (!link.IsFinished && Now >= link.ExpiresUtc)
        {
            await FailAsync(link, LinkFailureReason.Expired, cancelFirst: true);
        }

        if (link.IsFinished && Now - link.FinishedUtc >= TimeSpan.FromSeconds(LinkedDeviceDefaults.FinishedLinkKeepSeconds))
        {
            store.Remove(link.Id);
            return null;
        }

        return link.ToStatus();
    }

    public async Task<bool> CancelAsync(Guid linkId)
    {
        if (await GetAsync(linkId) is null || store.Find(linkId) is not { } link)
        {
            return false;
        }

        await FailAsync(link, LinkFailureReason.Cancelled, cancelFirst: true);
        return true;
    }

    public async Task SweepAsync()
    {
        foreach (var link in store.All())
        {
            await GetAsync(link.Id);
        }
    }

    public async Task EndLinksOfAccountAsync(Guid accountId)
    {
        foreach (var link in store.All().Where(link => link.AccountId == accountId))
        {
            await link.SessionReady.Task;
            await link.Gate.WaitAsync();
            try
            {
                if (link.IsFinished)
                {
                    continue;
                }

                if (link.Session is { } session)
                {
                    if (link.LinkedReported)
                    {
                        await session.UnlinkAsync(CancellationToken.None);
                    }
                    else
                    {
                        await session.CancelAsync();
                    }
                }

                await EndAsync(link, LinkFailureReason.Cancelled);
            }
            finally
            {
                link.Gate.Release();
            }
        }
    }

    public async Task EndAllAsync()
    {
        foreach (var link in store.All())
        {
            await FailAsync(link, LinkFailureReason.Cancelled, cancelFirst: true);
        }
    }

    private async Task<StartLinkOutcome> OpenAsync(PendingLink link, LinkMethod method, string? phone)
    {
        if (!store.TryAdd(link))
        {
            CryptographicOperations.ZeroMemory(link.StoreKey);
            return StartLinkOutcome.Of(StartLinkResult.LinkPending);
        }

        if (link.IsRelink && helpers.IsBeingRemoved(link.AccountId))
        {
            Forget(link);
            return StartLinkOutcome.Of(StartLinkResult.UnknownAccount);
        }

        LinkSessionOpening opening;
        try
        {
            opening = await helpers.StartLinkSessionAsync(
                new LinkSessionRequest(link.AccountId, link.Id, link.Network, link.StoreKey, method, phone), new Listener(this, link),
                CancellationToken.None);
        }
        catch
        {
            Forget(link);
            throw;
        }

        if (opening.Session is not { } session)
        {
            Forget(link);
            return new StartLinkOutcome(StartLinkResult.HelperUnavailable, null, null, opening.Reason);
        }

        link.Session = session;
        link.SessionReady.TrySetResult();
        logger.LogInformation("Link {LinkId} of a {Network} account started", link.Id, link.Network);
        return new StartLinkOutcome(StartLinkResult.Started, link.Id, link.ExpiresUtc, null);
    }

    private void Forget(PendingLink link)
    {
        store.Remove(link.Id);
        CryptographicOperations.ZeroMemory(link.StoreKey);
        link.SessionReady.TrySetResult();
    }

    private async Task CompleteAsync(PendingLink link, LinkedDeviceSelf self)
    {
        await link.SessionReady.Task;
        await link.Gate.WaitAsync();
        try
        {
            if (link.IsFinished || link.Session is not { } session)
            {
                return;
            }

            var userName = string.Format(
                CultureInfo.InvariantCulture, UserNameFormat,
                TextSanitizer.CleanName(self.Name, FieldLimits.NameLength - UserNameSuffixLength), self.PhoneLast2).Trim();
            string protectedSecret;
            LinkFailureReason? failure;
            try
            {
                protectedSecret = protector.Protect(LinkedDeviceStoredSecret.Create(link.StoreKey, link.Id).Serialize());
                failure = link.IsRelink
                    ? await StoreRelinkAsync(link, self, protectedSecret, userName)
                    : await StoreNewAsync(link, self, protectedSecret, userName);
            }
            catch
            {
                await session.UnlinkAsync(CancellationToken.None);
                await EndAsync(link, LinkFailureReason.HelperFailed);
                throw;
            }

            if (failure is { } reason)
            {
                await session.UnlinkAsync(CancellationToken.None);
                await EndAsync(link, reason);
                return;
            }

            await helpers.AdoptAsync(link.AccountId, link.Network, session, protectedSecret);
            link.Finish(LinkPhase.Done, null, link.AccountId, link.IsRelink, Now);
            logger.LogInformation("Link {LinkId} ended linked", link.Id);
            if (link.IsRelink)
            {
                DeleteOlderStores(link);
            }
        }
        finally
        {
            link.Gate.Release();
        }
    }

    private void DeleteOlderStores(PendingLink link)
    {
        try
        {
            helpers.DeleteOtherLinkStores(link.AccountId, link.Id);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Link {LinkId}: an older store folder could not be deleted ({ExceptionType})", link.Id, exception.GetType().Name);
        }
    }

    private async Task<LinkFailureReason?> StoreNewAsync(PendingLink link, LinkedDeviceSelf self, string protectedSecret, string userName)
    {
        var account = new SourceAccount
        {
            Id = link.AccountId, Kind = LinkedDeviceNetworks.KindOf(link.Network), AuthKind = SourceAuthKind.LinkedDevice,
            DisplayName = link.DisplayName, UserName = userName, ProtectedSecret = protectedSecret, IsEnabled = true,
            ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = true, IncludeBotMessages = true,
            ExternalUserId = self.Key, IconKey = link.IconKey, CreatedUtc = Now,
        };
        using var lease = await creationLock.AcquireAsync(CancellationToken.None);
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().AddLinkedDeviceAsync(account, CancellationToken.None)
            ? null
            : LinkFailureReason.AlreadyLinked;
    }

    private async Task<LinkFailureReason?> StoreRelinkAsync(PendingLink link, LinkedDeviceSelf self, string protectedSecret, string userName)
    {
        using var lease = await accountLock.AcquireAsync(link.AccountId, CancellationToken.None);
        await using var scope = scopes.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>();
        var account = await accounts.FindAsync(link.AccountId, CancellationToken.None);
        if (account is null || !string.Equals(account.ExternalUserId, self.Key, StringComparison.Ordinal))
        {
            return account is null ? LinkFailureReason.HelperFailed : LinkFailureReason.WrongAccount;
        }

        return await accounts.SaveRelinkedDeviceAsync(
            link.AccountId, self.Key, link.UsedProtectedSecret!, protectedSecret, userName, CancellationToken.None)
            ? null
            : LinkFailureReason.HelperFailed;
    }

    private async Task FailAsync(PendingLink link, LinkFailureReason reason, bool cancelFirst)
    {
        await link.SessionReady.Task;
        await link.Gate.WaitAsync();
        try
        {
            if (link.IsFinished)
            {
                return;
            }

            if (link.Session is { } session)
            {
                if (link.LinkedReported)
                {
                    await session.UnlinkAsync(CancellationToken.None);
                }
                else if (cancelFirst)
                {
                    await session.CancelAsync();
                }
            }

            await EndAsync(link, reason);
        }
        finally
        {
            link.Gate.Release();
        }
    }

    private async Task EndAsync(PendingLink link, LinkFailureReason reason)
    {
        link.Finish(LinkPhase.Failed, reason, null, null, Now);
        if (link.Session is { } session)
        {
            await session.DisposeAsync();
        }

        helpers.EndLink(link.AccountId, link.Id);
        logger.LogInformation("Link {LinkId} ended: {Reason}", link.Id, reason);
    }

    private static bool MethodFits(HelperNetwork network, LinkMethod method, string? phone) =>
        method == LinkMethod.Qr ? phone is null : network == HelperNetwork.WhatsApp && LinkedDeviceInputRules.IsPhone(phone);

    private static int ExpirySecondsOf(HelperNetwork network) =>
        network == HelperNetwork.Signal ? LinkedDeviceDefaults.LinkExpirySignalSeconds : LinkedDeviceDefaults.LinkExpiryWhatsAppSeconds;

    private Task Detach(Func<Task> work)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await work();
            }
            catch (Exception exception)
            {
                logger.LogWarning("A link step failed ({ExceptionType})", exception.GetType().Name);
            }
        });
        return Task.CompletedTask;
    }

    private sealed class Listener(LinkedDeviceLinking owner, PendingLink link) : ILinkSessionListener
    {
        public async Task OnStepAsync(bool isCode, string linkData, DateTime expiresUtc)
        {
            await link.Gate.WaitAsync();
            try
            {
                if (!link.IsFinished)
                {
                    link.ShowStep(isCode, linkData, expiresUtc);
                }
            }
            finally
            {
                link.Gate.Release();
            }
        }

        public Task OnLinkedAsync(LinkedDeviceSelf self)
        {
            link.MarkLinked();
            return owner.Detach(() => owner.CompleteAsync(link, self));
        }

        public Task OnFailedAsync(LinkFailureReason reason) => owner.Detach(() => owner.FailAsync(link, reason, cancelFirst: false));
    }
}
