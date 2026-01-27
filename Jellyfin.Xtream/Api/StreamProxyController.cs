// Copyright (C) 2022  Kevin Jilissen

// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.

// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.

// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Xtream.Configuration;
using MediaBrowser.Common.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Xtream.Api;

/// <summary>
/// Controller that proxies stream requests to hide upstream credentials.
/// Reconstructs upstream URLs using plugin configuration credentials.
/// </summary>
[ApiController]
[Route("[controller]")]
public class StreamProxyController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<StreamProxyController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="StreamProxyController"/> class.
    /// </summary>
    /// <param name="httpClientFactory">Instance of the <see cref="IHttpClientFactory"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{StreamProxyController}"/> interface.</param>
    public StreamProxyController(IHttpClientFactory httpClientFactory, ILogger<StreamProxyController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// Proxy a VOD or Series stream, hiding upstream credentials.
    /// </summary>
    /// <param name="type">The stream type (movie or series).</param>
    /// <param name="fileId">The stream ID with optional extension (e.g., "247342.mp4").</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The proxied stream content.</returns>
    [HttpGet("Stream/{type}/{fileId}")]
    public async Task<ActionResult> GetStream(string type, string fileId, CancellationToken cancellationToken)
    {
        if (type != "movie" && type != "series")
        {
            return BadRequest("Invalid stream type");
        }

        PluginConfiguration config = Plugin.Instance.Configuration;
        string upstreamUrl = $"{config.BaseUrl}/{type}/{config.Username}/{config.Password}/{fileId}";

        return await ProxyUpstream(upstreamUrl, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Proxy a Catch-up stream, hiding upstream credentials.
    /// </summary>
    /// <param name="id">The stream/channel ID.</param>
    /// <param name="start">The start time.</param>
    /// <param name="duration">The duration in minutes.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The proxied stream content.</returns>
    [HttpGet("Stream/catchup/{id}")]
    public async Task<ActionResult> GetCatchupStream(int id, [FromQuery] string start, [FromQuery] int duration, CancellationToken cancellationToken)
    {
        PluginConfiguration config = Plugin.Instance.Configuration;
        string upstreamUrl = string.Format(
            CultureInfo.InvariantCulture,
            "{0}/streaming/timeshift.php?username={1}&password={2}&stream={3}&start={4}&duration={5}",
            config.BaseUrl,
            config.Username,
            config.Password,
            id,
            start,
            duration);

        return await ProxyUpstream(upstreamUrl, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ActionResult> ProxyUpstream(string upstreamUrl, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Proxying stream request");

        HttpClient client = _httpClientFactory.CreateClient(NamedClient.Default);
        HttpResponseMessage response = await client.GetAsync(upstreamUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Upstream returned {StatusCode}", response.StatusCode);
            return StatusCode((int)response.StatusCode);
        }

        string contentType = response.Content.Headers.ContentType?.MediaType ?? "video/mp2t";
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        return File(stream, contentType, enableRangeProcessing: true);
    }
}
