// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The letters that look like a letter of a pseudonym token prefix (N A M E I L T U R B H V F) but are not folded by the compatibility
/// normalisation: Greek, Cyrillic, Cherokee, the dotted and dotless Turkish i and the small capitals. <see cref="Pairs"/> is a run of
/// two-character pairs, the look-alike first and the Latin letter it stands for second (in the style of the Unicode confusables
/// skeleton, limited to those letters). <see cref="Ignorable"/> are letters that show nothing (Hangul fillers). Both are used only to
/// find a token; the spoken text keeps the original letters.
/// </summary>
public static class SpokenTokenConfusables
{
    public const int PairWidth = 2;

    public const string Pairs =
        "\u0391A\u0392B\u0395E\u0397H\u0399I\u039CM\u039DN\u03A4T\u03B1a\u03B9i\u03BDv\u03C5u"
        + "\u0410A\u0412B\u0415E\u041DH\u0406I\u041CM\u0422T\u0430a\u0435e\u0456i"
        + "\u0130I\u0131I"
        + "\u0299B\u029CH\u026AI\u029FL\u0274N\u0280R\u1D00A\u1D07E\u1D0DM\u1D1BT\u1D1CU\u1D20V\uA730F"
        + "\u13AAA\u13F4B\u13ACE\u13BBH\u13B7M\u13A2T\u13DEL"
        + "\u0578n\u057Du";

    public const string Ignorable = "\u115F\u1160\u3164\uFFA0";
}
