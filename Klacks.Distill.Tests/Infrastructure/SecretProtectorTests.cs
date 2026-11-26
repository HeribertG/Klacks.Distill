// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class SecretProtectorTests
{
    private const string Secret = "mailbox-secret";

    [Test]
    public void A_protected_secret_is_not_the_plain_text_and_round_trips()
    {
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());

        var stored = protector.Protect(Secret);

        stored.ShouldNotContain(Secret);
        protector.Unprotect(stored).ShouldBe(Secret);
    }
}