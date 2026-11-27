// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Fixed values of a note made without AI (design section 2.4): importance by kind of message, the undetermined language code (the
/// message language was not looked at), and the primary language subtags that select the German, French and Italian texts.
/// </summary>
public static class NotifyOnlyDefaults
{
    public const int AddressedImportance = 4;
    public const int ConversationImportance = 3;
    public const string UndeterminedLanguage = "und";
    public const string GermanLanguage = "de";
    public const string FrenchLanguage = "fr";
    public const string ItalianLanguage = "it";
    public const char LanguageSubtagSeparator = '-';
}
