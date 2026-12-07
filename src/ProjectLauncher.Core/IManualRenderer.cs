namespace ProjectLauncher.Core;

public interface IManualRenderer
{
    bool CanOpen(string extension);
    // The caller keeps the seekable source open until the document has been disposed.
    IManualDocument Open(Stream source);
}

public interface IManualDocument : IDisposable
{
    int PageCount { get; }
    PresentationImage? RenderPage(int index, int maxSide);
}
