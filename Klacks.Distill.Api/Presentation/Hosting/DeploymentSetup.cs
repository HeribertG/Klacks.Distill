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
/// forwarded headers (<c>X-Forwarded-For</c>, <c>X-Forwarded-Proto</c>) are trusted only from the trusted proxy network and only one
/// hop deep (a proxy on this computer is trusted on both loopback addresses, 127.0.0.1 and ::1, because the API then listens on
/// loopback alone and the proxy may connect over either), HSTS is sent for one year with subdomains and without preload, and the session cookie is named
/// <c>__Host-distill_session</c> and is always <c>Secure</c> (whatever scheme the request names), with <c>Path=/</c> and no domain, as the
/// prefix demands. The local mode keeps all of this as it was: no
/// forwarded headers, no HSTS, the hosts of <c>AllowedHosts</c>.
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
        var problems = InternetModeStartupCheck.FindProblems(
            options, builder.Configuration[DeploymentDefaults.AllowedHostsKey], ReadListeners(builder.Configuration));
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(StartRefusedPrefix + string.Join(ProblemSeparator, problems));
        }

        builder.Services.Configure<DeploymentOptions>(section);
        if (!options.IsInternet)
        {
            return builder;
        }

        var host = PublicOriginRule.HostOf(options.PublicOrigin)!;
        InternetModeStartupCheck.TryParseNetwork(options.TrustedProxyNetwork, out var network);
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
            forwarded.KnownIPNetworks.Add(network);
            if (InternetModeStartupCheck.IsLoopbackProxy(network))
            {
                forwarded.KnownIPNetworks.Clear();
                forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(DeploymentDefaults.LoopbackProxyNetworkIPv4));
                forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(DeploymentDefaults.LoopbackProxyNetworkIPv6));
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

    /// <summary>Trusts the forwarded headers of the reverse proxy; the local mode adds nothing.</summary>
    /// <param name="app">The application</param>
    public static WebApplication UseDistillForwardedHeaders(this WebApplication app)
    {
        if (app.Services.GetRequiredService<IOptions<DeploymentOptions>>().Value.IsInternet)
        {
            app.UseForwardedHeaders();
        }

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
