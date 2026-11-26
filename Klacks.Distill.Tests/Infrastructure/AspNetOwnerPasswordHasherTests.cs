// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class AspNetOwnerPasswordHasherTests
{
    private const string Password = "correct horse battery staple";
    private const string OtherPassword = "correct horse battery stapler";
    private const string NotBase64 = "this is not a hash";
    private const byte VersionThreeMarker = 0x01;

    private readonly AspNetOwnerPasswordHasher _hasher = new();

    [Test]
    public void The_right_password_is_correct_and_any_other_is_wrong()
    {
        var hash = _hasher.Hash(Password);

        _hasher.Verify(hash, Password).ShouldBe(OwnerPasswordCheck.Correct);
        _hasher.Verify(hash, OtherPassword).ShouldBe(OwnerPasswordCheck.Wrong);
    }

    [Test]
    public void The_hash_never_contains_the_password_and_uses_the_current_format()
    {
        var hash = _hasher.Hash(Password);

        hash.ShouldNotContain(Password);
        Convert.FromBase64String(hash)[0].ShouldBe(VersionThreeMarker);
    }

    [Test]
    public void Two_hashes_of_the_same_password_differ()
    {
        _hasher.Hash(Password).ShouldNotBe(_hasher.Hash(Password));
    }

    [Test]
    public void A_hash_in_an_older_format_is_correct_but_asks_for_a_rehash()
    {
        var old = new PasswordHasher<OwnerAccount>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2,
        })).HashPassword(new OwnerAccount(), Password);

        _hasher.Verify(old, Password).ShouldBe(OwnerPasswordCheck.CorrectRehashNeeded);
    }

    [Test]
    public void A_malformed_stored_hash_counts_as_wrong()
    {
        _hasher.Verify(NotBase64, Password).ShouldBe(OwnerPasswordCheck.Wrong);
    }
}
