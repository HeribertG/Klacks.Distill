// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Slack;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The application's own service registrations build the pipeline with the singleton Slack chat reader and name cache, with scope
/// validation and build validation switched on, so no singleton holds a scoped service.
/// </summary>
[TestFixture]
public class PipelineCompositionTests
{
    [Test]
    public void The_pipeline_is_built_with_the_singleton_slack_reader_and_no_captive_scoped_dependency()
    {
        using var baseFactory = new DistillApiFactory();
        using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseDefaultServiceProvider(options =>
        {
            options.ValidateScopes = true;
            options.ValidateOnBuild = true;
        }));

        var reader = factory.Services.GetRequiredService<IChatSourceReader>();
        reader.ShouldBeOfType<SlackChatReader>();
        factory.Services.GetRequiredService<IChatSourceReader>().ShouldBeSameAs(reader);
        factory.Services.GetRequiredService<SlackUserNameCache>().ShouldBeSameAs(factory.Services.GetRequiredService<SlackUserNameCache>());
        factory.Services.GetRequiredService<SlackApiClient>().ShouldNotBeNull();

        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DistillPipeline>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IDistillPipeline>().ShouldBeOfType<StatusRecordingPipeline>();
        Should.Throw<InvalidOperationException>(() => factory.Services.GetRequiredService<DistillPipeline>());
    }
}
