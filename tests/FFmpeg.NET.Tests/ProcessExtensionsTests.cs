using FFmpeg.NET.Extensions;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace FFmpeg.NET.Tests
{
    public class ProcessExtensionsTests
    {
        private static ProcessStartInfo CreateClosedStdinProcessStartInfo()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"[Console]::In.Close(); Start-Sleep -Seconds 5\"",
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                };
            }

            return new ProcessStartInfo
            {
                FileName = "/bin/sh",
                Arguments = "-c \"exec 0<&-; sleep 5\"",
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
        }

        /// <summary>
        /// Verifies fix for issue #83: cancelling the token while the process's stdin is gone
        /// (process already exited or its stdin closed) must not throw an unhandled IOException
        /// from the cancellation callback that writes "q" to standard input.
        /// </summary>
        [Fact]
        public async Task Cancellation_WhenStandardInputIsClosed_DoesNotThrowIOException()
        {
            using var process = new Process { StartInfo = CreateClosedStdinProcessStartInfo() };
            using var cts = new CancellationTokenSource();

            var task = process.WaitForExitAsync(false, null, cts.Token);

            // Give the child process time to close its standard input so the write fails.
            await Task.Delay(RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? 1500 : 500);

            var cancelException = Record.Exception(() => cts.Cancel());
            Assert.Null(cancelException);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);

            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch
            {
                // Best-effort cleanup.
            }
        }
    }
}
