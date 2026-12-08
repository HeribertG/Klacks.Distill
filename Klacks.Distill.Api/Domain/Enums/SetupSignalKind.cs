// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a dialog reports to a setup playbook run after its answer; a step of a playbook is done on exactly one of them.
/// <see cref="ProviderRecognised"/>: the address was entered and the proposal answered. <see cref="AccountSaved"/>: the account was
/// stored. <see cref="CodeShown"/>: a code or a QR code is shown. <see cref="SignInCompleted"/>: the sign-in at the provider is done.
/// <see cref="ConnectionVerified"/>: a connection test was green.
/// </summary>
public enum SetupSignalKind
{
    ProviderRecognised = 0,
    AccountSaved = 1,
    CodeShown = 2,
    SignInCompleted = 3,
    ConnectionVerified = 4,
}
