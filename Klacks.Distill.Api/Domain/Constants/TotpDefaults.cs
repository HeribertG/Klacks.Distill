// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed numbers of the authenticator code (login design §7.1, RFC 6238 with HMAC-SHA-1): <see cref="Digits"/> digits, a new code
/// every <see cref="StepSeconds"/> seconds, accepted <see cref="AllowedDriftSteps"/> step before and after the server's step, a secret of
/// <see cref="SecretBytes"/> random bytes (shown Base32). An enrolment that waits for its confirming code lives
/// <see cref="PendingEnrolmentMinutes"/> minutes and allows <see cref="PendingEnrolmentMaxAttempts"/> wrong codes. A typed code is at most
/// <see cref="InputLength"/> characters before spaces are removed; an enrolment id at most <see cref="EnrolmentIdInputLength"/>. <see
/// cref="Issuer"/> names the app in the authenticator.
/// </summary>
public static class TotpDefaults
{
    public const int Digits = 6;
    public const int StepSeconds = 30;
    public const int AllowedDriftSteps = 1;
    public const int SecretBytes = 20;
    public const int PendingEnrolmentMinutes = 10;
    public const int PendingEnrolmentMaxAttempts = 5;
    public const int InputLength = 16;
    public const int EnrolmentIdInputLength = 64;
    public const string Issuer = "Distill";
    public const string AccountName = "owner";
}
