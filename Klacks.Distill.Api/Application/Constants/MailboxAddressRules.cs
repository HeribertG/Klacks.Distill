// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// A mailbox address without spaces or control characters (it also becomes part of the XOAUTH2 login string).
/// </summary>
public static class MailboxAddressRules
{
    public const string Pattern = @"^[^\s@\p{Cc}]+@[^\s@\p{Cc}]+$";
}
