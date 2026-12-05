// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// The WebAuthn relying party on fido2-net-lib (login design §5). The host of <c>Distill:Deployment:PublicOrigin</c> is the RP-ID and
/// that exact origin the only one accepted; no metadata service is used (attestation <c>none</c>, so nothing is fetched from outside).
/// Registrations ask for a discoverable credential (resident key required) with user verification required and offer ES256 and RS256
/// (Windows Hello often signs RS256 only). An assertion for the sign-in (no credential named in the options) must carry the user
/// handle (WebAuthn: the user was not identified before); the step-up names the credentials and accepts an answer without one.
/// Every library exception and every malformed answer becomes null, logged by its type only.
/// Created only in the internet mode; the local mode never reaches it (127.0.0.1 cannot be an RP-ID).
/// </summary>
/// <param name="deployment">The public origin</param>
/// <param name="logger">Logs the type of a refused answer only</param>
public sealed class Fido2PasskeyRelyingParty(IOptions<DeploymentOptions> deployment, ILogger<Fido2PasskeyRelyingParty> logger)
    : IPasskeyRelyingParty
{
    private static readonly byte[] UserHandle = Encoding.UTF8.GetBytes(PasskeyDefaults.UserHandle);

    private static readonly IReadOnlyList<PubKeyCredParam> Algorithms = [PubKeyCredParam.ES256, PubKeyCredParam.RS256];

    private static readonly (AuthenticatorTransport Wire, PasskeyTransports Stored)[] TransportMap =
    [
        (AuthenticatorTransport.Usb, PasskeyTransports.Usb),
        (AuthenticatorTransport.Nfc, PasskeyTransports.Nfc),
        (AuthenticatorTransport.Ble, PasskeyTransports.Ble),
        (AuthenticatorTransport.SmartCard, PasskeyTransports.SmartCard),
        (AuthenticatorTransport.Hybrid, PasskeyTransports.Hybrid),
        (AuthenticatorTransport.Internal, PasskeyTransports.Internal),
    ];

    private readonly Lazy<Fido2> _fido2 = new(() => Create(deployment.Value));

    public string CreateRegistrationOptions(IReadOnlyList<byte[]> existingCredentialIds) =>
        _fido2.Value.RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User { Id = UserHandle, Name = PasskeyDefaults.UserName, DisplayName = PasskeyDefaults.RelyingPartyName },
            ExcludeCredentials = existingCredentialIds.Select(id => new PublicKeyCredentialDescriptor(id)).ToList(),
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Required,
                UserVerification = UserVerificationRequirement.Required,
            },
            AttestationPreference = AttestationConveyancePreference.None,
            PubKeyCredParams = Algorithms,
        }).ToJson();

    public string CreateAssertionOptions(IReadOnlyList<byte[]> allowedCredentialIds) =>
        _fido2.Value.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = allowedCredentialIds.Select(id => new PublicKeyCredentialDescriptor(id)).ToList(),
            UserVerification = UserVerificationRequirement.Required,
        }).ToJson();

    public async Task<VerifiedPasskeyRegistration?> VerifyRegistrationAsync(
        string optionsJson, JsonElement credential, CancellationToken cancellationToken)
    {
        try
        {
            var response = credential.Deserialize<AuthenticatorAttestationRawResponse>();
            if (response is null)
            {
                return null;
            }

            var registered = await _fido2.Value.MakeNewCredentialAsync(
                new MakeNewCredentialParams
                {
                    AttestationResponse = response,
                    OriginalOptions = CredentialCreateOptions.FromJson(optionsJson),
                    IsCredentialIdUniqueToUserCallback = (_, _) => Task.FromResult(true),
                },
                cancellationToken);
            if (registered.Id.Length > PasskeyDefaults.CredentialIdMaxBytes || registered.PublicKey.Length > PasskeyDefaults.PublicKeyMaxBytes)
            {
                return null;
            }

            return new VerifiedPasskeyRegistration(
                registered.Id, registered.PublicKey, registered.SignCount, registered.AaGuid, ToTransports(registered.Transports));
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            logger.LogWarning("Passkey registration answer refused ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    public byte[]? ReadCredentialId(JsonElement assertion)
    {
        try
        {
            var rawId = assertion.Deserialize<AuthenticatorAssertionRawResponse>()?.RawId;
            return rawId is { Length: > 0 and <= PasskeyDefaults.CredentialIdMaxBytes } ? rawId : null;
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            logger.LogWarning("Passkey answer unreadable ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    public async Task<long?> VerifyAssertionAsync(
        string optionsJson, JsonElement assertion, OwnerPasskey passkey, CancellationToken cancellationToken)
    {
        try
        {
            var response = assertion.Deserialize<AuthenticatorAssertionRawResponse>();
            var options = AssertionOptions.FromJson(optionsJson);
            if (response is null || (options.AllowCredentials.Count == 0 && response.Response.UserHandle is not { Length: > 0 }))
            {
                return null;
            }

            var result = await _fido2.Value.MakeAssertionAsync(
                new MakeAssertionParams
                {
                    AssertionResponse = response,
                    OriginalOptions = options,
                    StoredPublicKey = passkey.PublicKey,
                    StoredSignatureCounter = (uint)passkey.SignCount,
                    IsUserHandleOwnerOfCredentialIdCallback = (owner, _) => Task.FromResult(
                        owner.UserHandle.AsSpan().SequenceEqual(UserHandle) && owner.CredentialId.AsSpan().SequenceEqual(passkey.CredentialId)),
                },
                cancellationToken);
            return result.SignCount;
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            logger.LogWarning("Passkey answer refused ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    private static Fido2 Create(DeploymentOptions options)
    {
        var origin = options.NormalizedPublicOrigin
            ?? throw new InvalidOperationException("Passkeys need the internet mode with a valid public origin.");
        return new Fido2(new Fido2Configuration
        {
            ServerDomain = new Uri(origin).Host,
            ServerName = PasskeyDefaults.RelyingPartyName,
            Origins = new HashSet<string>(StringComparer.Ordinal) { origin },
            Timeout = (uint)TimeSpan.FromMinutes(PasskeyDefaults.CeremonyMinutes).TotalMilliseconds,
        });
    }

    private static PasskeyTransports ToTransports(AuthenticatorTransport[]? transports) =>
        transports is null
            ? PasskeyTransports.None
            : TransportMap.Where(pair => transports.Contains(pair.Wire)).Aggregate(PasskeyTransports.None, (all, pair) => all | pair.Stored);

    private static bool IsRefusal(Exception exception) =>
        exception is Fido2VerificationException or JsonException or FormatException or ArgumentException or InvalidOperationException
            or NotSupportedException or System.Security.Cryptography.CryptographicException or System.Formats.Cbor.CborContentException;
}
