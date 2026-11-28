// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Input rules of the Telegram sign-in, checked before anything is sent (design 4.2): api_id 1 to 10 digits (and a positive 32-bit
/// number, checked by the handler), api_hash 32 lower-case hexadecimal characters (an assumption settled in the supervised run T1;
/// loosen here if Telegram shows another form), phone number "+" and 8 to 15 digits with single spaces allowed, code 1 to 10 digits,
/// two-step password 1 to 256 characters. Every Telegram call that can sign the new session in (code request, code, password) and the
/// whole completion run with their own bound of <see cref="CallTimeoutSeconds"/>, never with the caller's request token: a dropped
/// request must not leave an authorized session behind that Distill neither stores nor tries to end; after such a timeout the call is
/// given <see cref="InFlightSettleSeconds"/> more to settle before the log-out is sent. Every <see cref="ExpirySweepIntervalSeconds"/>
/// abandoned sign-ins are swept. At shutdown the store waits at most
/// <see cref="ShutdownStepWaitSeconds"/> for a running step before it leaves that sign-in to the step.
/// </summary>
public static class TelegramSignInRules
{
    public const string ApiIdPattern = "^[0-9]{1,10}$";
    public const string ApiHashPattern = "^[0-9a-f]{32}$";
    public const string PhoneNumberPattern = "^\\+(?:[0-9] ?){7,14}[0-9]$";
    public const string CodePattern = "^[0-9]{1,10}$";
    public const int PasswordMaxLength = 256;
    public const int PasswordMinLength = 1;
    public const string UserNameFormat = "{0} (…{1})";
    public const int CallTimeoutSeconds = 30;
    public const int InFlightSettleSeconds = 10;
    public const int ShutdownStepWaitSeconds = 10;
    public const int ExpirySweepIntervalSeconds = 60;

    private const string Space = " ";

    public static string NormalizePhoneNumber(string phoneNumber) => phoneNumber.Replace(Space, string.Empty, StringComparison.Ordinal);
}
