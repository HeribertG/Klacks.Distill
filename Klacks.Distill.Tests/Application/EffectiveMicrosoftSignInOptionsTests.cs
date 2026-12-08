// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class EffectiveMicrosoftSignInOptionsTests
{
    private const string ConfiguredId = "11111111-1111-1111-1111-111111111111";
    private const string OwnId = "22222222-2222-2222-2222-222222222222";
    private const string OwnTenant = "contoso.example";

    private static EffectiveMicrosoftSignInOptions Build(MicrosoftSignInOverride own, string configuredId = ConfiguredId)
    {
        var factory = new OptionsFactory<MicrosoftSignInOptions>(
            [new ConfigureOptions<MicrosoftSignInOptions>(options =>
            {
                options.ClientId = configuredId;
                options.Tenant = OwnTenant;
            })],
            []);
        return new EffectiveMicrosoftSignInOptions(factory, own);
    }

    [Test]
    public void Without_an_own_id_the_configured_id_applies()
    {
        Build(new MicrosoftSignInOverride()).Value.ClientId.ShouldBe(ConfiguredId);
    }

    [Test]
    public void An_own_id_wins_over_the_configured_id_and_keeps_the_tenant()
    {
        var own = new MicrosoftSignInOverride();
        own.Set(OwnId);

        var value = Build(own).Value;

        value.ClientId.ShouldBe(OwnId);
        value.Tenant.ShouldBe(OwnTenant);
        value.IsConfigured.ShouldBeTrue();
    }

    [Test]
    public void A_change_applies_to_the_next_read_without_a_new_instance()
    {
        var own = new MicrosoftSignInOverride();
        var effective = Build(own);
        effective.Value.ClientId.ShouldBe(ConfiguredId);

        own.Set(OwnId);
        effective.Value.ClientId.ShouldBe(OwnId);

        own.Set(null);
        effective.Value.ClientId.ShouldBe(ConfiguredId);
    }

    [Test]
    public void An_own_id_switches_an_emptied_installation_on_again()
    {
        var own = new MicrosoftSignInOverride();
        var effective = Build(own, configuredId: string.Empty);
        effective.Value.IsConfigured.ShouldBeFalse();

        own.Set(OwnId);

        effective.Value.IsConfigured.ShouldBeTrue();
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public void A_blank_own_id_is_no_own_id(string? blank)
    {
        var own = new MicrosoftSignInOverride();
        own.Set(blank);

        own.ClientId.ShouldBeNull();
    }

    [TestCase("22222222-2222-2222-2222-222222222222", true)]
    [TestCase("abc", true)]
    [TestCase("", false)]
    [TestCase("has space", false)]
    [TestCase("semi;colon", false)]
    [TestCase(null, false)]
    public void The_client_id_rule_is_the_rule_of_the_options(string? candidate, bool valid)
    {
        MicrosoftSignInOptions.IsValidClientId(candidate).ShouldBe(valid);
    }

    [TestCase(0, true)]
    [TestCase(1, false)]
    public void The_client_id_rule_ends_at_the_longest_length_the_database_stores(int over, bool valid)
    {
        var candidate = new string('a', FieldLimits.MicrosoftClientIdLength + over);

        MicrosoftSignInOptions.IsValidClientId(candidate).ShouldBe(valid);
    }
}
