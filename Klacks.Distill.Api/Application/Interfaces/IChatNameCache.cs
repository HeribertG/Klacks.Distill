// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The in-memory cache of chat display names, seen from the application: deleting an account drops its names.
/// </summary>
public interface IChatNameCache
{
    void Forget(Guid accountId);
}
