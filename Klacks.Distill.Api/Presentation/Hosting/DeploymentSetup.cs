// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Reads the section <c>Distill:Deployment</c> and prepares the internet mode. The start stops with an exception that names every
/// problem when <see cref="InternetModeStartupCheck"/> finds one (fail closed); a mode name the configuration cannot read stops it too.
/// In the internet mode the allowed host is exactly the host of the public origin (a request without a host is refused as well),
/// forwarded headers (<c>X-Forwarded-For</c>, <c>X-Forwarded-Proto</c>) are trusted only one hop deep and only from the trusted proxy:
/// a proxy on this computer is trusted by its unix domain socket (every listener is a socket, the headers count only on a connection
/// without an IP address, which is the socket), a proxy elsewhere by its private network over TCP; loopback is never trusted. The
/// socket file gets the mode 0660 once the server listens (its group is the service's primary group, shared with the proxy alone, see
/// deploy/systemd). HSTS is sent for one year with subdomains and without preload, and the session cookie is named
/// <c>__Host-distill_session</c> and is always <c>Secure</c> (whatever scheme the request names), with <c>Path=/</c> and no domain, as the
/// prefix demands. The local mode keeps all of this as it was: no
/// forwarded headers, no HSTS, the hosts of <c>AllowedHosts</c>; a request for <c>localhost</c> is forwarded to the listening address
/// (<see cref="Klacks.Distill.Api.Presentation.Middleware.CanonicalLocalHostMiddleware"/>).
/// </summary>
public static class DeploymentSetup
{
    private const string StartRefusedPrefix = "Distill does not start in the internet mode: ";
    private const string ProblemSeparator = " ";


    /// <param name="builder">The application builder; its configuration supplies the section</param>
    public static WebApplicationBuilder AddDistillDeployment(this WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(DeploymentOptions.SectionName);
        var options = section.Get<DeploymentOptions>() ?? new DeploymentOptions();
        var listeners = ReadListeners(builder.Configuration);
        var problems = InternetModeStartupCheck.FindProblems(options, builder.Configuration[DeploymentDefaults.AllowedHostsKey], listeners);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(StartRefusedPrefix + string.Join(ProblemSeparator, problems));
        }

        var trust = new DeploymentProxyTrust(
            options.IsInternet && InternetModeStartupCheck.TrustsUnixSocketProxy(options.TrustedProxyNetwork, listeners),
            listeners.UnixSocketPaths);
        builder.Services.Configure<DeploymentOptions>(section);
        builder.Services.PostConfigure<DeploymentOptions>(configured => configured.ListeningUrls = listeners.Urls);
        builder.Services.AddSingleton(trust);
        if (!options.IsInternet)
        {
            return builder;
        }

