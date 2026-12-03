// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Mcp;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.Client;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The MCP rows that need the whole application and its database: the stored switch is off by default (404, also for GET with a UI build
/// present), turned on it gives 405 for GET without the UI page and 401 without a token; a token created through the settings route
/// reaches the SDK and has its last use stored, and no log line of the real pipeline carries the key or its hash; the owner's session cookie does not open <c>/mcp</c>; an MCP token opens neither the
/// notes, nor the token routes, nor the session; a revoked token is refused on the next request; the configuration's hard switch keeps
/// <c>/mcp</c> at 404 even with the stored switch on.
/// </summary>
[TestFixture]
public class McpApplicationWiringTests
{
    private const string McpPath = "/mcp";
    private const string TokensPath = "/api/mcp/tokens";
    private const string SettingsPath = "/api/mcp/settings";
    private const string NotesPath = "/api/notes";
    private const string SessionPath = "/api/session";
    private const string SignedInState = "SignedIn";
    private const string IndexMarker = "<html";
    private const string EndpointUrl = "http://localhost/mcp";
    private const string ModernProtocolVersion = "2026-07-28";

    private string _uiRoot = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _owner = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _uiRoot = Path.Combine(Path.GetTempPath(), $"distill-mcp-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_uiRoot);
        await File.WriteAllTextAsync(Path.Combine(_uiRoot, UiHosting.IndexFile), "<html></html>");
        _factory = new DistillApiFactory(uiRootPath: _uiRoot);
        _owner = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _owner.Dispose();
        _factory.Dispose();
        Directory.Delete(_uiRoot, recursive: true);
    }

