// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Klacks.Distill.Api.Presentation.Controllers;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Mvc.Routing;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Every write on a provider route of the AI settings carries the IT lock; a new provider write without it would let a person change
/// where the company's messages go although IT locked it.
/// </summary>
[TestFixture]
public class ProviderSettingsLockGuardTests
{
    private const string ProviderRoutePrefix = "providers";
    private const string ProviderModelUpdateSuffix = "/models/sync";
    private const string ReadMethod = "GET";

    [Test]
    public void Every_provider_write_action_is_locked()
    {
        var missing = typeof(LlmSettingsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(method => method.GetCustomAttributes<HttpMethodAttribute>().Select(route => (method, route)))
            .Where(pair => pair.route.Template is not null
                && pair.route.Template.StartsWith(ProviderRoutePrefix, StringComparison.Ordinal)
                && !pair.route.Template.EndsWith(ProviderModelUpdateSuffix, StringComparison.Ordinal)
                && !pair.route.HttpMethods.Contains(ReadMethod))
            .Where(pair => pair.method.GetCustomAttribute<ProviderSettingsLockAttribute>() is null)
            .Select(pair => $"{string.Join(',', pair.route.HttpMethods)} {pair.route.Template}")
            .ToList();

        missing.ShouldBeEmpty();
    }

    [Test]
    public void The_guard_sees_the_four_provider_writes()
    {
        typeof(LlmSettingsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Count(method => method.GetCustomAttribute<ProviderSettingsLockAttribute>() is not null)
            .ShouldBe(4);
    }
}
