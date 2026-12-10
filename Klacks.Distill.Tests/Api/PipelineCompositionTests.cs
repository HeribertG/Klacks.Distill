// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The application's own service registrations build the pipeline with the kind-routing chat reader (scoped, because the Telegram
/// reader is), the singleton Slack reader and name cache, with scope validation and build validation switched on, so no singleton holds
/// a scoped service. The pipeline gets the sender block rules (without them nothing would be held back, silently).
/// </summary>
[TestFixture]
public class PipelineCompositionTests
{
    [Test]
    public void The_pipeline_is_built_with_the_routing_reader_the_singleton_slack_reader_and_no_captive_scoped_dependency()
    {
        using var baseFactory = new DistillApiFactory();
        using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseDefaultServiceProvider(options =>
        {
            options.ValidateScopes = true;
            options.ValidateOnBuild = true;
        }));

        Should.Throw<InvalidOperationException>(() => factory.Services.GetRequiredService<IChatSourceReader>());
        var slack = factory.Services.GetRequiredService<SlackChatReader>();
        factory.Services.GetRequiredService<SlackChatReader>().ShouldBeSameAs(slack);
        factory.Services.GetRequiredService<SlackUserNameCache>().ShouldBeSameAs(factory.Services.GetRequiredService<SlackUserNameCache>());
        factory.Services.GetRequiredService<SlackApiClient>().ShouldNotBeNull();

        using var scope = factory.Services.CreateScope();
        using var otherScope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IChatSourceReader>().ShouldBeOfType<ChatSourceReaderRouter>();
        scope.ServiceProvider.GetRequiredService<SlackChatReader>().ShouldBeSameAs(slack);
        scope.ServiceProvider.GetRequiredService<TelegramChatReader>()
            .ShouldNotBeSameAs(otherScope.ServiceProvider.GetRequiredService<TelegramChatReader>());
        scope.ServiceProvider.GetRequiredService<DistillPipeline>().HoldsBackSenders.ShouldBeTrue();
        scope.ServiceProvider.GetRequiredService<IDistillPipeline>().ShouldBeOfType<StatusRecordingPipeline>();
        Should.Throw<InvalidOperationException>(() => factory.Services.GetRequiredService<DistillPipeline>());
    }
}
