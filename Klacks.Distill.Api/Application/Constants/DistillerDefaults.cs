// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

public static class DistillerDefaults
{
    public const int MaxAttempts = 2;
    public const int MaxBodyChars = 6000;
    public const int MaxOutputTokens = 700;
    public const double Temperature = 0.1;
    public const int MinImportance = 1;
    public const int MaxImportance = 5;
    public const int MinImportanceOfRequestOrReply = 3;
    public const int MinImportanceOfAddressedChat = 2;
    public const string DeadlineFormat = "yyyy-MM-dd";
    public const string DefaultNoteLanguage = "en";
    public const string NoteLanguagePattern = @"^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,2}\z";
}
