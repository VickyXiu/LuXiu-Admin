using LuXiu.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

public class FoundationTests
{
    [Fact]
    public void CronIncludesSecondsSupportsDstAndRejectsMalformedSchedules()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var start = new DateTime(2026, 3, 8, 6, 59, 59, DateTimeKind.Utc);
        Assert.Equal(start.AddSeconds(5), TaskSchedule.Next("5000ms", start, zone));
        var regular = start.AddDays(-1);
        Assert.Equal(regular.AddSeconds(16), TaskSchedule.Next("15 * * * * *", regular, zone));
        // Quartz 跳过不存在的本地 02:30，下一触发点为次日 02:30 EDT。
        Assert.Equal(new DateTime(2026, 3, 9, 6, 30, 0, DateTimeKind.Utc), TaskSchedule.Next("0 30 2 * * *", start, zone));
        var fall = new DateTime(2026, 11, 1, 5, 30, 0, DateTimeKind.Utc);
        Assert.Equal(fall.AddHours(25), TaskSchedule.Next("0 30 1 * * *", fall, zone));
        foreach (var invalid in new[] { "0ms", "61 * * * * *", "* * * * *", "0 0 0 31 2 *", "@daily" })
            Assert.Equal(ErrorCodes.TaskScheduleInvalid,
                Assert.Throws<Fault>(() => TaskSchedule.Next(invalid, start, zone)).Code);
    }

    [Fact]
    public void CsvUsesBomQuotesAndGuardsFormulasAndLimits()
    {
        var csv = Workbooks.Export("csv", "test", ["列"],
            [["a,b\"c\r\nd"], ["=1"], ["+2"], ["-3"], ["@x"], ["  =4"], ["\t5"]]);
        Assert.True(csv.FileContents.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        var text = Encoding.UTF8.GetString(csv.FileContents);
        Assert.Contains("\"a,b\"\"c\r\nd\"", text);
        foreach (var value in new[] { "=1", "+2", "-3", "@x", "  =4", "\t5" })
            Assert.Contains("\"'" + value + "\"", text);
        Assert.Equal(ErrorCodes.ExportLimit, Assert.Throws<Fault>(() => Workbooks.Export("csv", "test",
            ["列"], Enumerable.Repeat<object?[]>([1], 10001))).Code);
    }

    [Fact]
    public void OfflineIpDatabaseAndPrivateAddressClassification()
    {
        using var parser = new ClientMetadataParser();
        foreach (var address in new[] { "::1", "127.0.0.1", "192.168.0.1", "::ffff:10.1.2.3", "172.31.0.1", "fd01::1" })
        {
            var local = parser.Parse(null, IPAddress.Parse(address));
            Assert.Equal(address, local.Ip);
            Assert.True(local.IsIntranet);
            Assert.Equal("内网", local.IpRegion);
        }
        foreach (var address in new[] { null, IPAddress.Any, IPAddress.IPv6Any })
        {
            var unknown = parser.Parse(null, address);
            Assert.Null(unknown.Ip);
            Assert.Null(unknown.IpRegion);
            Assert.Null(unknown.IsIntranet);
        }
        foreach (var address in new[] { "8.8.8.8", "2001:4860:4860::8888" })
        {
            var external = parser.Parse(new string('a', 513), IPAddress.Parse(address));
            Assert.Equal(address, external.Ip);
            Assert.False(external.IsIntranet);
            Assert.False(string.IsNullOrEmpty(external.IpRegion));
            Assert.Null(external.Browser);
        }
    }

    [Theory]
    [InlineData("Testing", false)]
    [InlineData("Production", true)]
    public async Task StructuredLogIsIsolatedAndRollsBySize(string environment, bool files)
    {
        var directory = Directory.CreateTempSubdirectory("luxiu-log-");
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
                { EnvironmentName = environment, ContentRootPath = AppContext.BaseDirectory });
            builder.Configuration["Storage:Directory"] = directory.FullName;
            builder.Configuration["Serilog:FileSizeLimit"] = "1";
            builder.AddStructuredLogging();
            await using (var app = builder.Build())
            {
                app.Logger.LogInformation("First {Step}", 1);
                app.Logger.LogInformation("Second {Step}", 2);
            }
            var logs = directory.GetFiles("host-*.json", SearchOption.AllDirectories);
            if (!files) { Assert.Empty(logs); return; }
            Assert.True(logs.Length >= 2);
            Assert.Contains(logs.SelectMany(x => File.ReadLines(x.FullName)), line =>
                JsonSerializer.Deserialize<JsonElement>(line).TryGetProperty("Step", out var value) && value.GetInt32() == 2);
        }
        finally { directory.Delete(true); }
    }
}

public partial class ApiTests
{
    [Fact]
    public async Task ClientMetadataIsRecordedForSessionAndLoginAudit()
    {
        api.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/124.0.0.0 Safari/537.36");
        await Login();
        var session = (await Call("ops/online-users"))["items"]!.AsArray().Single(s => s!["isCurrent"]!.GetValue<bool>())!;
        var login = (await Call("audit/logs?action=LOGIN&logType=LOGIN"))["items"]![0]!;
        foreach (var item in new[] { session, login })
        {
            Assert.StartsWith("Chrome 124", item["browser"]!.ToString());
            Assert.StartsWith("Windows", item["operatingSystem"]!.ToString());
            Assert.DoesNotContain("Mozilla", item.ToJsonString());
        }
        Assert.False(Directory.Exists(Path.Combine(host.Root, "logs")));
    }

    [Fact]
    public async Task RichNoticeOnlyAllowsAbsoluteSafeLinks()
    {
        await NewOwner();
        await OverridePolicy("notice.content_format", "HTML");
        const string content = """
            <div><a href="https://example.org/a" onclick="bad()">link</a><a href="mailto:a@example.org">mail</a><a href="/path">local</a><a href="jav&#x61;script:bad()">unsafe</a><script>bad()</script><svg><a href="https://example.org">svg</a></svg></div>
            """;
        var result = await Call("notices", new { noticeType = "ADMIN", priority = "NORMAL", title = "links",
            content, audienceType = "ALL" }, 201);
        Assert.Equal("""
            <a href="https://example.org/a" rel="noopener noreferrer" target="_blank">link</a><a href="mailto:a@example.org" rel="noopener noreferrer" target="_blank">mail</a><a>local</a><a>unsafe</a>
            """, result["content"]!.ToString());
    }
}
