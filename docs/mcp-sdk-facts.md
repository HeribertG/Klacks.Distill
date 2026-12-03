# MCP SDK facts for the Distill MCP server (T1 of delivery M1)

Package: `ModelContextProtocol.AspNetCore` **2.4.0** (newest stable 2.x on nuget.org on 2026-12-03; 2.3.1 is the minimum). It
pulls `ModelContextProtocol` 2.4.0 (hosting, `AddMcpServer`, the `With*Handler` extensions) and `ModelContextProtocol.Core` 2.4.0
(protocol types, `McpClient`). The test project references `ModelContextProtocol.Core` 2.4.0 as well for the SDK client. Checked on
2026-12-03 on `HOERBIPC` (.NET 10) from the package XML documentation and by running
`Klacks.Distill.Tests/Api/McpSdkFactsTests.cs`, which hosts the SDK in a minimal in-memory server (`McpSdkTestHost`, no database, no
Distill code). Re-run these tests before any version bump.

## Protocol revision 2026-07-28

Supported, stateless. The SDK's client with `McpClientOptions.ProtocolVersion = "2026-07-28"` (pinned, no fallback to `initialize`)
connects, lists tools and reads the server instructions. With `ProtocolVersion = null` the client probes `server/discover` and
settles on 2026-07-28. With `"2025-06-18"` it performs the `initialize` handshake against the same endpoint and the same stateless
server, and gets the same tools. The `ModelContextProtocol.Core` assembly knows 2024-11-05, 2025-03-26, 2025-06-18, 2025-11-25 and
2026-07-28 (`McpProtocolVersions`, internal).

## The five questions of the plan

1. **Stateless mode.** `HttpServerTransportOptions.SessionMode` of type `HttpServerSessionMode` (`Stateless`, `Stateful`,
   `StatefulForInitializeClients`); **the default is `Stateless`** in 2.4.0. `HttpServerTransportOptions.Stateless` (bool) is a
   proxy: `true` selects `Stateless`, `false` selects `Stateful`, and it reads `true` only for `Stateless`. Distill sets
   `SessionMode = HttpServerSessionMode.Stateless` explicitly. `EnableLegacySse = true` together with stateless throws at startup
   (default `false`).
2. **Endpoints mapped by `MapMcp("/mcp")` in stateless mode.** Exactly one: route pattern `/mcp/` (the raw text carries a trailing
   slash), HTTP method POST only. No GET, no DELETE, no `/sse`, no `/message`. Pinned by `McpSdkFactsTests` (SDK level) and by
   `McpEndpointShapeTests` (application level, ignored until T6 maps the endpoint). Consequences for D3:
   - Routing matches `/mcp`, `/mcp/` and `/MCP` (case-insensitive, trailing slash tolerated); the gate must not rely on a literal
     path.
   - In the minimal host a GET and a DELETE on `/mcp` answer 405 from routing alone (method mismatch). In Distill the UI fallback
     (`MapFallbackToFile`) would catch a GET first, so the gate still answers GET, HEAD and DELETE itself (decision D3 stands).
   - The SDK maps no legacy SSE route in stateless mode, so the "stop and ask" condition of the plan does not occur.
3. **Handlers.**
   - Registration: extension methods in `Microsoft.Extensions.DependencyInjection.McpServerBuilderExtensions` (package
     `ModelContextProtocol`): `WithListToolsHandler`, `WithCallToolHandler`, `WithListResourcesHandler`, `WithReadResourceHandler`,
     each taking a `McpRequestHandler<TParams, TResult>`, that is a `ValueTask<TResult>(RequestContext<TParams>, CancellationToken)`.
     `AddMcpServer(Action<McpServerOptions>)` comes from the same package, `WithHttpTransport(Action<HttpServerTransportOptions>)` from
     `HttpMcpServerBuilderExtensions`.
   - `RequestContext<T>.User` is the `ClaimsPrincipal` of the HTTP request (`HttpContext.User` after authentication and
     authorisation); the test sets it in a middleware and the handler reads the same name claim and `IsAuthenticated == true`.
   - `RequestContext<T>.Services` is a **new scoped** `IServiceProvider` per request (`McpServerOptions.ScopeRequests` default
     `true`; test: two list calls resolve two different scoped instances). Scoped services (the DbContext) are therefore usable in
     a handler.
   - `RequestContext<T>.Params` is the typed parameter object (nullable), with `Meta` (`JsonObject?`) for `_meta`.
   - **`server/discover` is answered by the SDK itself** from `ServerInfo`, `ServerInstructions` and the capabilities that follow
     from the registered handlers; no Distill code is needed. Test: the client reads `ServerInstructions` after the 2026-07-28
     discover and after the legacy `initialize`. A capability appears only when a handler exists: with only a list-tools handler
     `Tools` is advertised, `Prompts` and `Resources` are `null` (so "no prompts capability" in D7/T10 needs no extra code).
