namespace GumikoTranscribe.Data;

public interface IFolderOpener
{
    /// <summary>Shows the folder in File Explorer, creating it first if it does not exist.</summary>
    void Open(string path);
}
