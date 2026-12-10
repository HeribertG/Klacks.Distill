// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class MailboxProposalApiTests
{
    private const string ProposalPath = "/api/mailbox-settings/proposal";
    private const string MarkerLocalPart = "marker-3f9a1c7e";

    private static readonly string[] ProposalProperties =
    [
        "address", "domain", "kind", "source", "providerName", "host", "port", "useSsl", "userName", "appPasswordLikely",
        "microsoftSignInConfigured",
    ];

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public void SetUp()
    {
        _factory.Logs.Clear();
        _factory.MailExchangers.Records.Clear();
        _factory.MailExchangers.AskedDomains.Clear();
    }

    [Test]
    public async Task A_domain_whose_mail_exchangers_are_at_hostpoint_gets_the_hostpoint_server_and_only_the_domain_is_looked_up()
    {
        _factory.MailExchangers.Records["klacks-software.ch"] = ["mx1.mail.hostpoint.ch.", "mx2.mail.hostpoint.ch."];

        var response = await _client.PostAsJsonAsync(ProposalPath, new { address = "info@klacks-software.ch" });

        var proposal = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        proposal.GetProperty("source").GetString().ShouldBe("MailExchanger");
        proposal.GetProperty("providerName").GetString().ShouldBe("Hostpoint");
        proposal.GetProperty("host").GetString().ShouldBe("imap.mail.hostpoint.ch");
        _factory.MailExchangers.AskedDomains.ShouldBe(["klacks-software.ch"]);
        _factory.Logs.AllText.ShouldAllBe(line => !line.Contains("klacks-software.ch") && !line.Contains("info@"));
    }

    [Test]
    public async Task A_domain_of_the_built_in_table_is_not_looked_up()
    {
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmx.net" });

        _factory.MailExchangers.AskedDomains.ShouldBeEmpty();
    }

    [Test]
    public async Task A_known_provider_is_proposed_with_exactly_the_documented_properties()
    {
        var response = await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@gmail.com" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var proposal = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        proposal.EnumerateObject().Select(property => property.Name).ShouldBe(ProposalProperties, ignoreOrder: true);
        proposal.GetProperty("address").GetString().ShouldBe("anna@gmail.com");
        proposal.GetProperty("domain").GetString().ShouldBe("gmail.com");
        proposal.GetProperty("kind").GetString().ShouldBe("Imap");
        proposal.GetProperty("source").GetString().ShouldBe("KnownProvider");
        proposal.GetProperty("providerName").GetString().ShouldBe("Gmail");
        proposal.GetProperty("host").GetString().ShouldBe("imap.gmail.com");
        proposal.GetProperty("port").GetInt32().ShouldBe(993);
        proposal.GetProperty("useSsl").GetBoolean().ShouldBeTrue();
        proposal.GetProperty("userName").GetString().ShouldBe("anna@gmail.com");
        proposal.GetProperty("appPasswordLikely").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_derived_guess_is_marked_as_derived()
    {
        var response = await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@example.ch" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var proposal = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        proposal.GetProperty("source").GetString().ShouldBe("Derived");
        proposal.GetProperty("providerName").ValueKind.ShouldBe(JsonValueKind.Null);
        proposal.GetProperty("host").GetString().ShouldBe("imap.example.ch");
        proposal.GetProperty("appPasswordLikely").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_microsoft_address_leads_to_the_sign_in_and_tells_whether_it_is_configured()
    {
        var configured = _factory.Services.GetRequiredService<IOptions<MicrosoftSignInOptions>>().Value.IsConfigured;

        var response = await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@outlook.com" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var proposal = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        proposal.EnumerateObject().Select(property => property.Name).ShouldBe(ProposalProperties, ignoreOrder: true);
        proposal.GetProperty("kind").GetString().ShouldBe("Microsoft");
        proposal.GetProperty("host").ValueKind.ShouldBe(JsonValueKind.Null);
        proposal.GetProperty("port").ValueKind.ShouldBe(JsonValueKind.Null);
        proposal.GetProperty("useSsl").ValueKind.ShouldBe(JsonValueKind.Null);
        proposal.GetProperty("microsoftSignInConfigured").GetBoolean().ShouldBe(configured);
    }

    [TestCase("""{ "address": "not an address" }""")]
    [TestCase("""{ "address": "anna@localhost" }""")]
    [TestCase("""{ "address": "anna@b" }""")]
    [TestCase("""{ "address": "anna@[127.0.0.1]" }""")]
    [TestCase("""{ "address": "anna@127.0.0.1" }""")]
    [TestCase("""{ "address": "anna@-x.ch" }""")]
    [TestCase("""{ "address": "anna@x..ch" }""")]
    [TestCase("""{ "address": " anna@example.ch" }""")]
    [TestCase("""{ "address": "anna@example.ch " }""")]
    [TestCase("""{ "address": "anna@example.ch\r\nX: y" }""")]
    [TestCase("""{ "address": "anna@example.ch\n" }""")]
    [TestCase("""{ "address": "anna@exa\u200Bmple.ch" }""")]
    [TestCase("""{ "address": "anna@@example.ch" }""")]
    [TestCase("""{ "address": "" }""")]
    [TestCase("""{ "address": null }""")]
    [TestCase("""{ "address": 5 }""")]
    [TestCase("{ }")]
    [TestCase("[]")]
    [TestCase("not json")]
    public async Task An_unusable_address_is_refused(string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        (await _client.PostAsync(ProposalPath, content)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_label_that_is_too_long_is_refused()
    {
        var response = await _client.PostAsJsonAsync(ProposalPath, new { address = $"anna@{new string('a', 64)}.ch" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task An_address_that_is_too_long_is_refused()
    {
        var response = await _client.PostAsJsonAsync(ProposalPath, new { address = new string('a', 300) + "@example.ch" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_address_is_never_accepted_in_a_url()
    {
        var response = await _client.GetAsync(ProposalPath + "?address=anna@gmail.com");

        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_address_appears_in_no_log_line_and_in_no_refusal()
    {
        var address = $"{MarkerLocalPart}@unusual-domain.example";
        var microsoft = $"{MarkerLocalPart}@outlook.com";
        var refused = $"{MarkerLocalPart}@exa mple.ch";

        await _client.PostAsJsonAsync(ProposalPath, new { address });
        await _client.PostAsJsonAsync(ProposalPath, new { address = microsoft });
        var refusal = await _client.PostAsJsonAsync(ProposalPath, new { address = refused });

        refusal.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refusal.Content.ReadAsStringAsync()).ShouldNotContain(MarkerLocalPart);
        _factory.Logs.AllText.ShouldNotContain(text => text.Contains(MarkerLocalPart, StringComparison.Ordinal));
        _factory.Logs.AllText.ShouldNotContain(text => text.Contains("unusual-domain", StringComparison.Ordinal));
    }

    [Test]
    public async Task The_outcome_kind_is_logged()
    {
        await _client.PostAsJsonAsync(ProposalPath, new { address = "anna@example.ch" });

        _factory.Logs.Messages.ShouldContain(message => message.Contains("Derived", StringComparison.Ordinal));
    }
}