        var host = PublicOriginRule.HostOf(options.PublicOrigin)!;
        builder.Services.Configure<HostFilteringOptions>(filtering =>
        {
            filtering.AllowedHosts = [host];
            filtering.AllowEmptyHosts = false;
        });
        builder.Services.Configure<ForwardedHeadersOptions>(forwarded =>
        {
            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            forwarded.ForwardLimit = DeploymentDefaults.ForwardLimit;
            forwarded.KnownProxies.Clear();
            forwarded.KnownIPNetworks.Clear();
            if (!trust.TrustsUnixSocket && InternetModeStartupCheck.TryParseNetwork(options.TrustedProxyNetwork, out var network))
            {
                forwarded.KnownIPNetworks.Add(network);
            }
        });
        builder.Services.PostConfigure<CookieAuthenticationOptions>(
            CookieAuthenticationDefaults.AuthenticationScheme,
            cookie =>
            {
                cookie.Cookie.Name = SessionCookie.InternetName;
                cookie.Cookie.Path = SessionCookie.Path;
                cookie.Cookie.Domain = null;
                cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            });
        builder.Services.AddHsts(hsts =>
        {
            hsts.MaxAge = TimeSpan.FromDays(DeploymentDefaults.HstsMaxAgeDays);
            hsts.IncludeSubDomains = true;
            hsts.Preload = false;
        });
        return builder;
    }

    private static DeploymentListeners ReadListeners(IConfiguration configuration) => new(
        configuration[DeploymentDefaults.UrlsKey],
        configuration[DeploymentDefaults.HttpPortsKey],
        configuration[DeploymentDefaults.HttpsPortsKey],
        configuration.GetSection(DeploymentDefaults.KestrelEndpointsKey).GetChildren()
            .Select(endpoint => endpoint[DeploymentDefaults.KestrelEndpointUrlKey] ?? string.Empty)
            .ToList());

    /// <summary>Writes the warnings of <see cref="DeploymentWarnings"/> to the log, once at the start.</summary>
    /// <param name="app">The application</param>
    public static WebApplication LogDistillDeploymentWarnings(this WebApplication app)
    {
        var configuration = app.Configuration;
        var warnings = DeploymentWarnings.Find(
            app.Services.GetRequiredService<IOptions<DeploymentOptions>>().Value,
            configuration[DeploymentDefaults.AllowedHostsKey],
            configuration[DeploymentDefaults.UrlsKey],
            configuration[DeploymentDefaults.HttpPortsKey],
            configuration[DeploymentDefaults.HttpsPortsKey]);
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(DeploymentDefaults.WarningsCategory);
        foreach (var warning in warnings)
        {
            logger.LogWarning("{DeploymentWarning}", warning);
        }

        return app;
    }

    /// <summary>
    /// Trusts the forwarded headers of the reverse proxy; the local mode adds nothing. Behind a unix domain socket only a connection
    /// without an IP address may set them: with no proxy network configured the middleware itself would believe any caller.
    /// <b>Assumption:</b> a connection without <c>RemoteIpAddress</c> is the unix socket of the proxy. That holds because the start check
    /// allows no other listener next to the sockets and Kestrel gives every TCP connection an address. A future transport without an IP
    /// address (named pipes, an in-process server) would be trusted as well and must be refused by the start check first (guards:
    /// <c>InternetModeForwardedHeadersTests</c>, <c>SignInSecurityApiTests</c>).
    /// </summary>
    /// <param name="app">The application</param>
    public static WebApplication UseDistillForwardedHeaders(this WebApplication app)
    {
        if (!app.Services.GetRequiredService<IOptions<DeploymentOptions>>().Value.IsInternet)
        {
            return app;
        }

        if (app.Services.GetRequiredService<DeploymentProxyTrust>().TrustsUnixSocket)
        {
            app.UseWhen(context => context.Connection.RemoteIpAddress is null, socket => socket.UseForwardedHeaders());
        }
        else
        {
            app.UseForwardedHeaders();
        }

        return app;
    }

    /// <summary>
    /// Gives every unix domain socket the API listens on the mode 0660 once the server has started (the service's umask creates it 0600,
    /// which shuts the proxy out); on Windows nothing is changed. A socket that cannot be changed stays closed to the proxy and is logged.
    /// </summary>
    /// <param name="app">The application</param>
    public static WebApplication UseDistillUnixSocketFileMode(this WebApplication app)
    {
        var paths = app.Services.GetRequiredService<DeploymentProxyTrust>().UnixSocketPaths;
        if (paths.Count == 0)
        {
            return app;
        }

        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(DeploymentDefaults.WarningsCategory);
        app.Lifetime.ApplicationStarted.Register(() =>
        {
            if (OperatingSystem.IsWindows())
            {
                return;
            }

            foreach (var path in paths)
            {
                try
                {
                    File.SetUnixFileMode(path, DeploymentDefaults.UnixSocketFileMode);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning("The unix socket {SocketPath} keeps its mode; the proxy may not reach it ({ErrorKind}).", path, exception.GetType().Name);
                }
            }
        });
        return app;
    }

    /// <summary>Sends HSTS on https answers in the internet mode; the local mode adds nothing.</summary>
    /// <param name="app">The application</param>
    public static WebApplication UseDistillHsts(this WebApplication app)
    {
        if (app.Services.GetRequiredService<IOptions<DeploymentOptions>>().Value.IsInternet)
        {
            app.UseHsts();
        }

        return app;
    }
}
