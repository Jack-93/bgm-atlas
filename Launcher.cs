using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("BGM Atlas")]
[assembly: AssemblyDescription("도깨비의 세계 사운드팀 전용 프로그램")]
[assembly: AssemblyVersion("1.0.0.0")]

internal static class Launcher
{
    [STAThread]
    private static int Main()
    {
        try
        {
            string edge = FindEdge();
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DokkaebiSound", "BGMAtlas");
            Directory.CreateDirectory(folder);
            string page = Path.Combine(folder, "atlas.html");
            using (Mutex gate = new Mutex(false, @"Local\DokkaebiSoundAtlasInstall"))
            {
                try { gate.WaitOne(); } catch (AbandonedMutexException) { }
                try
                {
                    string temp = Path.Combine(folder, Guid.NewGuid() + ".tmp");
                    try
                    {
                        using (Stream source = typeof(Launcher).Assembly.GetManifestResourceStream("atlas.html"))
                        using (FileStream output = File.Create(temp)) source.CopyTo(output);
                        if (File.Exists(page)) File.Replace(temp, page, null);
                        else File.Move(temp, page);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                finally { gate.ReleaseMutex(); }
            }
            string arguments = "--user-data-dir=\"" + Path.Combine(folder, "Profile") + "\" --no-first-run --app=\"" + new Uri(page).AbsoluteUri + "\"";
            Process.Start(new ProcessStartInfo(edge, arguments) { UseShellExecute = false });
            return 0;
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "BGM Atlas", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static string FindEdge()
    {
        foreach (var root in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData })
        {
            string path = Path.Combine(Environment.GetFolderPath(root), @"Microsoft\Edge\Application\msedge.exe");
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("Microsoft Edge를 설치한 뒤 다시 실행해 주세요.");
    }
}
