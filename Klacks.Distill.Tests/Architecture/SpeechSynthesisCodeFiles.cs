// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The explicit list of the API files that spoken replies and the automatic installation of the speech models added (relative to the
/// API project), shared by the guards of this delivery.
/// A list and not a name pattern, so a file that is added later has to be added here on purpose.
/// </summary>
internal static class SpeechSynthesisCodeFiles
{
    private static readonly string[] RelativePaths =
    [
        "Application/Commands/SynthesizeSpeechCommand.cs",
        "Application/Options/SpeechServiceOptions.cs",
        "Application/Constants/SpeechSynthesisRules.cs",
        "Application/Handlers/GetVoiceStatusQueryHandler.cs",
        "Application/Handlers/SynthesizeSpeechCommandHandler.cs",
        "Application/Interfaces/ILocalTtsClient.cs",
        "Application/Queries/GetVoiceStatusQuery.cs",
        "Application/Resources/EffectiveSpeechSettings.cs",
        "Application/Resources/SpeechSynthesisInput.cs",
        "Application/Resources/SpeechSynthesisResult.cs",
        "Application/Resources/VoiceStatus.cs",
        "Application/Services/LocalSpeechTarget.cs",
        "Application/Services/SpokenTextPreparer.cs",
        "Application/Services/SpokenTokenFilter.cs",
        "Application/Services/TtsTextSanitizer.cs",
        "Domain/Constants/SpeechVoiceIds.cs",
        "Infrastructure/Speech/LocalTtsClient.cs",
        "Infrastructure/Speech/LocalTtsContract.cs",
        "Application/Constants/SpeechModelInstallRules.cs",
        "Application/Interfaces/ILocalSpeechModelsClient.cs",
        "Application/Services/SpeechModelInstallStatus.cs",
        "Application/Services/SpeechModelInstaller.cs",
        "Domain/Constants/SpeechModelIds.cs",
        "Domain/Enums/SpeechModelInstallState.cs",
        "Infrastructure/Background/SpeechModelInstallService.cs",
        "Infrastructure/Speech/CappedContentReader.cs",
        "Infrastructure/Speech/LocalSpeechModelList.cs",
        "Infrastructure/Speech/LocalSpeechModelsClient.cs",
    ];

    internal static IReadOnlyList<string> Paths() =>
        RelativePaths.Select(relative => Path.Combine(RepositoryPaths.ApiRoot(), relative.Replace('/', Path.DirectorySeparatorChar))).ToList();
}
