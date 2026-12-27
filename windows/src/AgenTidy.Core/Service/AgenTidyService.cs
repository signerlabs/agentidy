using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace AgenTidy.Core;

/// <summary>AgenTidy's own server: sign-in by email code, backups for people who are signed in, and what is new for everyone.</summary>
public sealed class AgenTidyService : IBackupService
{
    private static readonly TimeSpan minute = TimeSpan.FromMinutes(1), usual = TimeSpan.FromSeconds(30);
    /// <summary>A large backup takes a while.</summary>
    private static readonly TimeSpan large = TimeSpan.FromMinutes(2);

    private readonly Launch launch;
    private readonly string server;
    private readonly string account;
    private readonly Keychain keychain, deviceKeychain;
    private readonly HttpClient client;
    private (string Token, DateTimeOffset Expires)? access;
    private string? refreshToken, savedDevice;

    /// <summary>What other computers see when this one asks for the setup.</summary>
    public string DeviceName { get; }

    /// <summary>Remembered apart from the sign-in itself, so showing who is signed in opens nothing.</summary>
    public string? Email
    {
        get;
        private set
        {
            field = value;
            launch.Settings.Set($"email {account}", value);
        }
    }

    public AgenTidyService(Launch launch, HttpMessageHandler? handler = null)
    {
        this.launch = launch;
        server = (launch.Server?.ToString() ?? "https://api.agentidy.app").TrimEnd('/');
        DeviceName = launch.Device ?? Environment.MachineName;
        account = server + (launch.Device is { } name ? " " + name : "");
        keychain = new(Keychain.SignIn, account, launch);
        deviceKeychain = new(Keychain.Device, account, launch);
        client = new HttpClient(handler ?? new SocketsHttpHandler { UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AgenTidy-Windows", typeof(AgenTidyService).Assembly.GetName().Version?.ToString(3)));
        refreshToken = keychain.Read();
        savedDevice = deviceKeychain.Read();
        Email = launch.Settings.Text($"email {account}");
    }

    // MARK: Account

    public Task SendCodeAsync(string email) => PostAsync("auth/code", new() { ["email"] = email });

    public async Task SignInAsync(string email, string code)
    {
        var answer = await PostAsync("auth/verify", new() { ["email"] = email, ["code"] = code, ["device"] = DeviceName });
        var (token, until, refresh, who) = Decode(answer, table => (table.Need<string>("accessToken"), table.NeedNumber("expiresAt"), table.Need<string>("refreshToken"), table.Need<string>("email")));
        keychain.Save(refresh);
        refreshToken = refresh;
        access = (token, until.AsDate());
        Email = who;
    }

    public void SignOut()
    {
        var token = refreshToken;
        ForgetSession();
        if (token is not null) _ = TellAsync(token);

        // Best effort: this PC has forgotten the sign-in either way.
        async Task TellAsync(string token)
        {
            try
            {
                await PostAsync("auth/signout", new() { ["refreshToken"] = token });
            }
            catch (ServiceException) { }
        }
    }

    private void ForgetSession()
    {
        keychain.Delete();
        refreshToken = null;
        access = null;
        Email = null;
    }

    private async Task<string> AccessTokenAsync()
    {
        if (access is { } current && current.Expires > DateTimeOffset.UtcNow + minute) return current.Token;
        if (refreshToken is not { } refresh)
        {
            ForgetSession();
            throw new ServiceException(new ServiceProblem.SignedOut());
        }
        try
        {
            var (token, until) = Decode(await PostAsync("auth/refresh", new() { ["refreshToken"] = refresh }), table => (table.Need<string>("accessToken"), table.NeedNumber("expiresAt")));
            access = (token, until.AsDate());
            return token;
        }
        catch (ServiceException error) when (error.Problem is ServiceProblem.SignedOut)
        {
            ForgetSession();
            throw;
        }
    }

    // MARK: Backup

    /// <summary>Tells apart what this PC remembers about each account on each server.</summary>
    public string AccountID(string email) => $"{account} {email}";

    public async Task<BackupStatus> BackupStatusAsync() => Decode(await SendAsDeviceAsync(HttpMethod.Get, "v1/backup"), BackupStatus.Read);

    /// <summary>The first backup of an account also brings its recovery code. The server never shows it again.</summary>
    public async Task<string?> SaveAsync(byte[] backup) =>
        Decode(await SendAsDeviceAsync(HttpMethod.Put, $"v1/backup?name={Uri.EscapeDataString(DeviceName)}", backup, large), table => table.May<string>("recoveryCode"));

    public async Task<Backup> BackupAsync(string id) => Decode(await SendAsDeviceAsync(HttpMethod.Get, $"v1/backup/{Uri.EscapeDataString(id)}", timeout: large), Backup.Read);

    public Task DeleteBackupsAsync() => SendAsDeviceAsync(HttpMethod.Delete, "v1/backup");

    public Task AskForApprovalAsync() => SendAsDeviceAsync(HttpMethod.Post, "v1/devices/ask", Encode(new() { ["name"] = DeviceName }));

    public Task AnswerAsync(string request, bool allow) => SendAsDeviceAsync(HttpMethod.Post, $"v1/devices/{Uri.EscapeDataString(request)}/answer", Encode(new() { ["allow"] = allow }));

    public Task RemoveDeviceAsync(string id) => SendAsDeviceAsync(HttpMethod.Delete, $"v1/devices/{Uri.EscapeDataString(id)}");

    public Task RecoverAsync(string code) => SendAsDeviceAsync(HttpMethod.Post, "v1/devices/recover", Encode(new() { ["name"] = DeviceName, ["code"] = code }));

    public async Task<string> NewRecoveryCodeAsync() => Decode(await SendAsDeviceAsync(HttpMethod.Post, "v1/recovery-code", Encode([])), table => table.Need<string>("recoveryCode"));

    private async Task<byte[]> SendAsDeviceAsync(HttpMethod method, string path, byte[]? body = null, TimeSpan? timeout = null) =>
        await SendAsync(method, path, body, await AccessTokenAsync(), Device(), timeout);

    /// <summary>Who this PC is to the server. Outlives signing out, so it stays an approved computer.</summary>
    private string Device()
    {
        if (savedDevice is { } saved) return saved;
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var device = $"{Guid.NewGuid()}.{secret}";
        deviceKeychain.Save(device);
        return savedDevice = device;
    }

    // MARK: Guidance

    /// <summary>
    /// What the vendors say about rules, and what they changed lately. The request says nothing about the user.
    /// Null when nothing is new since `tag`.
    /// </summary>
    public async Task<(byte[] Data, string? Tag)?> GuidanceAsync(string? tag)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{server}/v1/guidance");
        if (tag is not null) request.Headers.TryAddWithoutValidation("If-None-Match", tag);
        var (response, data) = await SendAsync(request, TimeSpan.FromSeconds(20));
        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotModified) return null;
            if (response.StatusCode != HttpStatusCode.OK) throw new ServiceException(new ServiceProblem.Unavailable());
            return (data, response.Headers.ETag?.ToString());
        }
    }

    // MARK: Requests

    private Task<byte[]> PostAsync(string path, JsonTable body) => SendAsync(HttpMethod.Post, path, Encode(body), null, null, usual);

    private async Task<byte[]> SendAsync(HttpMethod method, string path, byte[]? body, string? token, string? device, TimeSpan? timeout)
    {
        using var request = new HttpRequestMessage(method, $"{server}/{path}");
        if (body is not null) request.Content = new ByteArrayContent(body) { Headers = { ContentType = new("application/json") } };
        if (device is not null) request.Headers.Add("X-AgenTidy-Device", device);
        if (token is not null) request.Headers.Authorization = new("Bearer", token);
        var (response, data) = await SendAsync(request, timeout ?? usual);
        using (response)
        {
            if (!response.IsSuccessStatusCode) throw new ServiceException(ServiceProblem.Of(Json.Table(data)?.Text("error") ?? ""));
            return data;
        }
    }

    private async Task<(HttpResponseMessage Response, byte[] Data)> SendAsync(HttpRequestMessage request, TimeSpan timeout)
    {
        using var limit = new CancellationTokenSource(timeout);
        try
        {
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, limit.Token);
            return (response, await response.Content.ReadAsByteArrayAsync(limit.Token));
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException)
        {
            throw new ServiceException(new ServiceProblem.Offline());
        }
    }

    private static byte[] Encode(JsonTable body) => Encoding.UTF8.GetBytes(Json.Write(body));

    private static T Decode<T>(byte[] data, Func<JsonTable, T> read)
    {
        try
        {
            return read(Json.Table(data) ?? throw new FormatException());
        }
        catch (FormatException)
        {
            throw new ServiceException(new ServiceProblem.Unavailable());
        }
    }
}
