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

using System;
using System.Collections.Concurrent;
using System.Net;
using MediaBrowser.Controller;
using MediaBrowser.Model.Dto;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Xtream.Service;

/// <summary>
/// Manages token-based stream URL obfuscation.
/// Maps opaque tokens to upstream URLs so credentials are never exposed to clients.
/// </summary>
public class RestreamManager
{
    private readonly IServerApplicationHost _appHost;
    private readonly ILogger<RestreamManager> _logger;
    private readonly ConcurrentDictionary<string, string> _tokenToUrl = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="RestreamManager"/> class.
    /// </summary>
    /// <param name="appHost">Instance of the <see cref="IServerApplicationHost"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{RestreamManager}"/> interface.</param>
    public RestreamManager(IServerApplicationHost appHost, ILogger<RestreamManager> logger)
    {
        _appHost = appHost;
        _logger = logger;
    }

    /// <summary>
    /// Rewrites a media source's URL to a local proxy URL that hides upstream credentials.
    /// Generates an opaque token and stores the upstream URL mapping.
    /// </summary>
    /// <param name="mediaSource">The media source to obfuscate.</param>
    public void EnsureRestream(MediaSourceInfo mediaSource)
    {
        if (!Plugin.Instance.Configuration.EnableStreamObfuscation)
        {
            return;
        }

        if (string.IsNullOrEmpty(mediaSource.Path))
        {
            return;
        }

        // Only obfuscate external HTTP(S) URLs.
        if (!IsExternalUrl(mediaSource.Path))
        {
            return;
        }

        string token = Guid.NewGuid().ToString("N");
        string upstreamUrl = mediaSource.Path;

        _tokenToUrl[token] = upstreamUrl;
        _logger.LogInformation("Created proxy token {Token} for media source {SourceId}", token, mediaSource.Id);

        // Rewrite URL to point to our proxy controller.
        string proxyPath = $"/StreamProxy/Stream/{token}";
        mediaSource.Path = _appHost.GetSmartApiUrl(IPAddress.Any) + proxyPath;
        mediaSource.EncoderPath = _appHost.GetApiUrlForLocalAccess() + proxyPath;
    }

    /// <summary>
    /// Gets the upstream URL for a given proxy token.
    /// </summary>
    /// <param name="token">The opaque proxy token.</param>
    /// <returns>The upstream URL, or null if the token is unknown.</returns>
    public string? GetUpstreamUrl(string token)
    {
        _tokenToUrl.TryGetValue(token, out string? url);
        return url;
    }

    private static bool IsExternalUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        // Local/loopback addresses are already safe.
        if (uri.IsLoopback || uri.Host == "localhost")
        {
            return false;
        }

        return true;
    }
}
