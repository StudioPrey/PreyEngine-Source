using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace MyEngine.Launcher.Services;

internal record AccountInfo(string Username, string Joined, string License, string Avatar);

internal static class AccountService
{
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false
    })
    {
        BaseAddress = new Uri("https://easyprey.ir/"),
        Timeout = TimeSpan.FromSeconds(12),
        MaxResponseContentBufferSize = 2_097_152
    };

    private static async Task<JsonElement> Request(string action, string secret, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "launcher/api.php")
        {
            Content = JsonContent.Create(new { action, secret })
        };
        request.Headers.Add("X-Prey-Client", "launcher");
        using var response = await Client.SendAsync(request, cancel);
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new UnauthorizedAccessException();
        if (response.StatusCode == HttpStatusCode.Gone) throw new TimeoutException();
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == HttpStatusCode.Accepted && action == "poll") return default;
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancel);
    }

    public static async Task<string> Pair(Action<string> show, CancellationToken cancel)
    {
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var result = await Request("start", secret, cancel);
        var code = result.GetProperty("code").GetString()!;
        if (code.Length != 10 || !code.All(Uri.IsHexDigit)) throw new InvalidDataException();
        show(code.Insert(5, "-"));
        Process.Start(new ProcessStartInfo("https://easyprey.ir/launcher/connect.php") { UseShellExecute = true });
        while (true)
        {
            await Task.Delay(3000, cancel);
            var response = await Request("poll", secret, cancel);
            if (response.ValueKind == JsonValueKind.Undefined) continue;
            var token = response.GetProperty("token").GetString()!;
            if (token.Length != 64 || !token.All(Uri.IsHexDigit)) throw new InvalidDataException();
            return token;
        }
    }

    public static async Task<AccountInfo> Profile(string token, CancellationToken cancel)
    {
        var data = await Request("me", token, cancel);
        return data.Deserialize<AccountInfo>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new InvalidDataException();
    }

    public static Task Logout(string token) => Request("logout", token, CancellationToken.None);

    public static async Task<Bitmap?> Photo(string path, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(path) || !Uri.TryCreate(Client.BaseAddress, path, out var uri)
            || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0) return null;
        if (!(uri.Host == "easyprey.ir" && uri.AbsolutePath.StartsWith("/uploads/avatars/", StringComparison.Ordinal))
            && uri.Host != "lh3.googleusercontent.com") return null;
        var bytes = await Client.GetByteArrayAsync(uri, cancel);
        using var codec = SKCodec.Create(new MemoryStream(bytes));
        if (codec == null || codec.Info.Width > 4096 || codec.Info.Height > 4096 ||
            (long)codec.Info.Width * codec.Info.Height > 8_000_000) return null;
        using var stream = new MemoryStream(bytes);
        return Bitmap.DecodeToWidth(stream, 112);
    }
}
