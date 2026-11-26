using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Core;

/// <summary>
/// Wikidata label provider using the Wikidata API (<c>wbgetentities</c>),
/// with an in-memory cache. Errors (network, timeouts, missing entities)
/// are not thrown: the label is just null, so that callers fall back to
/// the ID. This class is thread-safe and meant to be used as a singleton.
/// </summary>
public sealed class WikidataLabelProvider : IWikidataLabelProvider,
    IDisposable
{
    /// <summary>
    /// The default user agent. Wikimedia requires a descriptive user agent
    /// for automated clients.
    /// </summary>
    public const string DEFAULT_USER_AGENT =
        "IconclassService/1.0 (Iconclass notation parser; .NET HttpClient)";

    private const int MAX_CACHE_SIZE = 10000;

    private readonly HttpClient _client;
    private readonly bool _ownsClient;
    private readonly ConcurrentDictionary<string, string?> _cache = new();

    /// <summary>
    /// The base URI of the Wikidata API.
    /// </summary>
    public Uri ApiUri { get; init; } = new("https://www.wikidata.org/w/api.php");

    /// <summary>
    /// Initializes a new instance of the <see cref="WikidataLabelProvider"/>
    /// class.
    /// </summary>
    /// <param name="client">The HTTP client to use, or null to create one.
    /// </param>
    /// <param name="userAgent">The user agent, or null for the default.
    /// Used only when the client is created by this provider.</param>
    /// <param name="timeout">The request timeout, or null for 5 seconds.
    /// Used only when the client is created by this provider.</param>
    public WikidataLabelProvider(HttpClient? client = null,
        string? userAgent = null, TimeSpan? timeout = null)
    {
        if (client != null)
        {
            _client = client;
            return;
        }

        _client = new HttpClient(new SocketsHttpHandler
        {
            // a long-lived client must refresh connections (DNS changes)
            PooledConnectionLifetime = TimeSpan.FromMinutes(15)
        })
        {
            Timeout = timeout ?? TimeSpan.FromSeconds(5)
        };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd(
            string.IsNullOrWhiteSpace(userAgent)
                ? DEFAULT_USER_AGENT : userAgent);
        _ownsClient = true;
    }

    private static string? GetLabel(JsonElement labels, string? language)
    {
        if (language != null &&
            labels.TryGetProperty(language, out JsonElement label) &&
            label.TryGetProperty("value", out JsonElement value))
        {
            return value.GetString();
        }
        return null;
    }

    /// <inheritdoc/>
    public async Task<string?> GetLabelAsync(string id, string language,
        string? fallbackLanguage, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(language);

        string qid = id.Trim().ToUpperInvariant();
        string key = $"{qid}|{language}|{fallbackLanguage}";
        if (_cache.TryGetValue(key, out string? cached)) return cached;

        string languages = fallbackLanguage != null &&
            fallbackLanguage != language
            ? $"{language}|{fallbackLanguage}" : language;
        Uri uri = new($"{ApiUri}?action=wbgetentities" +
            $"&ids={Uri.EscapeDataString(qid)}&props=labels" +
            $"&languages={Uri.EscapeDataString(languages)}" +
            "&languagefallback=1&format=json");

        string? result = null;
        try
        {
            using HttpResponseMessage response = await _client.GetAsync(uri,
                cancel);
            if (response.IsSuccessStatusCode)
            {
                await using var stream = await response.Content
                    .ReadAsStreamAsync(cancel);
                using JsonDocument doc = await JsonDocument.ParseAsync(stream,
                    cancellationToken: cancel);
                if (doc.RootElement.TryGetProperty("entities",
                        out JsonElement entities) &&
                    entities.TryGetProperty(qid, out JsonElement entity) &&
                    entity.TryGetProperty("labels", out JsonElement labels))
                {
                    result = GetLabel(labels, language) ??
                        GetLabel(labels, fallbackLanguage);
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or
            TaskCanceledException or JsonException)
        {
            // not available now: do not cache the failure
            if (cancel.IsCancellationRequested) throw;
            return null;
        }

        if (_cache.Count >= MAX_CACHE_SIZE) _cache.Clear();
        _cache[key] = result;
        return result;
    }

    /// <summary>
    /// Disposes the HTTP client if owned by this provider.
    /// </summary>
    public void Dispose()
    {
        if (_ownsClient) _client.Dispose();
    }
}
