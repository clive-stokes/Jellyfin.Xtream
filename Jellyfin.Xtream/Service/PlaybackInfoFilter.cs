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
using System.Collections.Generic;
using System.Threading.Tasks;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.MediaInfo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Xtream.Service;

/// <summary>
/// MVC result filter that intercepts PlaybackInfo API responses and rewrites
/// external stream URLs to local proxy URLs, hiding upstream credentials.
/// </summary>
public class PlaybackInfoFilter : IAsyncResultFilter
{
    private readonly RestreamManager _restreamManager;
    private readonly ILogger<PlaybackInfoFilter> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlaybackInfoFilter"/> class.
    /// </summary>
    /// <param name="restreamManager">Instance of the <see cref="RestreamManager"/>.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{PlaybackInfoFilter}"/> interface.</param>
    public PlaybackInfoFilter(RestreamManager restreamManager, ILogger<PlaybackInfoFilter> logger)
    {
        _restreamManager = restreamManager;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (!Plugin.Instance.Configuration.EnableStreamObfuscation)
        {
            await next().ConfigureAwait(false);
            return;
        }

        if (context.Result is ObjectResult objectResult && objectResult.Value is PlaybackInfoResponse playbackInfo)
        {
            RewriteMediaSources(playbackInfo.MediaSources);
        }

        await next().ConfigureAwait(false);
    }

    private void RewriteMediaSources(IReadOnlyList<MediaSourceInfo>? mediaSources)
    {
        if (mediaSources == null)
        {
            return;
        }

        foreach (MediaSourceInfo source in mediaSources)
        {
            if (string.IsNullOrEmpty(source.Path))
            {
                continue;
            }

            if (!IsExternalHttpUrl(source.Path))
            {
                continue;
            }

            try
            {
                _logger.LogDebug("Rewriting external URL for media source {SourceId}", source.Id);
                _restreamManager.EnsureRestream(source);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create restream for media source {SourceId}", source.Id);
            }
        }
    }

    private static bool IsExternalHttpUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        if (uri.IsLoopback || uri.Host == "localhost")
        {
            return false;
        }

        return true;
    }
}
