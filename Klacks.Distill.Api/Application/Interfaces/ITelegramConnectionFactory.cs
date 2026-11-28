// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Creates a Telegram connection (not yet connected) for one purpose. Creating does not reach the network.
/// </summary>
public interface ITelegramConnectionFactory
{
    ITelegramConnection Create(TelegramConnectionRequest request);
}
