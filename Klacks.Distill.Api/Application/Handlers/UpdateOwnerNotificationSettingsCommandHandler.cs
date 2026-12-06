// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the owner's notification settings. The language and the link address are checked first, then a new bot token: it must
/// pass <see cref="BotTokenRule"/> and the bot service must accept it (a token the service rejects is refused, a service that cannot
/// be asked is "unreachable"); nothing at all is stored while anything is refused. A new token replaces the bot and clears the
/// paired chat and the pending pairing, an empty one removes the bot, a missing one keeps it. Saving or removing a token also clears
/// the retry time, so a delivery is tried again at the next tick.
/// </summary>
/// <param name="settings">Stores the owner's choices, the bot and the pairing</param>
/// <param name="events">Clears the retry time</param>
/// <param name="reader">Asks the bot service whose token it is</param>
/// <param name="secretProtector">Encrypts the token for storage</param>
/// <param name="pairings">The pairing in progress, dropped when the bot changes</param>
/// <param name="warning">Warns the recipient before its bot is replaced or removed, or before the switch silences it in the local mode</param>
/// <param name="deployment">In the internet mode the link address is fixed to the public origin: a sent one is ignored, none is stored</param>
public sealed class UpdateOwnerNotificationSettingsCommandHandler(
    IOwnerNotificationSettingsRepository settings,
    IOwnerNotificationEventRepository events,
    IBotPairingReader reader,
    ISecretProtector secretProtector,
    IPendingBotPairingStore pairings,
    IRecipientChangeWarning warning,
    IOptions<DeploymentOptions> deployment)
    : IRequestHandler<UpdateOwnerNotificationSettingsCommand, UpdateOwnerNotificationSettingsResult>
{
    public async Task<UpdateOwnerNotificationSettingsResult> Handle(
        UpdateOwnerNotificationSettingsCommand request, CancellationToken cancellationToken)
    {
        var input = request.Input;
        if (!OwnerNotificationLanguages.IsAllowed(input.Language))
        {
            return UpdateOwnerNotificationSettingsResult.LanguageRefused;
        }

        string? linkBaseUrl = null;
        if (!EffectiveLinkBaseUrl.IsFixed(deployment.Value) && !LinkBaseUrlRule.TryNormalize(input.LinkBaseUrl, out linkBaseUrl))
        {
            return UpdateOwnerNotificationSettingsResult.LinkBaseUrlRefused;
        }

        var removeBot = input.BotToken is { Length: 0 };
        var botToken = input.BotToken is { Length: > 0 } typed ? typed.Trim() : null;
        string? botUserName = null;
        if (botToken is not null)
        {
            if (!BotTokenRule.IsValid(botToken))
            {
                return UpdateOwnerNotificationSettingsResult.BotTokenRefused;
            }

            var identity = await reader.CheckTokenAsync(botToken, cancellationToken);
            switch (identity.Outcome)
            {
                case OwnerNotificationDeliveryOutcome.Delivered:
                    botUserName = identity.UserName;
                    break;
                case OwnerNotificationDeliveryOutcome.TokenRejected:
                case OwnerNotificationDeliveryOutcome.Refused:
                    return UpdateOwnerNotificationSettingsResult.BotTokenRefused;
                default:
                    return UpdateOwnerNotificationSettingsResult.BotUnreachable;
            }
        }

        if (botToken is not null || removeBot)
        {
            await warning.WarnAsync(
                removeBot ? SignInEventKind.NotificationRecipientRemoved : SignInEventKind.NotificationRecipientChanged,
                request.Device,
                cancellationToken);
        }
        else if (input.TelegramEnabled == false)
        {
            await warning.WarnBeforeSwitchOffAsync(request.Device, cancellationToken);
        }

        await settings.SaveOwnerChoicesAsync(input.TelegramEnabled!.Value, input.Language!, linkBaseUrl, cancellationToken);
        if (botToken is not null)
        {
            await settings.SaveBotAsync(secretProtector.Protect(botToken), botUserName!, cancellationToken);
        }
        else if (removeBot)
        {
            await settings.RemoveBotAsync(cancellationToken);
        }

        if (botToken is not null || removeBot)
        {
            await events.SaveNextAttemptAsync(null, cancellationToken);
            pairings.Clear();
        }

        return UpdateOwnerNotificationSettingsResult.Updated;
    }
}
