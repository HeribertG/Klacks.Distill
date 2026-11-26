// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Hashes and checks the owner password. A malformed stored hash counts as a wrong password.
/// </summary>
public interface IOwnerPasswordHasher
{
    string Hash(string password);

    OwnerPasswordCheck Verify(string passwordHash, string password);
}
