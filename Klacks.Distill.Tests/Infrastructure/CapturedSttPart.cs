// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// One part of the multipart body the fake speech service received.
/// </summary>
/// <param name="Name">The form field name, without quotes</param>
/// <param name="FileName">The file name of the part; null for a plain field</param>
/// <param name="ContentType">The content type of the part; null when it named none</param>
/// <param name="Bytes">The bytes of the part</param>
internal sealed record CapturedSttPart(string Name, string? FileName, string? ContentType, byte[] Bytes);
