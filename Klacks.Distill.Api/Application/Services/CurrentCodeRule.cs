// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The rule of the owner decision of L4: replacing the authenticator and taking new recovery codes need a current code of the
/// authenticator in use, except in a session opened with a recovery code (the phone is lost).
/// </summary>
public static class CurrentCodeRule
{
    /// <param name="owner">The owner row</param>
    /// <param name="sessionAuthMethod">How the session of the request was opened</param>
    public static bool Applies(OwnerAccount owner, OwnerAuthMethod sessionAuthMethod) =>
        owner.HasTotp && sessionAuthMethod != OwnerAuthMethod.PasswordRecoveryCode;
}