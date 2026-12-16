using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using AngleSharp.Html.Parser;
using AngleSharp.Text;
using Microsoft.UI.Xaml.Media;

namespace QuickActionMenu.App.Views;

internal static class WebsiteIconLoader
{
    private const int PageLimit = 256 * 1024;
    private const int IconLimit = 1024 * 1024;
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        UseCookies = false,
        MaxAutomaticRedirections = 5,
        AutomaticDecompression = DecompressionMethods.All,
    });

    internal static async Task<ImageSource?> LoadAsync(string target, int pixelSize, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(target, UriKind.Absolute, out var page) || !IsWebAddress(page))
        {
            return null;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        var token = deadline.Token;
        try
        {
            var candidates = await Task.Run(() => FindCandidatesAsync(page, token), token);
            foreach (var candidate in candidates)
            {
                var (bytes, svg) = await DownloadAsync(candidate, token);
                if (bytes is null)
                {
                    continue;
                }

                using var stream = new MemoryStream(bytes, writable: false).AsRandomAccessStream();
                try
                {
                    ImageSource? image = svg
                        ? await ActionIconLoader.DecodeSvgAsync(stream, pixelSize)
                        : await ActionIconLoader.DecodeBitmapAsync(stream, pixelSize);
                    if (image is not null)
                    {
                        return image;
                    }
                }
                catch (Exception exception) when (exception is COMException or ArgumentException)
                {
                    // A corrupt or unsupported icon can still fall back to the next candidate.
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Keep the type icon when the request is cancelled or the site is slow.
        }

        return null;
    }

    private static async Task<Uri[]> FindCandidatesAsync(Uri page, CancellationToken token)
    {
        var finalPage = page;
        var declared = Enumerable.Empty<Uri>();
        try
        {
            using var response = await Client.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            finalPage = response.RequestMessage?.RequestUri ?? page;
            if (response.IsSuccessStatusCode
                && response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() is null or "text/html" or "application/xhtml+xml")
            {
                var bytes = await ReadAsync(response.Content, PageLimit, token).ConfigureAwait(false);
                declared = FindDeclaredIcons(finalPage, bytes, response.Content.Headers.ContentType?.CharSet).Take(4).ToArray();
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            // The conventional icon path is still worth trying when the page cannot be read.
        }

        return [.. declared.Append(new Uri(finalPage, "/favicon.ico")).Append(new Uri(page, "/favicon.ico")).Distinct()];
    }

    internal static IEnumerable<Uri> FindDeclaredIcons(Uri page, ReadOnlyMemory<byte> html, string? charset = null)
    {
        var label = charset?.Trim().Trim('"');
        var encoding = label is not null && TextEncoding.IsSupported(label) ? TextEncoding.Resolve(label) : null;
        using var document = new HtmlParser().ParseDocument(html, encoding);
        var baseHref = document.QuerySelector("base[href]")?.GetAttribute("href");
        var documentBase = Uri.TryCreate(page, baseHref, out var address) && IsWebAddress(address) ? address : page;
        foreach (var link in document.QuerySelectorAll("link[rel][href]"))
        {
            var rel = link.GetAttribute("rel")?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var href = link.GetAttribute("href");
            if (rel is not null && Array.Exists(rel, token => token.Equals("icon", StringComparison.OrdinalIgnoreCase)
                    || token.Equals("apple-touch-icon", StringComparison.OrdinalIgnoreCase)
                    || token.Equals("apple-touch-icon-precomposed", StringComparison.OrdinalIgnoreCase))
                && !string.IsNullOrWhiteSpace(href) && Uri.TryCreate(documentBase, href, out var icon) && IsWebAddress(icon))
            {
                yield return icon;
            }
        }
    }

    private static async Task<(byte[]? Bytes, bool Svg)> DownloadAsync(Uri icon, CancellationToken token)
    {
        try
        {
            using var response = await Client.GetAsync(icon, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > IconLimit)
            {
                return default;
            }

            var bytes = await ReadAsync(response.Content, IconLimit + 1, token).ConfigureAwait(false);
            var svg = string.Equals(response.Content.Headers.ContentType?.MediaType, "image/svg+xml", StringComparison.OrdinalIgnoreCase)
                || (response.RequestMessage?.RequestUri ?? icon).AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase);
            return bytes.Length is > 0 and <= IconLimit ? (bytes, svg) : default;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            return default;
        }
    }

    private static async Task<byte[]> ReadAsync(HttpContent content, int limit, CancellationToken token)
    {
        using var result = new MemoryStream();
        await using var stream = await content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new byte[8192];
        while (result.Length < limit)
        {
            var count = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, limit - (int)result.Length)), token)
                .ConfigureAwait(false);
            if (count == 0)
            {
                break;
            }

            result.Write(buffer, 0, count);
        }

        return result.ToArray();
    }

    private static bool IsWebAddress(Uri address) => address.Scheme is "http" or "https" && address.UserInfo.Length == 0;
}
