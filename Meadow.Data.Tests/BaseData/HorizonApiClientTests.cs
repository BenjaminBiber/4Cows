using System.Net;
using System.Text;
using Meadow.Data.Services;

namespace Meadow.Data.Tests.BaseData;

/// <summary>
/// Der Abruf bei Meadow.Horizon. Wichtig ist, was NICHT durchgehen darf: ein halber oder
/// unleserlicher Bestand saehe fuer den Planer aus wie abgegangene Tiere.
/// </summary>
public class HorizonApiClientTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Answer(string body, HttpStatusCode code = HttpStatusCode.OK)
        => new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HorizonApiClient Client(Handler handler, string? baseUrl = "http://stall-pc:5760/", string? key = "geheim")
        => new(new HttpClient(handler), new HorizonApiOptions(baseUrl, key));

    [Fact]
    public async Task Reads_animals_with_key_and_maps_every_field()
    {
        // So antwortet Meadow.Horizon wirklich: leere Felder fehlen ganz, unbekannte kommen dazu.
        var handler = new Handler(_ => Answer("""
            {"items":[
              {"animalId":7,"collarNumber":123,"earTag":" DE 1 ","isGone":true,"location":"Stall","group":"A","description":"ruhig","sire":"X"},
              {"animalId":8,"isGone":false},
              {"animalId":9,"collarNumber":99999999999,"isGone":false}],
             "count":3,"hasMore":false}
            """));

        var snapshot = await Client(handler).ReadAsync(CancellationToken.None);

        Assert.Equal("http://stall-pc:5760/api/v1/animals", handler.Request!.RequestUri!.ToString());
        Assert.Equal("geheim", handler.Request.Headers.GetValues("X-Api-Key").Single());
        Assert.Equal(3, snapshot.Animals.Count);
        var first = snapshot.Animals[0];
        Assert.Equal(("7", 123, "DE 1", true, "Stall", "A", "ruhig"),
            (first.AnimalId, first.CollarNumber, first.EarTag, first.IsGone, first.Location, first.Group, first.Description));
        Assert.Equal((0, null), (snapshot.Animals[1].CollarNumber, snapshot.Animals[1].EarTag));
        Assert.Equal(0, snapshot.Animals[2].CollarNumber);
    }

    [Theory]
    [InlineData("""{"items":[{"animalId":7,"isGone":false}],"count":1,"hasMore":true}""")]
    [InlineData("""{"count":0}""")]
    [InlineData("""{"items":[{"animalId":7}],"hasMore":false}""")]
    [InlineData("""{"items":[{"isGone":false}],"hasMore":false}""")]
    [InlineData("<html>Router-Anmeldung</html>")]
    [InlineData("null")]
    public async Task Incomplete_or_foreign_answers_are_refused(string body)
        => await Assert.ThrowsAsync<HorizonSourceException>(
            () => Client(new Handler(_ => Answer(body))).ReadAsync(CancellationToken.None));

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "", "Schlüssel")]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"detail":"Horizon ist aus."}""", "Horizon ist aus.")]
    [InlineData(HttpStatusCode.BadGateway, "<html>", "502")]
    public async Task Errors_name_the_reason(HttpStatusCode code, string body, string expected)
    {
        var error = await Assert.ThrowsAsync<HorizonSourceException>(
            () => Client(new Handler(_ => Answer(body, code))).ReadAsync(CancellationToken.None));

        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public async Task Unreachable_host_and_timeout_are_readable_errors()
    {
        var refused = await Assert.ThrowsAsync<HorizonSourceException>(
            () => Client(new Handler(_ => throw new HttpRequestException("refused"))).ReadAsync(CancellationToken.None));
        var timeout = await Assert.ThrowsAsync<HorizonSourceException>(
            () => Client(new Handler(_ => throw new TaskCanceledException())).ReadAsync(CancellationToken.None));

        Assert.Contains("nicht erreichbar", refused.Message);
        Assert.Contains("rechtzeitig", timeout.Message);
    }

    [Theory]
    [InlineData(null, "geheim")]
    [InlineData("http://stall-pc:5760", "")]
    [InlineData("stall-pc:5760", "geheim")]
    [InlineData("file:///etc", "geheim")]
    public async Task Missing_or_broken_configuration_sends_nothing(string? baseUrl, string? key)
    {
        var handler = new Handler(_ => Answer("{}"));

        await Assert.ThrowsAsync<HorizonSourceException>(
            () => Client(handler, baseUrl, key).ReadAsync(CancellationToken.None));

        Assert.Null(handler.Request);
    }
}
