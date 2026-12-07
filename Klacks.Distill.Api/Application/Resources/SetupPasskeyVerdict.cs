// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The check of the first passkey of the setup: either the refusal or the passkey to store with the owner.
/// </summary>
/// <param name="Refusal">Why the passkey was not accepted; null when it was</param>
/// <param name="Passkey">The accepted passkey, not stored yet; null when refused</param>
public sealed record SetupPasskeyVerdict(SetupOwnerResult? Refusal, OwnerPasskey? Passkey);
