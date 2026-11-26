// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Tests.Application;

internal sealed class CountingOwnerPasswordHasher(IOwnerPasswordHasher inner) : IOwnerPasswordHasher
{
    internal int VerifyCount { get; private set; }

    public string Hash(string password) => inner.Hash(password);

    public OwnerPasswordCheck Verify(string passwordHash, string password)
    {
        VerifyCount++;
        return inner.Verify(passwordHash, password);
    }
}
