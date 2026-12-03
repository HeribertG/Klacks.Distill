// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Texts of the validation errors and the fixed reason words of the notification routes. Like every rule text of this API they name
/// the field and the rule only and never repeat a submitted value; the reason words are the whole of a refusal that is no field
/// error, nothing of the bot service's own answer is part of them.
/// </summary>
public static class OwnerNotificationErrorTexts
{
    public const string LanguageKey = "Language";
    public const string LinkBaseUrlKey = "LinkBaseUrl";
    public const string BotTokenKey = "BotToken";

    public const string LanguageNotAllowed = "The field Language is not an allowed language.";
    public const string LinkBaseUrlNotAllowed = "The field LinkBaseUrl is not an allowed address.";
    public const string BotTokenNotAccepted = "The field BotToken is not a bot token the bot service accepts.";

    public const string BotUnreachable = "BotUnreachable";
    public const string NoBot = "NoBot";
    public const string PairingBusy = "PairingBusy";
    public const string NothingReceived = "NothingReceived";
    public const string NotReady = "NotReady";
    public const string Cooldown = "Cooldown";
}