    [SetUp]
    public async Task SetUp()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync("TRUNCATE mcp_call_log, mcp_access_token, mcp_setting CASCADE");
    }

    [Test]
    public async Task Off_by_default_every_request_is_404_and_a_get_never_gets_the_ui()
    {
        using var anonymous = _factory.CreateClient();

        var post = await anonymous.PostAsync(McpPath, McpPipelineTestHost.JsonBody());
        var get = await anonymous.GetAsync(McpPath);

        post.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        get.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await get.Content.ReadAsStringAsync()).ShouldNotContain(IndexMarker);
    }

    [Test]
    public async Task Switched_on_a_get_is_405_without_the_ui_and_a_post_without_token_is_401()
    {
        await SwitchAsync(enabled: true);
        using var anonymous = _factory.CreateClient();

        var get = await anonymous.GetAsync(McpPath);
        var post = await anonymous.PostAsync(McpPath, McpPipelineTestHost.JsonBody());

        get.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        (await get.Content.ReadAsStringAsync()).ShouldNotContain(IndexMarker);
        post.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        post.Headers.WwwAuthenticate.Select(value => value.ToString()).ShouldBe([McpRoutes.BearerChallenge]);
    }

    [Test]
    public async Task A_created_token_reaches_the_sdk_and_its_last_use_is_stored()
    {
        await SwitchAsync(enabled: true);
        var (id, plainKey) = await CreateTokenAsync();

        await using (await ConnectAsync(plainKey))
        {
        }

        await using var context = TestDatabase.CreateContext();
        var stored = await context.McpAccessTokens.AsNoTracking().SingleAsync(token => token.Id == id);
        stored.LastUsedUtc.ShouldNotBeNull();
        var logs = string.Join(Environment.NewLine, _factory.Logs.AllText);
        logs.ShouldNotContain(plainKey);
        logs.ShouldNotContain(plainKey[McpDefaults.TokenPrefix.Length..]);
        logs.ShouldNotContain(stored.TokenHash);
    }

    [Test]
    public async Task The_owner_session_cookie_does_not_open_mcp()
    {
        await SwitchAsync(enabled: true);

        var response = await _owner.PostAsync(McpPath, McpPipelineTestHost.JsonBody());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_mcp_token_opens_neither_the_notes_nor_the_token_routes_nor_the_session()
    {
        await SwitchAsync(enabled: true);
        var (_, plainKey) = await CreateTokenAsync();
        using var bearer = _factory.CreateGuardedClient();
        bearer.DefaultRequestHeaders.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {plainKey}");

        (await bearer.GetAsync(NotesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await bearer.GetAsync(TokensPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await bearer.PostAsJsonAsync(TokensPath, new { label = "via token" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var session = JsonDocument.Parse(await bearer.GetStringAsync(SessionPath)).RootElement;
        session.GetProperty("state").GetString().ShouldNotBe(SignedInState);
    }

    [Test]
    public async Task A_revoked_token_is_refused_on_the_next_request()
    {
        await SwitchAsync(enabled: true);
        var (id, plainKey) = await CreateTokenAsync();
        (await PostWithTokenAsync(plainKey)).StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);

        (await _owner.DeleteAsync($"{TokensPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await PostWithTokenAsync(plainKey)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Forbidden_by_the_configuration_mcp_stays_404_with_the_stored_switch_on()
    {
        await SwitchAsync(enabled: true);
        var (_, plainKey) = await CreateTokenAsync();
        using var hardOff = new DistillApiFactory(services => services.Configure<McpOptions>(options => options.Allowed = false));

        using var client = hardOff.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, McpPath) { Content = McpPipelineTestHost.JsonBody() };
        request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {plainKey}");
        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_real_application_lists_exactly_the_eleven_read_tools_and_the_knowledge_resources()
    {
        await SwitchAsync(enabled: true);
        var (_, plainKey) = await CreateTokenAsync();
        await using var client = await ConnectAsync(plainKey);

        var tools = await client.ListToolsAsync();
        var resources = await client.ListResourcesAsync();

        tools.Select(tool => tool.Name).ShouldBe(
        [
            AssistantSkillNames.ListNotes, AssistantSkillNames.CountNotes, AssistantSkillNames.SearchNotes, AssistantSkillNames.GetNote,
            AssistantSkillNames.GetPipelineStatus, AssistantSkillNames.ListAccounts, AssistantSkillNames.ListFailedMessages,
            AssistantSkillNames.ListBulkMessages, AssistantSkillNames.GetTokenBudget, AssistantSkillNames.ExplainDistill,
            AssistantSkillNames.GetAssistantState,
        ], ignoreOrder: true);
        resources.Count.ShouldBe(Enum.GetValues<DistillKnowledgeTopic>().Length);
    }

    [Test]
    public async Task A_call_of_the_real_application_is_stored_in_the_call_log_without_content_and_an_action_skill_is_unknown()
    {
        await SwitchAsync(enabled: true);
        var (id, plainKey) = await CreateTokenAsync();
        await using (var client = await ConnectAsync(plainKey))
        {
            (await client.CallToolAsync(AssistantSkillNames.GetPipelineStatus)).IsError.ShouldNotBe(true);
            (await client.CallToolAsync(AssistantSkillNames.StartFetchNow)).IsError.ShouldBe(true);
        }

        await using var context = TestDatabase.CreateContext();
        var rows = await context.McpCallLog.AsNoTracking().Where(row => row.TokenId == id).OrderBy(row => row.OccurredUtc).ToListAsync();
        rows.Select(row => row.Method).ShouldContain(McpCallMethod.ServerDiscover);
        var calls = rows.Where(row => row.Method == McpCallMethod.ToolsCall).ToList();
        calls.Select(row => row.Tool).ShouldBe([AssistantSkillNames.GetPipelineStatus, "unknown"]);
        calls.Select(row => row.Outcome).ShouldBe([McpCallOutcome.Ok, McpCallOutcome.UnknownTool]);
        calls.ShouldAllBe(row => row.Masked);
    }

    private async Task SwitchAsync(bool enabled) =>
        (await _owner.PutAsJsonAsync(SettingsPath, new { enabled })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task<(Guid Id, string PlainKey)> CreateTokenAsync()
    {
        var response = await _owner.PostAsJsonAsync(TokensPath, new { label = "wiring test" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        return (body.GetProperty("id").GetGuid(), body.GetProperty("plainKey").GetString()!);
    }

    private async Task<HttpResponseMessage> PostWithTokenAsync(string plainKey)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, McpPath) { Content = McpPipelineTestHost.JsonBody() };
        request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {plainKey}");
        return await client.SendAsync(request);
    }

    private async Task<McpClient> ConnectAsync(string plainKey)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(EndpointUrl),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { [HeaderNames.Authorization] = $"Bearer {plainKey}" },
            },
            _factory.CreateClient(),
            ownsHttpClient: true);
        return await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = ModernProtocolVersion });
    }
}
