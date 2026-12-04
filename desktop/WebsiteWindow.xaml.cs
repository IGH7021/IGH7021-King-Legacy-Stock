using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace KingLegacyStock.Desktop;

public partial class WebsiteWindow : Window
{
    private const int SitePort = 53187;
    private const int MaxLocalStateBytes = 5 * 1024 * 1024;
    private static readonly Uri ApiBaseUri = new("https://igh7021-kinglegacy-stock.onrender.com/");
    private static readonly HttpClient ApiProxy = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
        UseCookies = false,
    })
    {
        Timeout = TimeSpan.FromSeconds(45),
    };
    private HttpListener? _siteServer;
    private readonly SemaphoreSlim _localRequestSlots = new(16);
    private readonly string _settingsFile;
    private string _dataDirectory;

    public WebsiteWindow()
    {
        InitializeComponent();
        var appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KingLegacyStock");
        _settingsFile = Path.Combine(appDataDirectory, "desktop-settings.json");
        _dataDirectory = Path.Combine(appDataDirectory, "Data");
        Loaded += WebsiteWindow_OnLoaded;
        Closed += (_, _) => _siteServer?.Close();
    }

    private void WebsiteWindow_OnStateChanged(object sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized) RestoreFromScreenEdges();
    }

    private void WebsiteWindow_OnSizeChanged(object sender, SizeChangedEventArgs e) => RestoreFromScreenEdges();

    private void WebsiteWindow_OnLocationChanged(object? sender, EventArgs e) => RestoreFromScreenEdges();

    private void RestoreFromScreenEdges()
    {
        if (WindowState != WindowState.Normal) return;
        var area = SystemParameters.WorkArea;
        var left = Left;
        var top = Top;
        var width = Math.Min(Width, area.Width);
        var height = Math.Min(Height, area.Height);
        if (left < area.Left) left = area.Left;
        if (top < area.Top) top = area.Top;
        if (left + width > area.Right) left = area.Right - width;
        if (top + height > area.Bottom) top = area.Bottom - height;
        if (left != Left) Left = left;
        if (top != Top) Top = top;
        if (width != Width) Width = width;
        if (height != Height) Height = height;
    }

    private async void WebsiteWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= WebsiteWindow_OnLoaded;
        var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        if (!File.Exists(Path.Combine(webRoot, "index.html")))
        {
            ShowStartupError("ไม่พบไฟล์เว็บไซต์ในโฟลเดอร์ติดตั้ง กรุณาติดตั้งโปรแกรมใหม่");
            return;
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var installDirectory = Path.Combine(localAppData, "Programs", "KingLegacyStock");
        var appDirectory = Path.GetFullPath(AppContext.BaseDirectory);
        var installedPrefix = Path.GetFullPath(installDirectory).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var profileName = appDirectory.StartsWith(installedPrefix, StringComparison.OrdinalIgnoreCase)
            ? "WebView2"
            : "WebView2-Development";
        var userDataFolder = Path.Combine(localAppData, "KingLegacyStock", profileName);

        try
        {
            LoadDesktopSettings();
            RestoreFromScreenEdges();
            var listener = StartLocalSiteServer();
            _siteServer = listener;
            _ = ListenForRequestsAsync(listener, webRoot);

            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            await WebsiteView.EnsureCoreWebView2Async(environment);
            var core = WebsiteView.CoreWebView2;
            core.NavigationStarting += OnNavigationStarting;
            core.NewWindowRequested += OnNewWindowRequested;
            core.WebMessageReceived += OnWebMessageReceived;
            core.DownloadStarting += OnDownloadStarting;
            core.Navigate($"http://127.0.0.1:{SitePort}/");
        }
        catch (COMException ex)
        {
            ShowStartupError($"ไม่สามารถเริ่ม WebView2 ได้ ({ex.Message}) ตรวจสอบว่าติดตั้ง Microsoft Edge WebView2 Runtime แล้วลองใหม่");
        }
        catch (FileNotFoundException ex)
        {
            ShowStartupError($"ไม่พบไฟล์ที่จำเป็นต่อการเปิดโปรแกรม: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            ShowStartupError($"เริ่มหน้าต่างเว็บไซต์ไม่สำเร็จ: {ex.Message}");
        }
        catch (JsonException ex)
        {
            ShowStartupError($"ไฟล์ตั้งค่าที่เก็บข้อมูลอ่านไม่ได้: {ex.Message}");
        }
        catch (HttpListenerException ex)
        {
            ShowStartupError($"เริ่มเซิร์ฟเวอร์เว็บไซต์ในเครื่องไม่สำเร็จ: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            ShowStartupError($"ไม่มีสิทธิ์เริ่มเว็บไซต์ในเครื่อง: {ex.Message}");
        }
    }

    private static HttpListener StartLocalSiteServer()
    {
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{SitePort}/");
        try
        {
            listener.Start();
            return listener;
        }
        catch (HttpListenerException)
        {
            listener.Close();
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            listener.Close();
            throw;
        }
    }

    private async Task ListenForRequestsAsync(HttpListener listener, string webRoot)
    {
        while (listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (HttpListenerException ex)
            {
                if (!listener.IsListening) return;
                System.Diagnostics.Trace.TraceError("Local website listener failed: {0}", ex);
                return;
            }

            await _localRequestSlots.WaitAsync();
            _ = ProcessLocalRequestAsync(context, webRoot);
        }
    }

    private async Task ProcessLocalRequestAsync(HttpListenerContext context, string webRoot)
    {
        try
        {
            await HandleLocalRequestAsync(context, webRoot);
        }
        catch (HttpListenerException ex)
        {
            System.Diagnostics.Trace.TraceWarning("Local website request ended: {0}", ex.Message);
        }
        catch (ObjectDisposedException ex)
        {
            System.Diagnostics.Trace.TraceWarning("Local website request ended: {0}", ex.Message);
        }
        finally
        {
            _localRequestSlots.Release();
        }
    }

    private async Task HandleLocalRequestAsync(HttpListenerContext context, string webRoot)
    {
        try
        {
            var requestUri = context.Request.Url
                ?? throw new InvalidOperationException("ไม่พบ URL ของคำขอ");
            if (requestUri.AbsolutePath.Equals("/api/local-storage", StringComparison.OrdinalIgnoreCase))
            {
                await HandleLocalStorageSettingsAsync(context);
                return;
            }
            if (requestUri.AbsolutePath.Equals("/api/local-state", StringComparison.OrdinalIgnoreCase))
            {
                await HandleLocalStateAsync(context);
                return;
            }
            if (requestUri.AbsolutePath.Equals("/api", StringComparison.OrdinalIgnoreCase)
                || requestUri.AbsolutePath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                await ProxyApiRequestAsync(context, requestUri);
                return;
            }

            await ServeWebsiteFileAsync(context, webRoot, requestUri);
        }
        catch (ArgumentException ex)
        {
            await WriteErrorResponseAsync(context.Response, 400, ex.Message);
        }
        catch (FormatException ex)
        {
            await WriteErrorResponseAsync(context.Response, 400, ex.Message);
        }
        catch (JsonException ex)
        {
            await WriteErrorResponseAsync(context.Response, 400, ex.Message);
        }
        catch (FileNotFoundException)
        {
            await WriteErrorResponseAsync(context.Response, 404, "ไม่พบไฟล์ที่ร้องขอ");
        }
        catch (UnauthorizedAccessException ex)
        {
            await WriteErrorResponseAsync(context.Response, 500, ex.Message);
        }
        catch (IOException ex)
        {
            System.Diagnostics.Trace.TraceWarning("Local website I/O failed: {0}", ex.Message);
            context.Response.Abort();
        }
        catch (InvalidOperationException ex)
        {
            await WriteErrorResponseAsync(context.Response, 500, ex.Message);
        }
        finally
        {
            try
            {
                context.Response.Close();
            }
            catch (HttpListenerException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Local website response ended: {0}", ex.Message);
            }
        }
    }

    private void LoadDesktopSettings()
    {
        if (File.Exists(_settingsFile))
        {
            using var settings = JsonDocument.Parse(File.ReadAllText(_settingsFile));
            if (!settings.RootElement.TryGetProperty("dataDirectory", out var pathElement)
                || pathElement.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(pathElement.GetString()))
                throw new JsonException("ไม่พบตำแหน่งโฟลเดอร์ข้อมูลที่ถูกต้อง");

            _dataDirectory = Path.GetFullPath(pathElement.GetString()!);
        }
        Directory.CreateDirectory(GetAccountsDirectory(_dataDirectory));
    }

    private void SaveDesktopSettings(string dataDirectory)
    {
        var directory = Path.GetDirectoryName(_settingsFile)
            ?? throw new InvalidOperationException("ไม่พบโฟลเดอร์สำหรับบันทึกการตั้งค่า");
        Directory.CreateDirectory(directory);
        var temporaryFile = _settingsFile + ".tmp";
        try
        {
            File.WriteAllText(temporaryFile, JsonSerializer.Serialize(new { dataDirectory }));
            File.Move(temporaryFile, _settingsFile, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile)) File.Delete(temporaryFile);
        }
    }

    private static string GetAccountsDirectory(string dataDirectory)
    {
        return Path.Combine(dataDirectory, "KingLegacyStock", "Accounts");
    }

    private void ChangeDataDirectory(string selectedDirectory)
    {
        var newDirectory = Path.GetFullPath(selectedDirectory);
        var oldAccounts = GetAccountsDirectory(_dataDirectory);
        var newAccounts = GetAccountsDirectory(newDirectory);
        if (!newAccounts.Equals(oldAccounts, StringComparison.OrdinalIgnoreCase)
            && Directory.Exists(oldAccounts))
        {
            Directory.CreateDirectory(newAccounts);
            var sourceFiles = Directory.EnumerateFiles(oldAccounts, "*.json").ToArray();
            foreach (var sourceFile in sourceFiles)
            {
                var destinationFile = Path.Combine(newAccounts, Path.GetFileName(sourceFile));
                if (File.Exists(destinationFile)
                    && !File.ReadAllBytes(sourceFile).AsSpan().SequenceEqual(File.ReadAllBytes(destinationFile)))
                    throw new IOException($"มีไฟล์ข้อมูลชื่อเดียวกันอยู่แล้วในตำแหน่งใหม่: {Path.GetFileName(sourceFile)}");
            }

            foreach (var sourceFile in sourceFiles)
            {
                var destinationFile = Path.Combine(newAccounts, Path.GetFileName(sourceFile));
                if (!File.Exists(destinationFile)) File.Copy(sourceFile, destinationFile);
            }
        }

        Directory.CreateDirectory(newAccounts);
        SaveDesktopSettings(newDirectory);
        _dataDirectory = newDirectory;
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!string.Equals(e.TryGetWebMessageAsString(), "select-data-directory", StringComparison.Ordinal))
            return;

        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "เลือกโฟลเดอร์จัดเก็บข้อมูล King Legacy Stock",
            InitialDirectory = Directory.Exists(_dataDirectory) ? _dataDirectory : null,
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) != true)
        {
            PostLocalStorageMessage(new { type = "local-storage-cancelled" });
            return;
        }

        try
        {
            ChangeDataDirectory(dialog.FolderName);
            PostLocalStorageMessage(new { type = "local-storage-path", path = _dataDirectory });
        }
        catch (IOException ex)
        {
            PostLocalStorageMessage(new { type = "local-storage-error", message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            PostLocalStorageMessage(new { type = "local-storage-error", message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            PostLocalStorageMessage(new { type = "local-storage-error", message = ex.Message });
        }
    }

    private void PostLocalStorageMessage(object message)
    {
        if (WebsiteView.CoreWebView2 is null) return;
        WebsiteView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message));
    }

    private async Task HandleLocalStorageSettingsAsync(HttpListenerContext context)
    {
        if (context.Request.HttpMethod != "GET")
        {
            context.Response.Headers[HttpResponseHeader.Allow] = "GET";
            await WriteErrorResponseAsync(context.Response, 405, "ไม่รองรับเมธอดนี้");
            return;
        }

        await WriteJsonResponseAsync(context.Response, 200, new { dataDirectory = _dataDirectory });
    }

    private async Task HandleLocalStateAsync(HttpListenerContext context)
    {
        var origin = context.Request.Headers["Origin"];
        var expectedOrigin = $"http://127.0.0.1:{SitePort}";
        if ((origin is not null && !origin.Equals(expectedOrigin, StringComparison.OrdinalIgnoreCase))
            || (context.Request.HttpMethod == "PUT"
                && !string.Equals(origin, expectedOrigin, StringComparison.OrdinalIgnoreCase)))
        {
            await WriteErrorResponseAsync(context.Response, 403, "คำขอจากแหล่งที่มาอื่นถูกปฏิเสธ");
            return;
        }

        if (context.Request.HttpMethod == "GET")
        {
            var ownerId = context.Request.QueryString["ownerId"];
            if (!TryGetAccountFile(ownerId, out var filePath))
            {
                await WriteErrorResponseAsync(context.Response, 400, "รหัสบัญชีไม่ถูกต้อง");
                return;
            }
            if (!File.Exists(filePath))
            {
                await WriteErrorResponseAsync(context.Response, 404, "ไม่พบข้อมูลบัญชีในเครื่อง");
                return;
            }
            if (new FileInfo(filePath).Length > MaxLocalStateBytes)
            {
                await WriteErrorResponseAsync(context.Response, 413, "ไฟล์ข้อมูลบัญชีมีขนาดใหญ่เกินกำหนด");
                return;
            }

            var stateBytes = await File.ReadAllBytesAsync(filePath);
            context.Response.StatusCode = 200;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.ContentLength64 = stateBytes.LongLength;
            await context.Response.OutputStream.WriteAsync(stateBytes);
            return;
        }

        if (context.Request.HttpMethod != "PUT")
        {
            context.Response.Headers[HttpResponseHeader.Allow] = "GET, PUT";
            await WriteErrorResponseAsync(context.Response, 405, "ไม่รองรับเมธอดนี้");
            return;
        }

        if (context.Request.ContentLength64 > MaxLocalStateBytes)
        {
            await WriteErrorResponseAsync(context.Response, 413, "ข้อมูลบัญชีมีขนาดใหญ่เกินกำหนด");
            return;
        }

        using var body = new MemoryStream();
        var buffer = new byte[81920];
        int bytesRead;
        while ((bytesRead = await context.Request.InputStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            if (body.Length + bytesRead > MaxLocalStateBytes)
            {
                await WriteErrorResponseAsync(context.Response, 413, "ข้อมูลบัญชีมีขนาดใหญ่เกินกำหนด");
                return;
            }
            await body.WriteAsync(buffer, 0, bytesRead);
        }

        if (body.Length == 0)
        {
            await WriteErrorResponseAsync(context.Response, 400, "ข้อมูลบัญชีไม่ถูกต้อง");
            return;
        }

        using var payload = JsonDocument.Parse(body.ToArray());
        var root = payload.RootElement;
        var owner = root.TryGetProperty("ownerId", out var ownerElement)
            && ownerElement.ValueKind == JsonValueKind.String
            ? ownerElement.GetString()
            : null;
        if (!TryGetAccountFile(owner, out var accountFile)
            || !root.TryGetProperty("state", out var state)
            || !IsAccountStateShapeValid(state))
        {
            await WriteErrorResponseAsync(context.Response, 400, "ข้อมูลบัญชีไม่ถูกต้อง");
            return;
        }

        var accountsDirectory = Path.GetDirectoryName(accountFile)
            ?? throw new InvalidOperationException("ไม่พบโฟลเดอร์ข้อมูลบัญชี");
        Directory.CreateDirectory(accountsDirectory);
        var temporaryFile = accountFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryFile, state.GetRawText());
            File.Move(temporaryFile, accountFile, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile)) File.Delete(temporaryFile);
        }

        await WriteJsonResponseAsync(context.Response, 200, new { saved = true });
    }

    private bool TryGetAccountFile(string? ownerId, out string filePath)
    {
        filePath = "";
        if (string.IsNullOrWhiteSpace(ownerId) || ownerId.Length > 256) return false;
        var accountHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ownerId)));
        filePath = Path.Combine(GetAccountsDirectory(_dataDirectory), accountHash + ".json");
        return true;
    }

    private static bool IsAccountStateShapeValid(JsonElement state)
    {
        return state.ValueKind == JsonValueKind.Object
            && state.TryGetProperty("products", out var products) && products.ValueKind == JsonValueKind.Array
            && state.TryGetProperty("sales", out var sales) && sales.ValueKind == JsonValueKind.Array
            && state.TryGetProperty("settings", out var settings) && settings.ValueKind == JsonValueKind.Object;
    }

    private static async Task WriteJsonResponseAsync(HttpListenerResponse response, int statusCode, object value)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        response.Headers["Cache-Control"] = "no-store";
        response.ContentLength64 = bytes.LongLength;
        await response.OutputStream.WriteAsync(bytes);
    }

    private async Task ServeWebsiteFileAsync(HttpListenerContext context, string webRoot, Uri requestUri)
    {
        if (context.Request.HttpMethod is not ("GET" or "HEAD"))
        {
            context.Response.Headers[HttpResponseHeader.Allow] = "GET, HEAD";
            await WriteErrorResponseAsync(context.Response, 405, "ไม่รองรับเมธอดนี้");
            return;
        }

        var relativePath = Uri.UnescapeDataString(requestUri.AbsolutePath.TrimStart('/'))
            .Replace('/', Path.DirectorySeparatorChar);
        if (string.IsNullOrEmpty(relativePath)) relativePath = "index.html";

        var root = Path.GetFullPath(webRoot).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var filePath = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!filePath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            await WriteErrorResponseAsync(context.Response, 403, "ไม่อนุญาตให้เข้าถึงไฟล์นี้");
            return;
        }

        if (!File.Exists(filePath))
        {
            context.Response.StatusCode = 404;
            context.Response.ContentType = "text/html; charset=utf-8";
            var notFoundPath = Path.Combine(webRoot, "404.html");
            if (File.Exists(notFoundPath))
            {
                using var notFoundFile = File.OpenRead(notFoundPath);
                context.Response.ContentLength64 = notFoundFile.Length;
                if (context.Request.HttpMethod != "HEAD")
                    await notFoundFile.CopyToAsync(context.Response.OutputStream);
            }
            return;
        }

        using var file = File.OpenRead(filePath);
        context.Response.StatusCode = 200;
        context.Response.ContentType = GetContentType(filePath);
        context.Response.ContentLength64 = file.Length;
        context.Response.Headers["Cache-Control"] = "no-cache";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (context.Request.HttpMethod != "HEAD")
            await file.CopyToAsync(context.Response.OutputStream);
    }

    private async Task ProxyApiRequestAsync(HttpListenerContext context, Uri sourceUri)
    {
        var requestOrigin = context.Request.Headers["Origin"];
        var expectedOrigin = $"http://127.0.0.1:{sourceUri.Port}";
        var method = context.Request.HttpMethod;
        if ((requestOrigin is not null
                && !requestOrigin.Equals(expectedOrigin, StringComparison.OrdinalIgnoreCase))
            || ((method is "POST" or "PUT" or "PATCH" or "DELETE")
                && !string.Equals(requestOrigin, expectedOrigin, StringComparison.OrdinalIgnoreCase)))
        {
            await WriteErrorResponseAsync(context.Response, 403, "คำขอจากแหล่งที่มาอื่นถูกปฏิเสธ");
            return;
        }

        try
        {
            var targetUri = new Uri(ApiBaseUri, sourceUri.PathAndQuery);
            using var request = new HttpRequestMessage(new HttpMethod(method), targetUri);
            CopyRequestHeader(context.Request, request, "Accept");
            CopyRequestHeader(context.Request, request, "Authorization");
            CopyRequestHeader(context.Request, request, "Cookie");
            CopyRequestHeader(context.Request, request, "If-None-Match");
            CopyRequestHeader(context.Request, request, "X-Client-Id");

            if (context.Request.HasEntityBody)
            {
                var bufferedBody = new MemoryStream();
                await context.Request.InputStream.CopyToAsync(bufferedBody);
                bufferedBody.Position = 0;
                var content = new StreamContent(bufferedBody);
                if (!string.IsNullOrEmpty(context.Request.ContentType))
                    content.Headers.TryAddWithoutValidation("Content-Type", context.Request.ContentType);
                request.Content = content;
            }

            using var response = await ApiProxy.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            await CopyApiResponseAsync(context.Response, response, method);
        }
        catch (HttpRequestException ex)
        {
            await WriteErrorResponseAsync(context.Response, 502, $"เชื่อมต่อเซิร์ฟเวอร์ไม่สำเร็จ: {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            await WriteErrorResponseAsync(context.Response, 504, "การเชื่อมต่อเซิร์ฟเวอร์ใช้เวลานานเกินไป");
        }
        catch (IOException ex)
        {
            await WriteErrorResponseAsync(context.Response, 502, $"อ่านคำขอไม่สำเร็จ: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            await WriteErrorResponseAsync(context.Response, 502, $"ประมวลผลคำขอไม่สำเร็จ: {ex.Message}");
        }
    }

    private static async Task CopyApiResponseAsync(
        HttpListenerResponse destination,
        HttpResponseMessage source,
        string requestMethod)
    {
        var body = await source.Content.ReadAsByteArrayAsync();
        destination.StatusCode = (int)source.StatusCode;
        if (!string.IsNullOrEmpty(source.Content.Headers.ContentType?.ToString()))
            destination.ContentType = source.Content.Headers.ContentType.ToString();
        if (source.Headers.Location is not null)
            destination.RedirectLocation = source.Headers.Location.ToString();

        CopyResponseHeader(source.Headers, destination, "Cache-Control");
        CopyResponseHeader(source.Headers, destination, "ETag");
        CopyResponseHeader(source.Headers, destination, "Last-Modified");
        CopyResponseHeader(source.Headers, destination, "Retry-After");
        CopyResponseHeader(source.Headers, destination, "WWW-Authenticate");
        CopyResponseHeader(source.Content.Headers, destination, "Content-Disposition");

        if (source.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            foreach (var cookie in cookies)
                destination.AppendHeader("Set-Cookie", cookie);
        }

        if (source.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.NotModified)
            return;

        destination.ContentLength64 = body.LongLength;
        if (requestMethod != "HEAD" && body.Length > 0)
            await destination.OutputStream.WriteAsync(body);
    }

    private static void CopyRequestHeader(HttpListenerRequest source, HttpRequestMessage destination, string name)
    {
        var value = source.Headers[name];
        if (!string.IsNullOrEmpty(value))
            destination.Headers.TryAddWithoutValidation(name, value);
    }

    private static void CopyResponseHeader(
        HttpHeaders source,
        HttpListenerResponse destination,
        string name)
    {
        if (source.TryGetValues(name, out var values))
            destination.Headers[name] = string.Join(", ", values);
    }

    private static async Task WriteErrorResponseAsync(HttpListenerResponse response, int statusCode, string message)
    {
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            error = "LOCAL_PROXY_FAILED",
            message,
        }));
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = body.LongLength;
        await response.OutputStream.WriteAsync(body);
    }

    private static string GetContentType(string filePath)
    {
        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".css" => "text/css; charset=utf-8",
            ".html" => "text/html; charset=utf-8",
            ".js" => "application/javascript; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".ico" => "image/x-icon",
            ".woff" => "font/woff",
            ".woff2" => "font/woff2",
            ".ttf" => "font/ttf",
            ".txt" => "text/plain; charset=utf-8",
            _ => "application/octet-stream",
        };
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
            return;

        if (uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) && uri.Port == SitePort)
            return;

        if (uri.Host.Equals(ApiBaseUri.Host, StringComparison.OrdinalIgnoreCase) || !e.IsUserInitiated)
            return;

        e.Cancel = true;
        OpenExternalLink(uri);
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https")
            OpenExternalLink(uri);
    }

    private void OnDownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        var suggestedFileName = Path.GetFileName(e.ResultFilePath);
        var extension = Path.GetExtension(suggestedFileName);
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save exported file / เลือกตำแหน่งจัดเก็บไฟล์",
            FileName = string.IsNullOrWhiteSpace(suggestedFileName) ? "IGH7021_Export" : suggestedFileName,
            Filter = "JSON files (*.json)|*.json|CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            DefaultExt = extension,
            AddExtension = !string.IsNullOrEmpty(extension),
            OverwritePrompt = true,
        };

        e.Handled = true;
        if (dialog.ShowDialog(this) is true)
            e.ResultFilePath = dialog.FileName;
        else
            e.Cancel = true;
    }

    private void OpenExternalLink(Uri uri)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri)
            {
                UseShellExecute = true,
            });
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            MessageBox.Show(this, $"เปิดลิงก์ไม่สำเร็จ: {ex.Message}", "King Legacy Stock",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ShowStartupError(string message)
    {
        StartupErrorMessage.Text = message;
        StartupErrorPanel.Visibility = Visibility.Visible;
        WebsiteView.Visibility = Visibility.Collapsed;
    }
}
