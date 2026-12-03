// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts a pairing with the owner's stored bot: a new one-time code of <see cref="OwnerNotificationRules.PairingCodeBytes"/> random
/// bytes (url-safe), valid for <see cref="OwnerNotificationRules.PairingMinutes"/> minutes, kept in memory only, replacing an older
/// pairing. The answer is the link that opens the bot with the code and the end of the window; the code appears nowhere else. It
/// needs a stored bot, not a ready channel, so a rejected token or an unreachable chat can be paired again. Without a bot it
/// answers null.
/// </summary>
/// <param name="settings">Reads the stored bot</param>
/// <param name="pairings">Keeps the pairing in progress</param>
/// <param name="clock">Names the start of the window</param>
public sealed class StartBotPairingCommandHandler(IOwnerNotificationSettingsRepository settings, IPendingBotPairingStore pairings, IDistillClock clock)
    : IRequestHandler<StartBotPairingCommand, BotPairingStart?>
{
    public async Task<BotPairingStart?> Handle(StartBotPairingCommand request, CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        if (setting.ProtectedBotToken is null || setting.BotUserName is null)
        {
            return null;
        }

        var code = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(OwnerNotificationRules.PairingCodeBytes));
        var now = clock.UtcNow;
        var pairing = pairings.Start(code, now, now.AddMinutes(OwnerNotificationRules.PairingMinutes));
        return new BotPairingStart(
            string.Format(CultureInfo.InvariantCulture, OwnerNotificationRules.PairingDeepLinkFormat, setting.BotUserName, code),
            pairing.ExpiresUtc);
    }
}
