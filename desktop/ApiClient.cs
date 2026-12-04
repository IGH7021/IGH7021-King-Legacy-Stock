using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace KingLegacyStock.Desktop;

internal sealed class ApiClient : IDisposable
{
    private static readonly Uri BaseUri = new("https://igh7021-kinglegacy-stock.onrender.com/");
    private readonly HttpClient _http = new() { BaseAddress = BaseUri, Timeout = TimeSpan.FromSeconds(30) };

    public async Task<JsonObject> LoginAsync(string key, CancellationToken cancellationToken = default)
    {
        using var validation = await _http.PostAsJsonAsync("api/auth/key", new { key }, cancellationToken);
        await EnsureSuccessAsync(validation, "คีย์ไม่ถูกต้องหรือหมดอายุ");

        using var response = await _http.PostAsJsonAsync("api/auth/login", new { key }, cancellationToken);
        await EnsureSuccessAsync(response, "เข้าสู่ระบบไม่สำเร็จ");
        return await ReadObjectAsync(response, cancellationToken);
    }

    public async Task<JsonObject> GetStateAsync(string token, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/state");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "โหลดข้อมูลไม่สำเร็จ");
        return await ReadObjectAsync(response, cancellationToken);
    }

    public async Task SaveStateAsync(string token, JsonObject state, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/state");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(state);
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "บันทึกข้อมูลไม่สำเร็จ");
    }

    public async Task<JsonArray> GetAdminKeysAsync(string token, CancellationToken cancellationToken = default)
    {
        using var request = AuthorizedRequest(HttpMethod.Get, "api/admin/keys", token);
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "โหลดรายการคีย์ไม่สำเร็จ");
        return await ReadArrayAsync(response, cancellationToken);
    }

    public async Task<JsonObject> CreateAdminKeyAsync(string token, double hours, bool permanent, bool admin, CancellationToken cancellationToken = default)
    {
        using var request = AuthorizedRequest(HttpMethod.Post, "api/admin/keys", token);
        request.Content = JsonContent.Create(new { hours, permanent, admin });
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "สร้างคีย์ไม่สำเร็จ");
        return await ReadObjectAsync(response, cancellationToken);
    }

    public async Task<JsonArray> GetAdminRequestsAsync(string token, CancellationToken cancellationToken = default)
    {
        using var request = AuthorizedRequest(HttpMethod.Get, "api/admin/requests", token);
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "โหลดคำขอไม่สำเร็จ");
        return await ReadArrayAsync(response, cancellationToken);
    }

    private static async Task<JsonObject> ReadObjectAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var node = await JsonNode.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return node as JsonObject ?? throw new InvalidOperationException("รูปแบบข้อมูลจากเซิร์ฟเวอร์ไม่ถูกต้อง");
    }

    private static async Task<JsonArray> ReadArrayAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var node = await JsonNode.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return node as JsonArray ?? throw new InvalidOperationException("รูปแบบข้อมูลจากเซิร์ฟเวอร์ไม่ถูกต้อง");
    }

    private static HttpRequestMessage AuthorizedRequest(HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string fallback)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync();
        var message = fallback;
        try
        {
            var error = JsonNode.Parse(body)?["error"]?.GetValue<string>();
            message = error switch
            {
                "KEY_INVALID_OR_EXPIRED" or "ACCOUNT_NOT_FOUND_OR_EXPIRED" => "คีย์ไม่ถูกต้อง หมดอายุ หรือยังไม่มีบัญชี",
                "SESSION_INVALID" => "เซสชันหมดอายุ กรุณาเข้าสู่ระบบใหม่",
                "STATE_NOT_FOUND" => "ยังไม่พบข้อมูลบัญชี กรุณาเปิดเว็บและบันทึกข้อมูลอย่างน้อยหนึ่งครั้งก่อน",
                "SUPABASE_NOT_CONFIGURED" or "SUPABASE_UNAVAILABLE" => "ระบบจัดเก็บข้อมูลกลางยังไม่พร้อมใช้งาน",
                _ => $"{fallback} ({(int)response.StatusCode})",
            };
        }
        catch (System.Text.Json.JsonException)
        {
            message = $"{fallback} ({(int)response.StatusCode})";
        }

        throw new HttpRequestException(message);
    }

    public void Dispose() => _http.Dispose();
}
