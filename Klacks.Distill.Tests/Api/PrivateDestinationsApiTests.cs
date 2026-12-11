// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Controllers;
using Klacks.Distill.Api.Presentation.Security;
using Klacks.Distill.Tests.Architecture;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The routes of the approved private destinations. In the internet mode an entry is added, changed and removed, takes effect at
/// once for the connect guard, and every change writes one row of the sign-in log; a refused entry names its reason and writes
/// nothing. The look-up and every change need a fresh sign-in in an unrestricted session and follow the lock of the AI provider
/// settings. In the local mode the list is read as empty and cannot be changed.
/// </summary>
[TestFixture]
public class PrivateDestinationsApiTests
{
    private const string ListPath = "/api/private-destinations";
    private const string ResolvePath = "/api/private-destinations/resolve";
    private const string LoginPath = "/api/session/login";
    private const string SetupPath = "/api/session/setup";
    private const string Password = "private-destinations-password-6c2e";
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string TestTotpSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const string Unreadable = "not-protected-yet";
    private const string ReadMethod = "GET";
    private const string LockedTitle = "providerSettingsLocked";
    private const string ErrorsMember = "errors";
    private const string ResultMember = "result";
    private const int ImapsPort = 993;
    private const int OllamaPort = 11434;

    private static readonly DateTimeOffset Start = new(2026, 12, 11, 8, 0, 0, TimeSpan.Zero);

