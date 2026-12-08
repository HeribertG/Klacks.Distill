// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads the whole vault for a paired browser: the vault id, the wrapped key with its parameters and every entry as ciphertext.
/// </summary>
public sealed record GetDeviceVaultQuery : IRequest<DeviceVaultView>;
