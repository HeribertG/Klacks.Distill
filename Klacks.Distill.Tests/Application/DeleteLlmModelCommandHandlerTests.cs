// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class DeleteLlmModelCommandHandlerTests
{
    private const string ModelId = "chat";

    private ILlmSettingsRepository _repository = null!;
    private DeleteLlmModelCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ILlmSettingsRepository>();
        _handler = new DeleteLlmModelCommandHandler(_repository);
    }

    [Test]
    public async Task An_unknown_model_is_reported_and_nothing_is_removed()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns((LlmModelSetting?)null);

        (await Handle()).ShouldBe(DeleteLlmModelResult.UnknownModel);
        await _repository.DidNotReceive().RemoveNonDefaultModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_default_model_is_refused_and_not_removed()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(Model(isDefault: true));

        (await Handle()).ShouldBe(DeleteLlmModelResult.IsDefault);
        await _repository.DidNotReceive().RemoveNonDefaultModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Another_model_is_removed()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(Model(isDefault: false));
        _repository.RemoveNonDefaultModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(true);

        (await Handle()).ShouldBe(DeleteLlmModelResult.Deleted);
    }

    [Test]
    public async Task A_model_that_became_default_meanwhile_is_refused()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(Model(isDefault: false), Model(isDefault: true));
        _repository.RemoveNonDefaultModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(false);

        (await Handle()).ShouldBe(DeleteLlmModelResult.IsDefault);
    }

    [Test]
    public async Task A_model_that_vanished_meanwhile_is_reported_as_unknown()
    {
        _repository.FindModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(Model(isDefault: false), (LlmModelSetting?)null);
        _repository.RemoveNonDefaultModelAsync(ModelId, Arg.Any<CancellationToken>()).Returns(false);

        (await Handle()).ShouldBe(DeleteLlmModelResult.UnknownModel);
    }

    private Task<DeleteLlmModelResult> Handle() => _handler.Handle(new DeleteLlmModelCommand(ModelId), CancellationToken.None);

    private static LlmModelSetting Model(bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ModelId = ModelId, ModelName = ModelId, ApiModelId = ModelId, ProviderId = "ollama", IsEnabled = true,
        IsDefault = isDefault,
    };
}
