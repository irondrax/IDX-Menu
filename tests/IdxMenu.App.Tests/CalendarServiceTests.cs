using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Windows.Threading;
using IdxMenu.App.Services;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    private static CalendarService NoCalendar() =>
        new(Dispatcher.CurrentDispatcher, Path.Combine(Path.GetTempPath(), "idx-none"), Path.Combine(Path.GetTempPath(), "idx-none"), () => -1);
}

public sealed class CalendarServiceTests : IDisposable
{
    private const string Address = "https://calendar.example.com/private-geheim/basic.ics";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "idx-calendar-" + Guid.NewGuid().ToString("N"));

    private sealed class Web : HttpMessageHandler
    {
        public HttpStatusCode Status = HttpStatusCode.OK;
        public string Text = string.Empty;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(Status) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(Text)) });
    }

    private CalendarService Service(Web web) => new(Dispatcher.CurrentDispatcher, _directory, _directory, () => -1, web);

    [Fact]
    public async Task ConnectedCalendar_IsStoredEncrypted_AndForgottenWhenRemoved()
    {
        var day = DateTime.Today;
        var web = new Web { Text = $"BEGIN:VCALENDAR\r\nX-WR-CALNAME:Privat\r\nBEGIN:VEVENT\r\nUID:1\r\nSUMMARY:Zahnarzt\r\nDTSTART;VALUE=DATE:{day:yyyyMMdd}\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n" };
        using (var service = Service(web))
        {
            Assert.Equal(CalendarProblem.Address, await service.ConnectAsync("hallo"));
            Assert.Equal(CalendarProblem.None, await service.ConnectAsync(Address));
            Assert.Equal(CalendarProblem.Known, await service.ConnectAsync(Address));
            Assert.Equal("Zahnarzt", Assert.Single(service.Between(day, day.AddDays(1))).Title);
            Assert.NotNull(service.Sources[0].Color);
            service.SetColor(service.Sources[0].Id, "unsinn");
            service.SetColor(service.Sources[0].Id, "#123456");
        }
        var files = Directory.GetFiles(_directory);
        Assert.Equal(2, files.Length);
        foreach (var file in files)
        {
            var text = Encoding.UTF8.GetString(File.ReadAllBytes(file));
            Assert.DoesNotContain("geheim", text);
            Assert.DoesNotContain("Zahnarzt", text);
        }

        // After a restart without internet the appointments are still there.
        web.Status = HttpStatusCode.ServiceUnavailable;
        using (var service = Service(web))
        {
            await service.StartAsync();
            Assert.Equal("Privat", Assert.Single(service.Sources).Name);
            Assert.Equal("#123456", Assert.Single(service.Between(day, day.AddDays(1))).Color);
            Assert.True(service.AnyFailed);
            Assert.Single(service.Between(day, day.AddDays(1)));
            service.Disconnect(service.Sources[0]);
            Assert.False(service.IsConnected);
            Assert.Empty(service.Between(day, day.AddDays(1)));
        }
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "", CalendarProblem.Refused)]
    [InlineData(HttpStatusCode.BadGateway, "", CalendarProblem.Offline)]
    [InlineData(HttpStatusCode.OK, "<html></html>", CalendarProblem.NoCalendar)]
    public async Task WrongAddress_IsExplained_AndNotStored(HttpStatusCode status, string text, CalendarProblem expected)
    {
        using var service = Service(new Web { Status = status, Text = text });
        Assert.Equal(expected, await service.ConnectAsync(Address));
        Assert.False(service.IsConnected);
        Assert.False(Directory.Exists(_directory));
        Assert.True(Core.Localization.Loc.Exists("Cal_Result_" + expected));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
