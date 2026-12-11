// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

public static class FieldLimits
{
    public const int NameLength = 200;
    public const int HostLength = 255;
    public const int SecretLength = 4000;
    public const int MaxProtectedSecretLength = 65536;
    public const int SecretInputLength = 800;
    public const int ExternalIdLength = 100;
    public const int SubjectLength = 500;
    public const int TopicLength = 200;
    public const int GistLength = 1000;
    public const int ReasonLength = 500;
    public const int BriefingLength = 160;
    public const int LanguageLength = 10;
    public const int ErrorLength = 200;
    public const int ProviderIdLength = 50;
    public const int ModelIdLength = 100;
    public const int UrlLength = 500;
    public const int ApiVersionLength = 50;
    public const int PasswordHashLength = 500;
    public const int SessionTokenHashLength = 64;
    public const int IpAddressLength = 45;
    public const int ChatIdLength = 32;
    public const int IconKeyLength = 40;
    public const int NotifyPreviewMaxLength = 280;
    public const int NotifyPreviewWordWindow = 40;
    public const int InternetMessageIdLength = 250;
    public const int ServiceKeyLength = 32;
    public const int ServiceReasonLength = 32;
    public const int ReplyVoiceLength = 16;
    public const int AssistantActionValueLength = 32;
    public const int NotificationSubjectKeyLength = 64;
    public const int NotificationLanguageLength = 2;
    public const int BotUserNameLength = 32;
    public const int LinkBaseUrlLength = 200;
    public const int McpLabelLength = 60;
    public const int McpDisplaySuffixLength = 4;
    public const int McpTokenHashLength = 64;
    public const int McpToolNameLength = 64;
    public const int MicrosoftClientIdLength = 100;
    public const int SetupPlaybookKeyLength = 64;
    public const int SetupErrorLength = 128;
}