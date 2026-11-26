// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class MicrosoftSignInOptionsTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";

    [Test]
    public void Without_settings_the_client_id_is_empty_the_tenant_is_common_and_nothing_is_configured()
    {
        var options = new MicrosoftSignInOptions();

        options.ClientId.ShouldBeEmpty();
        options.Tenant.ShouldBe("common");
        options.IsConfigured.ShouldBeFalse();
    }

    [TestCase(ClientId, "common", true)]
    [TestCase(ClientId, "consumers", true)]
    [TestCase(ClientId, "organizations", true)]
    [TestCase(ClientId, "contoso.onmicrosoft.com", true)]
    [TestCase("", "common", false)]
    [TestCase("   ", "common", false)]
    [TestCase("id&scope=x", "common", false)]
    [TestCase(ClientId, "", false)]
    [TestCase(ClientId, "evil.example/x", false)]
    [TestCase(ClientId, "common?x=1", false)]
    [TestCase(ClientId, "a b", false)]
    [TestCase(ClientId, ".", false)]
    [TestCase(ClientId, "..", false)]
    [TestCase(ClientId, "...", false)]
    [TestCase(ClientId, "a..b", false)]
    [TestCase(ClientId, "..a", false)]
    [TestCase(ClientId, "a..", false)]
    [TestCase(ClientId, "a.b-c.d", true)]
    [TestCase(ClientId, ".a", true)]
    [TestCase(ClientId, "common\n", false)]
    [TestCase(ClientId + "\n", "common", false)]
    public void Only_a_plain_client_id_and_a_plain_tenant_count_as_configured(string clientId, string tenant, bool expected)
    {
        var options = new MicrosoftSignInOptions { ClientId = clientId, Tenant = tenant };

        options.IsConfigured.ShouldBe(expected);
    }
}
