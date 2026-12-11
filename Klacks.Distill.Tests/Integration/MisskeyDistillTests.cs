// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MisskeyPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Misskey account in Distill mode over the real pipeline, chat pass and Misskey reader against the in-memory server: one distilled
/// note per note or chat message, a note that waits while no model is usable and is then read again by its note id, and the prompt
/// that the real distiller builds from what the reader produced (the text as the body, no server host, no ids, no token).
/// </summary>
[TestFixture]
public class MisskeyDistillTests
{
    private const string Hello = "Hello Anna";

    private MisskeyPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MisskeyPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.Distill);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_distill_account_gets_one_distilled_note_per_item()
    {
        _rig.Add(1, text: Hello);
        _rig.Add(2, "reply");
        _rig.AddChat(3);

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(3);
        result.Notified.ShouldBe(0);
        _rig.Distiller.DistilledExternalIds.ShouldBe([NoteExternalId(1), NoteExternalId(2), ChatExternalId(3)]);
        _rig.Distiller.Messages.Select(message => message.ChatContext).ShouldBe([ChatContext.Mention, ChatContext.Reply, ChatContext.DirectMessage]);
        _rig.Distiller.Messages.ShouldAllBe(message => message.Platform == MessagePlatform.Misskey);
        _rig.Distiller.Messages[0].BodyText.ShouldBe(Hello);
        var references = await RefsAsync();
        references.Count.ShouldBe(3);
        references.ShouldAllBe(reference => !reference.ExcludedFromAi && reference.State == ProcessingState.Distilled);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(3);
        (await check.MessageNotes.AsNoTracking().ToListAsync()).ShouldAllBe(note => !note.WithoutAi);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_waiting_note_is_read_again_and_distilled()
    {
        _rig.Llm.Configured = false;
        _rig.Add(1, text: Hello);
        var blocked = await _rig.RunAsync();
        blocked.SkippedNoLlm.ShouldBe(1);
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Pending);
        _rig.Llm.Configured = true;
        _rig.Host.Handler.OnJson(
            FakeMisskeyServer.NotePath,
            MisskeyTestJson.NoteNode(NoteId(1), text: Hello, created: Iso(Start.AddHours(-1).AddSeconds(1))).ToJsonString());

        var result = await _rig.RunAsync();

        result.Distilled.ShouldBe(1);
        _rig.Host.NoteRequests.Single().Body.ShouldBe($$"""{"noteId":"{{NoteId(1)}}"}""");
        _rig.Host.MessageRequests.ShouldBeEmpty();
        _rig.Distiller.DistilledExternalIds.ShouldBe([NoteExternalId(1)]);
        _rig.Distiller.Messages.Single().BodyText.ShouldBe(Hello);
        (await RefsAsync()).Single().State.ShouldBe(ProcessingState.Distilled);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task The_prompt_holds_the_text_and_no_host_or_ids()
    {
        _rig.Add(1, "mention", text: Hello, visibility: "specified");
        await _rig.RunAsync();
        var message = _rig.Distiller.Messages.Single();
        var provider = Substitute.For<ILLMProvider>();
        provider.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LLMProviderResponse { Success = true, Content = "{}", Usage = new LLMUsage() });
        var llm = new ConfiguredLlm(provider, FakeLlmProviderFactory.ApiModelId);
        var account = new SourceAccount
        {
            Id = AccountId, Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, ProcessingMode = SourceProcessingMode.Distill,
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = AccountId, Platform = MessagePlatform.Misskey, ExcludedFromAi = false,
            ChatContext = ChatContext.DirectMessage,
        };

        await new MessageDistiller().DistillAsync(
            llm, account, reference, message, DistillerDefaults.DefaultNoteLanguage, false, new HashSet<string>(), CancellationToken.None);

        var request = provider.ReceivedCalls().First().GetArguments().OfType<LLMProviderRequest>().Single();
        request.SystemPrompt.ShouldBe(ChatDistillerPrompt.SystemText(DistillerDefaults.DefaultNoteLanguage));
        request.Message.ShouldBe(ChatDistillerPrompt.UserText(message));
        request.Message.ShouldContain(Hello);
        request.Message.ShouldContain("Where: Direct message");
        request.Message.ShouldContain("Platform: Misskey");
        foreach (var forbidden in new[] { DefaultHost, Id(1), NoteId(1), NoteExternalId(1), Token, OwnId, MisskeyTestJson.SenderId })
        {
            request.Message.ShouldNotContain(forbidden);
        }
    }
}
