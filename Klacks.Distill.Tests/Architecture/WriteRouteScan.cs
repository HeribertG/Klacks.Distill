// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Presentation.Security;
using Klacks.Distill.Api.Presentation.Vault;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Finds every write route (POST, PUT, DELETE, PATCH) of the controllers by reflection and resolves its policies with the real
/// registration of the session (<see cref="SessionAuthenticationSetup.AddDistillSession"/>), so a route counts as guarded only when a
/// policy really contains <see cref="UnrestrictedSessionRequirement"/>, whatever its name. The vault's device policy is registered too, so
/// a device route resolves; it never counts as unrestricted. What it does not see (re-review 2026-12-06):
/// verbs given by <c>[AcceptVerbs]</c> or a <c>[Route]</c> on an action without an HTTP method attribute, actions a controller inherits
/// (only <c>DeclaredOnly</c> methods are read), GET routes with a side effect, and endpoints outside the controllers (<c>MapMcp</c>
/// and any other <c>Map*</c> call). A new route of such a form needs its own check.
/// </summary>
public static partial class WriteRouteScan
{
    private const string RouteValue = "00000000-0000-0000-0000-000000000001";
    private static readonly string[] WriteMethods = ["POST", "PUT", "DELETE", "PATCH"];

    public static IReadOnlyList<WriteRoute> Routes { get; } = Scan();

    /// <returns>The path of a template with a fixed GUID for every route value</returns>
    public static string PathOf(WriteRoute route) => "/" + RouteParameter().Replace(route.Template, RouteValue);

    private static List<WriteRoute> Scan()
    {
        using var services = new ServiceCollection().AddLogging().AddDistillSession().AddDistillVaultDeviceAuth().BuildServiceProvider();
        var policies = services.GetRequiredService<IAuthorizationPolicyProvider>();
        var routes = new List<WriteRoute>();
        foreach (var controller in typeof(SessionAuthenticationSetup).Assembly.GetTypes()
                     .Where(type => type is { IsAbstract: false, IsClass: true } && typeof(ControllerBase).IsAssignableFrom(type)))
        {
            var prefix = controller.GetCustomAttribute<RouteAttribute>(inherit: true)?.Template ?? string.Empty;
            var controllerAuthorize = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToList();
            var controllerAnonymous = controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null;
            foreach (var action in controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                var anonymous = controllerAnonymous || action.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
                var policyNames = controllerAuthorize.Concat(action.GetCustomAttributes<AuthorizeAttribute>())
                    .Select(attribute => attribute.Policy)
                    .OfType<string>()
                    .ToList();
                var unrestricted = policyNames.Any(name =>
                    policies.GetPolicyAsync(name).GetAwaiter().GetResult()!.Requirements.OfType<UnrestrictedSessionRequirement>().Any());
                foreach (var http in action.GetCustomAttributes<HttpMethodAttribute>())
                {
                    var template = string.IsNullOrEmpty(http.Template) ? prefix : $"{prefix}/{http.Template}";
                    routes.AddRange(http.HttpMethods
                        .Where(method => WriteMethods.Contains(method, StringComparer.Ordinal))
                        .Select(method => new WriteRoute(method, template, anonymous, unrestricted)));
                }
            }
        }

        return routes;
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
