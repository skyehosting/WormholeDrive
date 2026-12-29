using WormholeDrive.Rules;
using Xunit;

public class OldLogsTests
{
    private static readonly DateTime Now = new(2027, 2, 1, 12, 0, 0);

    private static OldLogs.Entry Log(int daysAgo, long size = 100, int process = 7) => new($"WormholeDrive_{Now.AddDays(-daysAgo):yyyyMMdd_HHmmss}_{process}.log", size, Now.AddDays(-daysAgo));

    [Fact]
    public void Logs_older_than_a_month_go_and_younger_ones_stay()
    {
        OldLogs.Entry[] files = [.. Enumerable.Range(0, 60).Select(d => Log(d))];
        Assert.Equal(files.Where(f => Now - f.Written > TimeSpan.FromDays(30)).Select(f => f.Name).Order(), OldLogs.Of(files, Now).Order());
    }

    [Fact]
    public void The_newest_ten_with_something_in_them_stay_however_old()
    {
        OldLogs.Entry[] files = [.. Enumerable.Range(100, 14).Select(d => Log(d)), .. Enumerable.Range(1, 20).Select(d => Log(d, size: 0, process: 8))];
        IReadOnlyList<string> go = OldLogs.Of(files, Now);
        Assert.All(files.Where(f => f.Size > 0).Take(10), f => Assert.DoesNotContain(f.Name, go));
        Assert.All(files.Where(f => f.Size > 0).Skip(10), f => Assert.Contains(f.Name, go));
    }

    [Fact]
    public void Empty_ones_go_after_a_day()
    {
        Assert.Empty(OldLogs.Of([Log(1, size: 0)], Now.AddMinutes(-1)));
        Assert.Single(OldLogs.Of([Log(1, size: 0)], Now.AddMinutes(1)));
    }

    [Theory]
    [InlineData("config.json")]
    [InlineData("effects.json.before-0.9.7.bak")]
    [InlineData("trips.json")]
    [InlineData("benchmark.txt")]
    [InlineData("WormholeDrive_mine.log")]
    [InlineData("WormholeDrive_20260101_101010_5.log.txt")]
    [InlineData("my WormholeDrive_20260101_101010_5.log")]
    [InlineData("OtherPlugin_20260101_101010_5.log")]
    public void Nothing_else_in_the_folder_is_ever_touched(string name) =>
        Assert.Empty(OldLogs.Of([new(name, 0, Now.AddYears(-1)), .. Enumerable.Range(0, 12).Select(d => Log(d))], Now));

    [Fact]
    public void One_that_is_open_stays_on_the_disk()
    {
        string folder = Directory.CreateTempSubdirectory("wormhole-logs").FullName;
        try
        {
            string Put(int days, string text, int process)
            {
                string file = Path.Combine(folder, Log(days, process: process).Name);
                File.WriteAllText(file, text);
                File.SetLastWriteTime(file, Now.AddDays(-days));
                return file;
            }
            string open = Put(50, "", 1), gone = Put(51, "", 2), settings = Path.Combine(folder, "config.json");
            File.WriteAllText(settings, "{}");
            File.SetLastWriteTime(settings, Now.AddDays(-90));
            using (new FileStream(open, FileMode.Open, FileAccess.Write, FileShare.Read)) // (as the log's own writer has it)
                Assert.Equal(1, OldLogs.Clear(folder, Now));
            Assert.True(File.Exists(open));
            Assert.False(File.Exists(gone));
            Assert.True(File.Exists(settings));
            Assert.Equal(1, OldLogs.Clear(folder, Now));
            Assert.False(File.Exists(open));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
