// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the wrapped vault key over the key version the extension saw.
/// </summary>
/// <param name="Input">The expected key version, the key-derivation parameters and the wrapped key</param>
public sealed record SetVaultKeyCommand(SetVaultKeyInput Input) : IRequest<SetVaultKeyResult>;
