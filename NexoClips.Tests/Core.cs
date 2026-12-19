using Xunit;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using System.Windows.Input;
namespace NexoClips.Tests;

public class Core
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("General bug fixes", false)]
    [InlineData("<!-- nexo-required:v8.0.0 -->", false)]
    [InlineData("Example <!-- nexo-required:v9.0.0 -->", false)]
    [InlineData("Notes\r\n<!-- nexo-required:v9.0.0 -->\r\n", true)]
    public void UpdatePolicy(string body, bool required)
    {
        var json = System.Text.Json.JsonSerializer.SerializeToElement(new { draft = false, prerelease = false, tag_name = "v9.0.0", body });
        Assert.Equal(required, Updates.ParseRelease(json)!.Required);
    }
    sealed class Meter : System.IProgress<(long bytes, long total)>
    {
        public long Received;
        public void Report((long bytes, long total) size)
        {
            Assert.InRange(size.bytes, Received, size.total);
            Received = size.bytes;
        }
    }
    [Fact]
    public async Task ProgressAndIncompleteDownload()
    {
        var meter = new Meter();
        var input = new MemoryStream(new byte[500000]);
        var output = new MemoryStream();
        await Updates.CopyDownload(input, output, input.Length, meter, default);
        Assert.Equal(input.Length, meter.Received);
        Assert.Equal(input.Length, output.Length);
        input.Position = 0;
        await Assert.ThrowsAsync<EndOfStreamException>(() => Updates.CopyDownload(input, output, input.Length + 1, new Meter(), default));
        await Assert.ThrowsAnyAsync<System.OperationCanceledException>(() => Updates.CopyDownload(input, output, 1, new Meter(), new System.Threading.CancellationToken(true)));
    }
    [Fact]
    public void UpdatesCheck()
    {
        Assert.Null(Updates.Newer("v1.0.0"));
        Assert.Null(Updates.Newer("v"+Updates.Current));
        Assert.Null(Updates.Newer("v9.0.0-beta"));
        Assert.NotNull(Updates.Newer("v9.0.0"));
        using var key=System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var pk=key.ExportSubjectPublicKeyInfo();
        var sig=key.SignData(System.Text.Encoding.ASCII.GetBytes("9.0.0:ABC"),System.Security.Cryptography.HashAlgorithmName.SHA256);
        Assert.True(Updates.Valid("9.0.0","ABC",sig,pk));
        Assert.False(Updates.Valid("9.0.0","XYZ",sig,pk));
        Assert.False(Updates.Valid("9.0.1","ABC",sig,pk));
        Assert.Empty(new Config().Webhook);
    }
    [Fact]
    public void LanguageAndLibraryCompatibility()
    {
        Assert.Equal("en", new Config().Language);
        Assert.Equal("Native", UiLanguage.DisplayOption("Nativa"));
        Assert.Equal("Grabaciones", LibraryService.Category(new FileInfo("Recording - example.mp4")));
        Assert.Equal("Grabaciones", LibraryService.Category(new FileInfo("Grabación - example.mkv")));
    }
    [Fact]
    public void Rate()
    {
        Assert.Equal(2040, DeliveryCopy.Rate(9000000, 30));
        Assert.Equal(720, DeliveryCopy.Ladder(3600, true).First().h);
    }
    [Fact]
    public void Packet()
    {
        var bytes = new byte[188];
        Assert.Throws<InvalidDataException>(() => Recorder.PacketPid(bytes, 0));
        bytes[0] = 71;
        bytes[1] = 65;
        Assert.Equal(256, Recorder.PacketPid(bytes, 0));
    }
    [Fact]
    public void Shortcut()
    {
        Assert.Equal("Ctrl + 9", HotkeyService.Shortcut("Ctrl + D9"));
    }
    [Fact]
    public void Chord()
    {
        Assert.Equal("Ctrl + Alt + K", HotkeyService.ApplyChord(75, ModifierKeys.Control | ModifierKeys.Alt));
    }
    [Fact]
    public void Migration()
    {
        var original = Config.Root;
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            Config.Root = dir.FullName;
            var file = Path.Combine(Config.Root, "config.json");
            File.WriteAllText(file, """{"Modifier":"Alt","SaveKey":"F8","ToggleKey":"F9","Profiles":[{"Seconds":45}]}""");
            var c = Config.Read();
            Assert.Equal("Alt + F8", c.SaveKey);
            Assert.Equal(45, c.Profiles[0].Seconds);
            File.WriteAllText(file, "{");
            Config.Read();
            Assert.Single(dir.GetFiles("*.bak-*"));
        }
        finally { Config.Root = original; dir.Delete(true); }
    }
}