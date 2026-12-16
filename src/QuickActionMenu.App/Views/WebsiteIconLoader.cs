using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml.Media;

namespace QuickActionMenu.App.Views;

internal static partial class WebsiteIconLoader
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
                && response.Content.Headers.ContentType?.MediaType is null or "text/html" or "application/xhtml+xml")
            {
                var bytes = await ReadAsync(response.Content, PageLimit, token).ConfigureAwait(false);
                declared = FindDeclaredIcons(finalPage, Encoding.UTF8.GetString(bytes)).Take(4).ToArray();
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or RegexMatchTimeoutException)
        {
            // The conventional icon path is still worth trying when the page cannot be read.
        }

        return [.. declared.Append(new Uri(finalPage, "/favicon.ico")).Append(new Uri(page, "/favicon.ico")).Distinct()];
    }

    internal static IEnumerable<Uri> FindDeclaredIcons(Uri page, string html)
    {
        var tags = IconAndBaseTags().Matches(html);
        var documentBase = FindDocumentBase(page, tags);
        foreach (Match tag in tags)
        {
            if (!tag.Groups[1].Value.Equals("link", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var rel = ReadAttribute(tag, "rel");
            var href = ReadAttribute(tag, "href");
            if (rel is not null && (rel.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Contains("icon", StringComparer.OrdinalIgnoreCase)
                || rel.Equals("apple-touch-icon", StringComparison.OrdinalIgnoreCase))
                && !string.IsNullOrWhiteSpace(href) && Uri.TryCreate(documentBase, href, out var icon) && IsWebAddress(icon))
            {
                yield return icon;
            }
        }
    }

    private static Uri FindDocumentBase(Uri page, MatchCollection tags)
    {
        foreach (Match tag in tags)
        {
            if (tag.Groups[1].Value.Equals("base", StringComparison.OrdinalIgnoreCase)
                && ReadAttribute(tag, "href") is { } href)
            {
                return Uri.TryCreate(page, href, out var address) && IsWebAddress(address) ? address : page;
            }
        }

        return page;
    }

    private static string? ReadAttribute(Match tag, string name)
    {
        foreach (Match attribute in Attribute().Matches(tag.Groups[2].Value))
        {
            if (attribute.Groups[1].Value.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                var value = attribute.Groups[2].Value;
                return WebUtility.HtmlDecode(value[0] is '"' or '\'' ? value[1..^1] : value);
            }
        }

        return null;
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
            var svg = response.Content.Headers.ContentType?.MediaType == "image/svg+xml"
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

    [GeneratedRegex("""<(link|base)(\s+(?:"[^"]*"|'[^']*'|[^'"<>])*)>""", RegexOptions.IgnoreCase, 250)]
    private static partial Regex IconAndBaseTags();

    [GeneratedRegex("""([^\s=]+)\s*=\s*("[^"]*"|'[^']*'|[^\s]+)""", RegexOptions.None, 250)]
    private static partial Regex Attribute();
}
