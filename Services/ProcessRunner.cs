// Copyright (c) 2026 Sudeshc. Licensed under the MIT License.
// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Text;

namespace VoltTune.Services;

public static class ProcessRunner
{
    public static (int ExitCode, string Output, string Error) Run(string fileName, string arguments, int timeoutMs = 30000)
    {
        try
        {
            using var proc = new Process();
            proc.StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            var outSb = new StringBuilder();
            var errSb = new StringBuilder();
            proc.OutputDataReceived += (_, e) => { if (e.Data != null) outSb.AppendLine(e.Data); };
            proc.ErrorDataReceived += (_, e) => { if (e.Data != null) errSb.AppendLine(e.Data); };

            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            if (!proc.WaitForExit(timeoutMs))
            {
                try { proc.Kill(true); } catch { }
                return (-1, outSb.ToString(), "Command timed out.");
            }

            proc.WaitForExit();
            return (proc.ExitCode, outSb.ToString().Trim(), errSb.ToString().Trim());
        }
        catch (Exception ex)
        {
            return (-1, "", ex.Message);
        }
    }

    public static (int ExitCode, string Output, string Error) RunPowerShell(string script, int timeoutMs = 60000)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        return Run("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}", timeoutMs);
    }
}
