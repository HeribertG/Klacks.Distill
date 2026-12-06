// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores a new passkey (login design §5): the label is checked first (<see cref="PasskeyRules.NormalizeLabel"/>), then the ceremony
/// is taken once and must be a registration of this session, the relying party must accept the answer (challenge, origin, host, user
/// presence and verification), and the passkey is added while its credential id is new and the owner holds fewer than
/// <see cref="PasskeyDefaults.MaxPasskeys"/>. Success and refusal are written to the sign-in log as <see cref="SignInEventKind.PasskeyAdded"/>;
/// the label never reaches the log. A passkey added in a restricted session (recovery way) waits
/// <see cref="RecoveryRestrictionDefaults.WaitHours"/> hours before it counts as the owner's: until then it opens only restricted
/// sessions, cancels nothing, and a cancel removes it.
/// </summary>
/// <param name="ceremonies">Hands out the waiting ceremony once</param>
/// <param name="relyingParty">Checks the answer</param>
/// <param name="passkeys">Stores the passkey</param>
/// <param name="time">The moment of the registration</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class CompletePasskeyRegistrationCommandHandler(
    IPasskeyCeremonyStore ceremonies,
    IPasskeyRelyingParty relyingParty,
    IOwnerPasskeyRepository passkeys,
    TimeProvider time,
    SignInEventRecorder events,
    ILogger<CompletePasskeyRegistrationCommandHandler> logger) : IRequestHandler<CompletePasskeyRegistrationCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(CompletePasskeyRegistrationCommand request, CancellationToken cancellationToken)
    {
        if (PasskeyRules.NormalizeLabel(request.Label) is not { } label)
        {
            return new PasskeyOutcome(PasskeyResult.InvalidLabel);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var ceremony = ceremonies.TakeFor(request.CeremonyId, PasskeyCeremonyPurpose.Registration, request.SessionId, now);
        var verified = ceremony is not null
            ? await relyingParty.VerifyRegistrationAsync(ceremony.OptionsJson, request.Credential, cancellationToken)
            : null;
        if (verified is null)
        {
            return await RefuseAsync(request, "the answer did not pass", PasskeyResult.Refused);
        }

        var passkey = new OwnerPasskey
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            CredentialId = verified.CredentialId,
            PublicKey = verified.PublicKey,
            SignCount = verified.SignCount,
            AaGuid = verified.AaGuid,
            Label = label,
            Transports = verified.Transports,
            CreatedUtc = now,
            UntrustedUntilUtc = request.RecoveryRestricted ? now.AddHours(RecoveryRestrictionDefaults.WaitHours) : null,
        };
        if (!await passkeys.AddAsync(passkey, PasskeyDefaults.MaxPasskeys, request.SessionId, cancellationToken))
        {
            return await RefuseAsync(request, "the passkey is known, the limit is reached or the session ended", PasskeyResult.LimitReached);
        }

        logger.LogInformation("Passkey added");
        await events.RecordAsync(
            SignInEventKind.PasskeyAdded, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
        return new PasskeyOutcome(PasskeyResult.Done, Passkey: new PasskeyResource(passkey.Id, passkey.Label, passkey.CreatedUtc, null, passkey.UntrustedUntilUtc));
    }

    private async Task<PasskeyOutcome> RefuseAsync(CompletePasskeyRegistrationCommand request, string reason, PasskeyResult result)
    {
        logger.LogWarning("Passkey registration refused: {Reason}", reason);
        await events.RecordAsync(
            SignInEventKind.PasskeyAdded, SignInEventOutcome.Failed, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
        return new PasskeyOutcome(result);
    }
}
