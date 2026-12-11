// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Klacks.Distill.Api.Application.Commands;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// A guard handler checks every request that leaves through a named HTTP client, but a <see cref="DelegatingHandler"/> that overrides
/// only <c>SendAsync</c> leaves the synchronous <c>Send</c> unchecked: it would forward the request to the inner handler without the
/// check. So every guard handler of the API (a <see cref="DelegatingHandler"/> whose name ends in <c>GuardHandler</c>) that overrides
/// <c>SendAsync</c> must also override <c>Send</c>, and every other <see cref="DelegatingHandler"/> must be named in the explicit list
/// of handlers that are not guards, so a new guard cannot escape the rule by its name. The behaviour of each override (it refuses
/// before the inner handler is reached) is proven in the handler's own tests.
/// </summary>
[TestFixture]
public class GuardHandlerSendOverrideGuardTests
{
    private const string GuardHandlerSuffix = "GuardHandler";
    private const string SendName = "Send";
    private const string SendAsyncName = "SendAsync";

    private static readonly string[] NotGuardHandlers = ["LocalSttApiKeyHandler", "ResponseObservingHandler"];

    private static readonly string[] ExpectedGuardHandlers =
        ["DiscourseAuthorisationGuardHandler", "PrivateDestinationGuardHandler", "ReadOnlyRequestGuardHandler", "TelegramBotRequestGuardHandler"];

    private static readonly BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [Test]
    public void Every_guard_handler_that_overrides_send_async_also_overrides_send()
    {
        var offenders = GuardHandlers().Where(OverridesSendAsyncOnly).Select(type => type.Name).ToList();

        offenders.ShouldBeEmpty("Add a Send override that throws the handler's refusal exception to these guard handlers.");
    }

    [Test]
    public void The_guard_sees_the_guard_handlers_of_the_api()
    {
        GuardHandlers().Select(type => type.Name).ShouldBe(ExpectedGuardHandlers, ignoreOrder: true);
        GuardHandlers().Where(type => type.GetMethod(SendAsyncName, Declared, [typeof(HttpRequestMessage), typeof(CancellationToken)]) is not null)
            .Count().ShouldBe(ExpectedGuardHandlers.Length);
    }

    [Test]
    public void Every_other_delegating_handler_is_named_in_the_list_of_non_guards()
    {
        var unlisted = DelegatingHandlers()
            .Where(type => !IsGuardHandlerName(type) && !NotGuardHandlers.Contains(type.Name, StringComparer.Ordinal))
            .Select(type => type.Name)
            .ToList();

        unlisted.ShouldBeEmpty("Name a new guard like XGuardHandler, or list a handler that is not a guard here.");
        NotGuardHandlers.Where(name => DelegatingHandlers().All(type => type.Name != name)).ShouldBeEmpty();
    }

    [TestCase(typeof(SendAsyncOnlyGuardHandler), true)]
    [TestCase(typeof(SendOnlyGuardHandler), false)]
    [TestCase(typeof(BothGuardHandler), false)]
    [TestCase(typeof(NeitherGuardHandler), false)]
    public void The_guard_detects_a_guard_handler_that_overrides_send_async_only(Type sample, bool offends)
    {
        OverridesSendAsyncOnly(sample).ShouldBe(offends);
    }

    [TestCase(typeof(SendAsyncOnlyGuardHandler), true)]
    [TestCase(typeof(UnnamedHandler), false)]
    public void The_guard_detects_a_handler_that_hides_behind_another_name(Type sample, bool isGuardName)
    {
        IsGuardHandlerName(sample).ShouldBe(isGuardName);
    }

    private static IEnumerable<Type> DelegatingHandlers() =>
        typeof(RenewSlackTokenCommand).Assembly.GetTypes().Where(type => type.IsClass && typeof(DelegatingHandler).IsAssignableFrom(type));

    private static IEnumerable<Type> GuardHandlers() => DelegatingHandlers().Where(IsGuardHandlerName);

    private static bool IsGuardHandlerName(Type type) => type.Name.EndsWith(GuardHandlerSuffix, StringComparison.Ordinal);

    private static bool OverridesSendAsyncOnly(Type type) =>
        type.GetMethod(SendAsyncName, Declared, [typeof(HttpRequestMessage), typeof(CancellationToken)]) is not null
        && type.GetMethod(SendName, Declared, [typeof(HttpRequestMessage), typeof(CancellationToken)]) is null;

    private sealed class SendAsyncOnlyGuardHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            base.SendAsync(request, cancellationToken);
    }

    private sealed class SendOnlyGuardHandler : DelegatingHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            base.Send(request, cancellationToken);
    }

    private sealed class BothGuardHandler : DelegatingHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            base.SendAsync(request, cancellationToken);
    }

    private sealed class NeitherGuardHandler : DelegatingHandler;

    private sealed class UnnamedHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            base.SendAsync(request, cancellationToken);
    }
}