    private string _folder = null!;
    private AdjustableTimeProvider _time = null!;
    private DistillApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"distill-private-destinations-{Guid.NewGuid():N}");
        _time = new AdjustableTimeProvider(Start);
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory?.Dispose();
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task In_the_internet_mode_an_entry_is_added_listed_changed_and_removed_and_each_change_takes_effect_and_is_logged()
    {
        var factory = await InternetFactoryAsync();
        using var owner = await SignInWithCodeAsync(factory);
        var approvals = factory.Services.GetRequiredService<IPrivateDestinationApprovals>();
        var empty = await GetAsync(owner);
        (empty.GetProperty("internetMode").GetBoolean(), empty.GetProperty("locked").GetBoolean()).ShouldBe((true, false));
        empty.GetProperty("maxEntries").GetInt32().ShouldBe(PrivateDestinationLimits.MaxEntries);
        empty.GetProperty("entries").GetArrayLength().ShouldBe(0);
        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeFalse();

        var added = await owner.PostAsJsonAsync(ListPath, new { network = "192.168.1.20", port = ImapsPort, note = " Office mail server " });

        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        var entry = JsonDocument.Parse(await added.Content.ReadAsStringAsync()).RootElement;
        var id = entry.GetProperty("id").GetGuid();
        (entry.GetProperty("network").GetString(), entry.GetProperty("port").GetInt32(), entry.GetProperty("note").GetString())
            .ShouldBe(("192.168.1.20", ImapsPort, "Office mail server"));
        (await GetAsync(owner)).GetProperty("entries").EnumerateArray().Single().GetProperty("id").GetGuid().ShouldBe(id);
        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeTrue();
        (await LoggedChangesAsync()).ShouldBe(1);

        var changed = await owner.PutAsJsonAsync($"{ListPath}/{id}", new { port = 143, note = (string?)null });

        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var after = JsonDocument.Parse(await changed.Content.ReadAsStringAsync()).RootElement;
        (after.GetProperty("port").GetInt32(), after.GetProperty("note").ValueKind).ShouldBe((143, JsonValueKind.Null));
        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), 143).ShouldBeTrue();
        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeFalse();
        (await LoggedChangesAsync()).ShouldBe(2);

        (await owner.DeleteAsync($"{ListPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await GetAsync(owner)).GetProperty("entries").GetArrayLength().ShouldBe(0);
        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), 143).ShouldBeFalse();
        (await LoggedChangesAsync()).ShouldBe(3);
        (await owner.DeleteAsync($"{ListPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.PutAsJsonAsync($"{ListPath}/{id}", new { port = 143 })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LoggedChangesAsync()).ShouldBe(3);
    }

    [TestCase("mail.office.example", null, "Network")]
    [TestCase("8.8.8.8", null, "NetworkNotPrivate")]
    [TestCase("169.254.169.254", null, "NetworkNeverApprovable")]
    [TestCase("fd00:ec2::254", null, "NetworkNeverApprovable")]
    [TestCase("0.0.0.0/0", null, "NetworkNeverApprovable")]
    [TestCase("127.0.0.1", null, "PortRequired")]
    [TestCase("192.168.1.20", 0, "Port")]
    [TestCase("192.168.1.20", 70000, "Port")]
    public async Task In_the_internet_mode_a_refused_entry_names_its_reason_repeats_nothing_and_writes_nothing(
        string network, int? port, string key)
    {
        var factory = await InternetFactoryAsync();
        using var owner = await SignInWithCodeAsync(factory);

        var refused = await owner.PostAsJsonAsync(ListPath, new { network, port, note = "marker-note-4d1f" });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await refused.Content.ReadAsStringAsync();
        JsonDocument.Parse(body).RootElement.GetProperty(ErrorsMember).EnumerateObject().Select(error => error.Name).ShouldBe([key]);
        body.ShouldNotContain(network);
        body.ShouldNotContain("marker-note-4d1f");
        (await GetAsync(owner)).GetProperty("entries").GetArrayLength().ShouldBe(0);
        (await LoggedChangesAsync()).ShouldBe(0);
    }

    [Test]
    public async Task In_the_internet_mode_the_same_entry_is_taken_and_a_loopback_entry_opens_its_port_only()
    {
        var factory = await InternetFactoryAsync();
        using var owner = await SignInWithCodeAsync(factory);
        var approvals = factory.Services.GetRequiredService<IPrivateDestinationApprovals>();
        (await owner.PostAsJsonAsync(ListPath, new { network = "127.0.0.1", port = OllamaPort, note = "Ollama" }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var again = await owner.PostAsJsonAsync(ListPath, new { network = "127.0.0.1/32", port = OllamaPort });

        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await again.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsMember)
            .EnumerateObject().Select(error => error.Name).ShouldBe(["NetworkTaken"]);
        approvals.IsApproved(IPAddress.Loopback, OllamaPort).ShouldBeTrue();
        approvals.IsApproved(IPAddress.Loopback, 5432).ShouldBeFalse();
        (await LoggedChangesAsync()).ShouldBe(1);
    }

    [Test]
    public async Task In_the_internet_mode_the_look_up_answers_what_would_be_stored_and_stores_nothing()
    {
        var factory = await InternetFactoryAsync();
        using var owner = await SignInWithCodeAsync(factory);

        var network = await owner.PostAsJsonAsync(ResolvePath, new { destination = "192.168.1.77/24" });
        var loopback = await owner.PostAsJsonAsync(ResolvePath, new { destination = "127.0.0.1" });
        var metadata = await owner.PostAsJsonAsync(ResolvePath, new { destination = "169.254.169.254" });
        var invalid = await owner.PostAsJsonAsync(ResolvePath, new { destination = "not a host" });

        (await CandidatesAsync(network)).ShouldBe([("192.168.1.0/24", "Approvable")]);
        (await CandidatesAsync(loopback)).ShouldBe([("127.0.0.1", "ApprovableWithPort")]);
        (await CandidatesAsync(metadata)).ShouldBe([("169.254.169.254", "NeverApprovable")]);
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await invalid.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsMember)
            .EnumerateObject().Select(error => error.Name).ShouldBe(["Destination"]);
        (await GetAsync(owner)).GetProperty("entries").GetArrayLength().ShouldBe(0);
        (await LoggedChangesAsync()).ShouldBe(0);
    }

    [Test]
    public async Task In_the_local_mode_the_list_is_read_as_empty_and_cannot_be_changed()
    {
        using var factory = new DistillApiFactory();
        using var owner = await factory.CreateSignedInClientAsync();

        var list = await GetAsync(owner);
        var add = await owner.PostAsJsonAsync(ListPath, new { network = "192.168.1.20" });
        var lookUp = await owner.PostAsJsonAsync(ResolvePath, new { destination = "192.168.1.20" });
        var change = await owner.PutAsJsonAsync($"{ListPath}/{Guid.NewGuid()}", new { port = 143 });
        var remove = await owner.DeleteAsync($"{ListPath}/{Guid.NewGuid()}");

        (list.GetProperty("internetMode").GetBoolean(), list.GetProperty("locked").GetBoolean()).ShouldBe((false, false));
        list.GetProperty("entries").GetArrayLength().ShouldBe(0);
        foreach (var refused in new[] { add, lookUp, change, remove })
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement.GetProperty(ResultMember).GetString()
                .ShouldBe("NotAvailableInLocalMode");
        }

        (await LoggedChangesAsync()).ShouldBe(0);
    }

    [Test]
    public async Task While_the_provider_settings_are_locked_the_list_is_read_and_every_change_is_refused_with_403()
    {
        using var factory = new DistillApiFactory(settings: new Dictionary<string, string?>
        {
            ["Distill:Administration:ProviderSettingsLocked"] = "true",
        });
        using var owner = await factory.CreateSignedInClientAsync();

        (await GetAsync(owner)).GetProperty("locked").GetBoolean().ShouldBeTrue();
        foreach (var refused in new[]
                 {
                     await owner.PostAsJsonAsync(ListPath, new { network = "192.168.1.20" }),
                     await owner.PostAsJsonAsync(ResolvePath, new { destination = "192.168.1.20" }),
                     await owner.PutAsJsonAsync($"{ListPath}/{Guid.NewGuid()}", new { port = 143 }),
                     await owner.DeleteAsync($"{ListPath}/{Guid.NewGuid()}"),
                 })
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement.GetProperty("title").GetString().ShouldBe(LockedTitle);
        }
    }

    [Test]
    public async Task Without_a_session_nothing_is_read_or_changed()
    {
        using var factory = new DistillApiFactory();
        using var anonymous = factory.CreateGuardedClient();

        (await anonymous.GetAsync(ListPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync(ListPath, new { network = "192.168.1.20" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync(ResolvePath, new { destination = "192.168.1.20" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync($"{ListPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public void The_look_up_and_every_change_need_a_fresh_sign_in_in_an_unrestricted_session()
    {
        var writes = typeof(PrivateDestinationsController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>().Any(route => !route.HttpMethods.Contains(ReadMethod)))
            .ToList();

        writes.Select(method => method.Name).ShouldBe(["LookUp", "Add", "Update", "Delete"], ignoreOrder: true);
        foreach (var write in writes)
        {
            write.GetCustomAttributes<AuthorizeAttribute>().Select(attribute => attribute.Policy)
                .ShouldBe([UnrestrictedSessionRequirement.PolicyName], write.Name);
        }

        WriteRouteScan.Routes.Where(route => route.Template.StartsWith("api/private-destinations", StringComparison.Ordinal))
            .ShouldAllBe(route => route.Unrestricted && !route.Anonymous);
    }

    private static async Task<JsonElement> GetAsync(HttpClient client) =>
        JsonDocument.Parse(await client.GetStringAsync(ListPath)).RootElement;

    private static async Task<List<(string? Network, string? State)>> CandidatesAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("candidates").EnumerateArray()
            .Select(candidate => (candidate.GetProperty("network").GetString(), candidate.GetProperty("state").GetString()))
            .ToList();
    }

    private static async Task<int> LoggedChangesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SignInEvents.CountAsync(
            row => row.Kind == SignInEventKind.PrivateDestinationsChanged && row.Outcome == SignInEventOutcome.Succeeded);
    }

    private async Task<DistillApiFactory> InternetFactoryAsync()
    {
        using (var local = new DistillApiFactory())
        using (var setup = local.CreateGuardedClient())
        {
            (await setup.PostAsync(SetupPath, JsonContent.Create(new { password = Password }))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await TestDatabase.ResetAsync();
        await SetAuthenticatorAsync(Unreadable);
        _factory = new DistillApiFactory(
            services => services.AddSingleton<TimeProvider>(_time),
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), ProxyNetwork));
        await SetAuthenticatorAsync(_factory.Services.GetRequiredService<ISecretProtector>().Protect(TestTotpSecret));
        return _factory;
    }

    private static async Task SetAuthenticatorAsync(string protectedSecret)
    {
        await using var context = TestDatabase.CreateContext();
        await context.OwnerAccounts.ExecuteUpdateAsync(setters => setters
            .SetProperty(owner => owner.ProtectedTotpSecret, protectedSecret)
            .SetProperty(owner => owner.TotpEnrolledUtc, DateTime.UtcNow)
            .SetProperty(owner => owner.TotpLastStep, (long?)null));
    }

    private async Task<HttpClient> SignInWithCodeAsync(DistillApiFactory factory)
    {
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        Base32.TryDecode(TestTotpSecret, out var secret).ShouldBeTrue();
        var code = Totp.Code(secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));
        (await client.PostAsync(LoginPath, JsonContent.Create(new { password = Password, totpCode = code })))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return client;
    }
}
