// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class AddLlmModelCommandHandlerTests
{
    private const string ModelId = "chat";

    private ILlmSettingsRepository _repository = null!;
    private AddLlmModelCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
        _repository.FindProviderAsync(LlmProviderIds.DeepSeek, Arg.Any<CancellationToken>())
            .Returns(new LlmProviderSetting { ProviderId = LlmProviderIds.DeepSeek });
        _handler = new AddLlmModelCommandHandler(_repository);
    }

    [Test]
    public async Task A_new_model_is_stored_enabled_and_not_default_with_trimmed_ids()
    {
        LlmModelSetting? stored = null;
        await _repository.AddModelAsync(Arg.Do<LlmModelSetting>(model => stored = model), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(new AddLlmModelCommand(NewInput($" {ModelId} ")), CancellationToken.None);

        result.ShouldBe(AddLlmModelResult.Added);
        stored.ShouldNotBeNull();
        stored.ModelId.ShouldBe(ModelId);
        stored.IsEnabled.ShouldBeTrue();
        stored.IsDefault.ShouldBeFalse();
    }

    [Test]
    public async Task A_duplicate_is_detected_on_the_trimmed_id()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(new LlmModelSetting { ModelId = ModelId });

        var result = await _handler.Handle(new AddLlmModelCommand(NewInput($" {ModelId} ")), CancellationToken.None);

        result.ShouldBe(AddLlmModelResult.DuplicateModelId);
        await _repository.DidNotReceive().AddModelAsync(Arg.Any<LlmModelSetting>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task An_unknown_provider_is_reported()
    {
        var input = NewInput(ModelId);
        input.ProviderId = "nonexistent";

        var result = await _handler.Handle(new AddLlmModelCommand(input), CancellationToken.None);

        result.ShouldBe(AddLlmModelResult.UnknownProvider);
        await _repository.DidNotReceive().AddModelAsync(Arg.Any<LlmModelSetting>(), Arg.Any<CancellationToken>());
    }

    private static LlmModelInput NewInput(string modelId) => new()
    {
        ModelId = modelId, ModelName = "Chat", ApiModelId = "deepseek-chat", ProviderId = LlmProviderIds.DeepSeek,
    };
}
