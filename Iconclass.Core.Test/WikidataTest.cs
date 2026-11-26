using Iconclass.Core;
using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Core.Test;

public sealed class WikidataTest
{
    [Theory]
    [InlineData("wd:Q42", "Q42")]
    [InlineData("WD:q676555", "Q676555")]
    [InlineData(" wd : Q1 ", "Q1")]
    [InlineData("FRANCIS", null)]
    [InlineData("wd:Q", null)]
    [InlineData("wd:P31", null)]
    [InlineData(null, null)]
    public void GetWikidataId_Ok(string? value, string? expected)
    {
        Assert.Equal(expected, IcoNotationSyntax.GetWikidataId(value));
    }

    private sealed class FakeHandler(string json,
        HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public Uri? LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(json, Encoding.UTF8,
                    "application/json")
            });
        }
    }

    private const string JSON = """
        {"entities":{"Q676555":{"id":"Q676555","labels":{
          "it":{"language":"it","value":"Francesco d'Assisi"},
          "en":{"language":"en","value":"Francis of Assisi"}}}}}
        """;

    [Fact]
    public async Task GetLabelAsync_Language_LabelAndCached()
    {
        FakeHandler handler = new(JSON);
        using HttpClient client = new(handler);
        using WikidataLabelProvider provider = new(client);

        string? label = await provider.GetLabelAsync("Q676555", "it", "en",
            TestContext.Current.CancellationToken);
        Assert.Equal("Francesco d'Assisi", label);
        Assert.Contains("ids=Q676555", handler.LastUri!.Query);
        Assert.Contains("languages=it%7Cen", handler.LastUri!.Query);

        // cached: no second request
        await provider.GetLabelAsync("Q676555", "it", "en",
            TestContext.Current.CancellationToken);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task GetLabelAsync_MissingLanguage_Fallback()
    {
        using HttpClient client = new(new FakeHandler(JSON));
        using WikidataLabelProvider provider = new(client);

        Assert.Equal("Francis of Assisi",
            await provider.GetLabelAsync("Q676555", "de", "en",
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetLabelAsync_Error_Null()
    {
        using HttpClient client = new(new FakeHandler("oops",
            HttpStatusCode.InternalServerError));
        using WikidataLabelProvider provider = new(client);

        Assert.Null(await provider.GetLabelAsync("Q1", "en", null,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetLabelAsync_InvalidJson_Null()
    {
        using HttpClient client = new(new FakeHandler("{not json"));
        using WikidataLabelProvider provider = new(client);

        Assert.Null(await provider.GetLabelAsync("Q1", "en", null,
            TestContext.Current.CancellationToken));
    }
}