4. **Protocol era of a request (D12).** `request.JsonRpcRequest.Context?.ProtocolVersion` is `"2026-07-28"` for a modern request and
   `"2025-06-18"` (the negotiated version) for a legacy one. Additionally the modern request's `request.Params.Meta` contains
   `io.modelcontextprotocol/protocolVersion` (public constant `MetaKeys.ProtocolVersion`) plus `clientInfo` and `clientCapabilities`;
   a legacy `tools/list` has no `_meta`. D12 uses the `Context.ProtocolVersion` value (`Modern` when it starts a 2026-07-28 or later
   revision, `Legacy` otherwise); the `_meta` key is the cross-check pinned by the test. `clientInfo` is foreign text and is never
   logged.
5. **SDK client against `DistillApiFactory` (or any in-memory host).**
   ```
   var transport = new HttpClientTransport(
       new HttpClientTransportOptions { Endpoint = new Uri("http://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
       httpClient, ownsHttpClient: false);
   await using var client = await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = version });
   ```
   `version` = `null` (probe `server/discover`, falls back to `initialize` after the 5 s `DiscoverProbeTimeout` if the server does
   not know it), `"2026-07-28"` (pinned modern), `"2025-06-18"` (forced `initialize`). `client.ListToolsAsync()`,
   `ReadResourceAsync`, `ServerInstructions`, `ServerCapabilities` are the calls the tests need. Headers such as the bearer token go
   into `HttpClientTransportOptions.AdditionalHeaders` or the `HttpClient`'s default headers. The in-memory `HttpClient` comes from
   `factory.CreateClient()` (`TestServer`), so a test never opens a socket.

## Other findings

- A `Stateful` server refuses a 2026-07-28 request with `-32022 UnsupportedProtocolVersion`; `StatefulForInitializeClients` would
  serve both eras with sessions for initialize clients. Distill needs neither (the plan's choice `Stateless`).
- Unknown resource: the handler throws `McpProtocolException(message, McpErrorCode.ResourceNotFound)`; the message is what the client
  sees, so Distill passes a fixed text and never the URI (T10).
- `McpProtocolVersions` and several other protocol helpers are `internal`; tests use the version strings as constants.
- Verified in T8/T10/T11 (tests `McpCallLogApiTests`, `McpToolCallApiTests`, `McpRateLimitTests`, `McpProtocolSmokeTests`):
  - An incoming message filter (`WithMessageFilters(f => f.AddIncomingFilter(...))`) sees `server/discover` and `initialize`, which
    the SDK answers without a handler; `context.Services` is the request scope and `context.User` the authenticated principal, so the
    call log writes those two rows from the filter.
  - The SDK logs `"{ToolName}" completed. IsError = ...` at Information under the category `ModelContextProtocol.Server.McpServer`,
    with the name the caller sent (also an unknown one), and at Information it also writes the address of an unknown resource.
    Distill switches the category `ModelContextProtocol` off (`LogLevel.None`) in `AddDistillMcpServer`, so no SDK line reaches a log;
    Distill's own handlers log the skill name and exception types. Test `McpCallLogApiTests.No_log_line_holds_an_unknown_resource_address_tool_name_or_method_the_caller_sent`
    sends an unknown resource address, an unknown tool name and an unknown JSON-RPC method and finds none of the three in any log line;
    with the category at Information the same test fails on the resource address. A provider-specific filter rule (as the old test
    host had for its capture provider) overrides the category rule, so the host must not set one; `appsettings*.json` set none.
  - An unknown JSON-RPC method is answered by the SDK itself with HTTP **404** and the JSON-RPC error `-32601` ("Method '…' is not
    available.") in the SSE body; the SDK client turns that into an `HttpRequestException`, not an `McpProtocolException`.
  - A tool failure is a `CallToolResult` with `IsError = true`; a busy call, an unexpected exception and an unknown resource are
    protocol errors (`McpProtocolException`: `-32603` and `ResourceNotFound`), the client sees the fixed message only. A busy call
    carries no error body inside Distill (`McpToolCallResult.Refused`, empty text, 0 result characters in the call log); the endpoint
    answers it with `McpServerTexts.Busy`.
  - The 30-second limit of a call (`McpCallLimits.CallTimeout`) is cooperative: it cancels the `CancellationToken` that the skill and
    its database calls receive. A step that does not observe the token runs until it returns; only then does the call answer
    `TimedOut`. There is no hard limit that abandons a running step.
  - The failed sign-in throttle (`McpUnauthorizedThrottle`) is Distill's own, not the SDK's: the token lookup always runs, so a valid
    token signs in also from an address with 20 failures in the last minute (all local tools share 127.0.0.1); the throttle only turns
    the 401 of a further failed attempt into 429. It holds at most 10,000 addresses (a new one is answered 429 while it is full) and
    removes ended windows at most once per second. Tests: `McpUnauthorizedThrottleTests`, `McpEndpointAuthTests`.
  - `RateLimiter` fixed window has no `TimeProvider` in the pipeline, so the test makes 61 real calls (60 pass, the 61st is 429).
    `UseRateLimiter` must run after `UseAuthorization` so that the policy can partition by the token-id claim.
  - The tool annotations `ReadOnlyHint` and `OpenWorldHint` arrive at the client as set; a capability appears only for a registered
    handler type (no prompts handler, so no prompts capability).
