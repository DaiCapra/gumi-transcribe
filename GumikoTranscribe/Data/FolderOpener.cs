using System.Diagnostics;
using System.IO;

namespace GumikoTranscribe.Data;

public sealed class FolderOpener : IFolderOpener
{
    public void Open(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
    }
}
