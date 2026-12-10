// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The files of the setup code at rest: the code file and the temporary file the gate writes it through. Deleting removes both, so no
/// copy of the code is left after the setup or a reset.
/// </summary>
public static class SetupCodeFile
{
    /// <summary>Deletes the code file and its temporary file; never throws. True when neither exists afterwards.</summary>
    /// <param name="codeFile">The setup code file</param>
    public static bool TryDelete(string codeFile)
    {
        var files = new[] { codeFile, codeFile + SetupCodeRules.TemporaryFileSuffix };
        try
        {
            foreach (var file in files)
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return !files.Any(File.Exists);
    }
}
