// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Exchanges the pairing code for a device token. The origin must be an extension origin and the trimmed name one to
/// <see cref="VaultDefaults.DeviceNameLength"/> characters without a control character; both are checked before the code is touched, so a
/// refusal for either never burns the code. A code that cannot be one is refused without a repository call; a valid code is used once.
/// At most <see cref="VaultDefaults.MaxActiveDevices"/> devices may be active: at the limit the exchange is refused before the code is
/// touched, so the code stays usable after a revocation; the count and the insert are still one atomic step of the repository.
/// Only the hash of the token is stored, bound to the origin; the token string is in the answer once.
/// </summary>
/// <param name="vaults">Uses the waiting pairing code</param>
/// <param name="devices">Stores the device and counts the active ones</param>
/// <param name="time">Names the time of the exchange</param>
public sealed class ExchangeVaultPairingCodeCommandHandler(IChannelVaultRepository vaults, IVaultDeviceRepository devices, TimeProvider time)
    : IRequestHandler<ExchangeVaultPairingCodeCommand, ExchangeVaultPairingCodeOutcome>
{
    public async Task<ExchangeVaultPairingCodeOutcome> Handle(ExchangeVaultPairingCodeCommand request, CancellationToken cancellationToken)
    {
        if (!ExtensionOriginRule.IsExtensionOrigin(request.Origin))
        {
            return Refused(ExchangeVaultPairingCodeResult.OriginInvalid);
        }

        var name = request.Input.DeviceName?.Trim() ?? string.Empty;
        if (name.Length is 0 or > VaultDefaults.DeviceNameLength || name.Any(char.IsControl))
        {
            return Refused(ExchangeVaultPairingCodeResult.NameInvalid);
        }

        var code = VaultSecretGenerator.NormalizePairingCode(request.Input.Code);
        if (code is null)
        {
            return Refused(ExchangeVaultPairingCodeResult.CodeInvalid);
        }

        if (await devices.CountActiveAsync(cancellationToken) >= VaultDefaults.MaxActiveDevices)
        {
            return Refused(ExchangeVaultPairingCodeResult.TooManyDevices);
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (!await vaults.ConsumePairingCodeAsync(VaultSecretGenerator.HashPairingCode(code), now, cancellationToken))
        {
            return Refused(ExchangeVaultPairingCodeResult.CodeInvalid);
        }

        var token = VaultSecretGenerator.NewDeviceToken();
        var device = new VaultDevice
        {
            Id = Guid.NewGuid(),
            Name = name,
            TokenHash = token.Hash,
            Origin = request.Origin!,
            CreatedUtc = now,
        };
        if (!await devices.AddWithinLimitAsync(device, VaultDefaults.MaxActiveDevices, cancellationToken))
        {
            return Refused(ExchangeVaultPairingCodeResult.TooManyDevices);
        }

        return new ExchangeVaultPairingCodeOutcome(
            ExchangeVaultPairingCodeResult.Paired, new VaultDeviceTokenIssued(device.Id, token.PlainKey));
    }

    private static ExchangeVaultPairingCodeOutcome Refused(ExchangeVaultPairingCodeResult result) => new(result, null);
}
