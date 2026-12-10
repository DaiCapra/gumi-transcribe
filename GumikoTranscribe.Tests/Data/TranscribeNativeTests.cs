using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class TranscribeNativeTests
{
    [Fact]
    public void Reports_Version()
    {
        Assert.Equal(TranscribeNative.Version, TranscribeNative.LibraryVersion());
    }

    [Fact]
    public void Abi_Sizes_Match()
    {
        TranscribeNative.CheckAbi();
    }
}
