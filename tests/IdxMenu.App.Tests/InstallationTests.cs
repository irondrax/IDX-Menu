using System.Diagnostics;
using IdxMenu.Platform.Session;

namespace IdxMenu.App.Tests;

public class InstallationTests
{
    [Fact]
    public void AProgramIsAskedToEndAndEnds()
    {
        // A window of its own process, as the running shell has one.
        using var process = Process.Start(new ProcessStartInfo("powershell.exe",
            "-NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; $f = New-Object Windows.Forms.Form; " +
            "$f.ShowInTaskbar = $false; $f.StartPosition = 'Manual'; $f.Left = -32000; $f.Add_Shown({ [Console]::WriteLine('ready') }); " +
            "[Windows.Forms.Application]::Run($f)\"")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        try
        {
            Assert.Equal("ready", process.StandardOutput.ReadLine());
            Assert.True(Installation.Close(process, TimeSpan.FromSeconds(15)));
            Assert.True(process.HasExited);
        }
        finally
        {
            if (!process.HasExited) process.Kill();
        }
    }

    [Fact]
    public void NothingRunningCountsAsClosed() =>
        Assert.True(Installation.CloseOthers("shimsho-no-such-program", TimeSpan.FromSeconds(1)));

    [Theory]
    [InlineData(@"C:\Programs\Shimsho Shell", @"c:\programs\shimsho shell\", true)]
    [InlineData(@"C:\Programs\Shimsho Shell", @"C:\Downloads\IDX-Menu\", false)]
    public void TheInstalledFolderIsRecognized(string installed, string running, bool same) =>
        Assert.Equal(same, Installation.IsSameDirectory(installed, running));
}
