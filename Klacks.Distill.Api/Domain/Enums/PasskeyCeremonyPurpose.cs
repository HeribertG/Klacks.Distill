// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a waiting passkey ceremony is for: a sign-in without a session, the step-up of a signed-in session, the registration of a new
/// passkey by a signed-in session, or the registration of the first passkey by the setup of the internet mode (no session exists yet).
/// A ceremony answers only the purpose it was started for.
/// </summary>
public enum PasskeyCeremonyPurpose
{
    SignIn,
    StepUp,
    Registration,
    SetupRegistration,
}
