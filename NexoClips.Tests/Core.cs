using Xunit;
using System;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using System.Windows.Input;
namespace NexoClips.Tests;

public class Core
{
    [Fact]
    public void AppearanceAndOverlayMigrateOldPreferences()
    {
        var cfg = System.Text.Json.JsonSerializer.Deserialize<Config>("{}")!;
        Assert.True(cfg.HoverPreview && cfg.OverlayEnabled);
        Assert.Equal("Ctrl + Shift + O", cfg.OverlayKey);
        Assert.Equal("Graphite", Appearance.Theme(cfg));
        cfg.Accent = "missing";
        cfg.Theme = "missing";
        Assert.Equal("#F3B449", Appearance.Accent(cfg));
        Assert.Equal("Graphite", Appearance.Theme(cfg));
        cfg.HoverPreview = cfg.OverlayEnabled = false;
        var roundTrip = System.Text.Json.JsonSerializer.Deserialize<Config>(System.Text.Json.JsonSerializer.Serialize(cfg))!;
        Assert.False(roundTrip.HoverPreview || roundTrip.OverlayEnabled);
    }

    [Fact]
    public void CachedDurationsFollowFileChanges()
    {
        string path = Path.GetTempFileName();
        try
        {
            var cache = new LibraryService();
            cache.RememberDuration(new FileInfo(path), "00:00:16");
            Assert.Equal("00:00:16", cache.Duration(new FileInfo(path)));
            File.AppendAllText(path, "changed");
            Assert.Null(cache.Duration(new FileInfo(path)));
            cache.RememberDuration(new FileInfo(path), "00:00:18");
            cache.Forget(new FileInfo(path));
            Assert.Null(cache.Duration(new FileInfo(path)));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task SegmentsPreserveBoundariesAndSavedPrefix()
    {
        var bytes = new byte[VideoSegment.BlockSize * 3 + 79];
        new System.Random(32).NextBytes(bytes);
        var segment = new VideoSegment();
        segment.Write(bytes.AsSpan(0, 32768));
        segment.Write(bytes.AsSpan(32768, VideoSegment.BlockSize));
        var captured = segment.Freeze(segment.Length - 19, 10);
        segment.Write(bytes.AsSpan(segment.Length));
        using var stream = new MemoryStream();
        await captured.WriteTo(stream);
        Assert.Equal(bytes[..captured.Size], stream.ToArray());
        Assert.Equal(bytes, segment.ToArray());
        Assert.InRange(segment.Capacity - segment.Length, 0, VideoSegment.BlockSize - 1);
        segment.Reset(10);
        segment.Write(bytes.AsSpan(0, 188));
        Assert.Equal(bytes[..188], segment.ToArray());
        segment.Reset(11);
        Assert.Equal(VideoSegment.BlockSize, segment.Capacity);
    }

    [Fact]
    public void SeekUsesNewestTargetAndRejectsStaleTimes()
    {
        var timeline = new PlaybackTimeline();
        Assert.Equal(0, timeline.Request(-5000, 60000));
        Assert.Equal(59999, timeline.Request(60000, 60000));
        timeline.MarkIssued(100);
        timeline.Request(15000, 60000);
        Assert.False(timeline.Settled(15000, 4000));
        timeline.MarkIssued(4100);
        Assert.False(timeline.Settled(59990, 4750));
        Assert.True(timeline.Settled(15100, 4850));
        Assert.Null(timeline.Pending);
        timeline.Request(12000, 60000);
        timeline.MarkIssued(5000);
        Assert.True(timeline.Settled(20000, 6900));
        Assert.Equal(0, PlaybackTimeline.Position(-10, 200, 20));
        Assert.Equal(500, PlaybackTimeline.Position(100, 200, 20));
        Assert.Equal(1000, PlaybackTimeline.Position(250, 200, 20));
    }
    [Fact]
    public void PreviewDefaultsOnAndRemembersOptOut()
    {
        Assert.True(System.Text.Json.JsonSerializer.Deserialize<Config>("{}")!.ShowPreview);
        var saved = System.Text.Json.JsonSerializer.Serialize(new Config { ShowPreview = false });
        Assert.False(System.Text.Json.JsonSerializer.Deserialize<Config>(saved)!.ShowPreview);
    }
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
    public void ReportFieldsAndVersionCompatibility()
    {
        Assert.Null(Updates.Newer("v1.3.6"));
        Assert.Null(Updates.Newer("v1.3.6.1"));
        Assert.Null(Updates.Newer("v1.5.2"));
        Assert.NotNull(Updates.Newer("v9.0.0.1"));
        Assert.Null(Updates.Newer("v1.5.3"));
        Assert.Null(Updates.Newer("v1.5.4"));
        Assert.Null(Updates.Newer("v1.5.5"));
        Assert.Null(Updates.Newer("v1.6.0"));
        Assert.Null(Updates.Newer("v1.6.1"));
        Assert.Equal("1.6.2", Updates.Current.ToString());
        using var doc = System.Text.Json.JsonDocument.Parse(BugReports.Payload("  demo ", "  Something broke  "));
        var root = doc.RootElement;
        Assert.Equal(3, root.EnumerateObject().Count());
        Assert.Equal("demo", root.GetProperty("user").GetString());
        Assert.Equal("Something broke", root.GetProperty("message").GetString());
        Assert.Equal(Updates.Current.ToString(), root.GetProperty("version").GetString());
        Assert.Throws<System.ArgumentException>(() => BugReports.Payload("", "   "));
        Assert.Throws<System.ArgumentException>(() => BugReports.Payload("", new string('x', 1801)));
    }
    [Fact]
    public void SpeedSectionsAndSpaceReserve()
    {
        var plan = SpeedSection.Plan(100, 2150, [new(100,550,50), new(1100,1800,200)]);
        Assert.Equal(new[] { 50,100,200,100 }, plan.Select(s => s.Percent));
        Assert.Equal(2150d, plan.Sum(s => s.Duration));
        Assert.Equal(1625, SpeedSection.Retimed(1450, plan));
        Assert.Throws<ArgumentException>(() => SpeedSection.Plan(0,1000,[new(0,500,50),new(400,800,200)]));
        Assert.True(MediaSpace.Fits(MediaSpace.Margin + 10, 10));
        Assert.False(MediaSpace.Fits(MediaSpace.Margin + 9, 10));
        Assert.False(MediaSpace.Fits(MediaSpace.Margin + 9, long.MaxValue));
    }
    [Fact]
    public void PhotoAndAudio()
    {
        Assert.Throws<System.ArgumentException>(() => BugReports.Payload("", "example", new byte[1572865]));
        Assert.Throws<System.ArgumentException>(() => BugReports.Payload("", "example", []));
        var mix = DeliveryCopy.Mix(0, 150);
        Assert.Contains("[0:a:0]volume=0/100", mix[1]);
        Assert.Contains("[0:a:1]volume=150/100", mix[1]);
        Assert.Equal("[out]", mix.Last());
    }
    [Fact]
    public void StructuredReport()
    {
        Assert.Empty(BugReports.Compose("Audio", "  ", "", "Steps"));
        Assert.Equal("[Audio]\nNo sound\n\nSteps\nOpen a clip",
            BugReports.Compose("Audio", " No sound ", " Open a clip ", "Steps"));
        Assert.Throws<System.ArgumentException>(() => BugReports.Payload("", "https://ptb.discord.com/api/webhooks/example"));
        Assert.Throws<System.ArgumentException>(() => BugReports.Payload("discordapp.com/api/v10/webhooks/example", "test"));
        Assert.False(BugReports.HasWebhook("My Discord webhook failed"));
        var full = BugReports.Compose("HUD", new string('a', 1794), "", "Steps");
        Assert.Equal(1800, full.Length);
        Assert.NotEmpty(BugReports.Payload("", full));
        Assert.Throws<System.ArgumentException>(() => BugReports.Payload("", full + "b"));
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
    public void RecordingMarkersFollowEditsButNotReplacedMedia()
    {
        var original = Config.Root;
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            Config.Root = dir.FullName;
            var path = Path.Combine(dir.FullName, "Recording - test.mkv");
            File.WriteAllText(path, "test");
            var video = new FileInfo(path);
            LibraryService.StoreMarkers(video, [2100, 500, -10, 500]);
            LibraryService.SetFavorites([video], true);
            var renamed = new FileInfo(LibraryService.RenameMedia(video, "Ace"));
            LibraryService.SetFavorites([renamed], false);
            Config.Root = Path.Combine(dir.FullName, "other");
            Assert.Empty(LibraryService.Markers(renamed));
            Config.Root = dir.FullName;
            Assert.Equal(new long[] { 500, 2100 }, LibraryService.Markers(renamed));
            File.AppendAllText(renamed.FullName, "changed");
            Assert.Empty(LibraryService.Markers(new FileInfo(renamed.FullName)));
            MainWindow.DeleteLocal(renamed.FullName);
            Assert.DoesNotContain("Ace.mkv", File.ReadAllText(Path.Combine(Config.Root, "media-kinds.json")));
        }
        finally { Config.Root = original; dir.Delete(true); }
    }

    [Fact]
    public void ScreenshotAndMarkerDefaultsAreBackwardCompatible()
    {
        var config = System.Text.Json.JsonSerializer.Deserialize<Config>("{}")!;
        Assert.True(config.CopyScreenshots);
        Assert.Equal("Ctrl + Shift + F10", config.MarkerKey);
        config.MarkerKey = "F11";
        config.CopyScreenshots = false;
        var saved = System.Text.Json.JsonSerializer.Deserialize<Config>(System.Text.Json.JsonSerializer.Serialize(config))!;
        Assert.Equal("F11", saved.MarkerKey);
        Assert.False(saved.CopyScreenshots);
    }

    [Fact]
    public void RenameKeepsFileAndCategory()
    {
        var original = Config.Root;
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            Config.Root = dir.FullName;
            foreach (var (oldName, input, expected, category) in new[]
            {
                ("Recording - game.mp4", "Final 1.mp4", "Final 1.mp4", "Grabaciones"),
                ("Grabación - 2.mkv", "Récord", "Récord.mkv", "Grabaciones"),
                ("general.mp4", "Recording - highlights", "Recording - highlights.mp4", "Clips"),
                ("Photo.png", "Partida 1", "Partida 1.png", "Fotos")
            })
            {
                var source = Path.Combine(dir.FullName, oldName);
                File.WriteAllText(source, "original");
                LibraryService.SetFavorites([new FileInfo(source)], true);
                var target = LibraryService.RenameMedia(new FileInfo(source), input);
                Assert.False(File.Exists(source));
                Assert.Equal(expected, Path.GetFileName(target));
                Assert.Equal("original", File.ReadAllText(target));
                Config.Root = Path.Combine(dir.FullName, "other");
                LibraryService.Category(new FileInfo("other.mp4"));
                Config.Root = dir.FullName;
                Assert.True(LibraryService.Favorite(new FileInfo(target)));
                LibraryService.SetFavorites([new FileInfo(target)], false);
                Assert.False(LibraryService.Favorite(new FileInfo(target)));
                Assert.Equal(category, LibraryService.Category(new FileInfo(target)));
                Assert.Contains(LibraryService.Files(dir.FullName, category), f => f.FullName == target);
            }
            var video = new FileInfo(Path.Combine(dir.FullName, "Final 1.mp4"));
            Assert.Throws<IOException>(() => LibraryService.RenameMedia(video, "Recording - highlights"));
            foreach (string name in new[] { "", " ", "../escape", @"..\escape", "CON", "NUL.txt", "end.", "x.tmp.y", "A:B", "a?b" })
                Assert.Throws<System.ArgumentException>(() => LibraryService.RenameMedia(video, name));
            Assert.Equal("original", File.ReadAllText(video.FullName));
            var renamed = LibraryService.RenameMedia(video, "Final 2");
            Assert.Equal("Grabaciones", LibraryService.Category(new FileInfo(renamed)));
        }
        finally { Config.Root = original; dir.Delete(true); }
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
