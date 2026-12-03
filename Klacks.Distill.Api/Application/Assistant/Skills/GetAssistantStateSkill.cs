// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Reports the settings the assistant can propose to change and get_token_budget does not report: the note language, spoken replies
/// on or off and the voice. Read-only: it reads through <see cref="IDistillSettingsProvider"/> and <see cref="ISpeechSettingsReader"/>.
/// </summary>
/// <param name="settings">The effective note language</param>
/// <param name="speech">The effective speech settings</param>
public sealed class GetAssistantStateSkill(IDistillSettingsProvider settings, ISpeechSettingsReader speech) : IAssistantSkill
{
    private const string Text =
        "Get the settings you can propose to change besides the token limit: the language new notes are written in, whether answers are read aloud, and the voice that reads them.";

    public string Name => AssistantSkillNames.GetAssistantState;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Read;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var language = (await settings.GetAsync(cancellationToken)).NoteLanguage;
        var voice = await speech.GetAsync(cancellationToken);
        return SkillResult.Ok(new AssistantStateResult(language, voice.SpokenReplies, voice.ReplyVoice));
    }
}
