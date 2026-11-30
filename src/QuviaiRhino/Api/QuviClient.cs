using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Quviai.Rhino.Api
{
    /// <summary>Progress of a queued QUVIAI task.</summary>
    public sealed class TaskProgress
    {
        public string Status { get; init; } = "";
        public int QueuePosition { get; init; }
        public double? Percent { get; init; }
        public string? Eta { get; init; }
    }

    /// <summary>
    /// Minimal QUVIAI API client (JWT auth with automatic refresh, render, 3D object, polling).
    /// Mirrors the public QUVIAI Python SDK. No secrets are stored in code: the client key below is a
    /// public client identifier, not a credential.
    /// </summary>
    public sealed class QuviClient : IDisposable
    {
        public const string DefaultBaseUrl = "https://quvi.ai";
        private const string PolicyCode = "CONTENT_POLICY_VIOLATION";
        private const string PolicyMessage = "This request was blocked by our content policy. Please change the prompt or image.";

        // Public client identifier used by the QUVIAI backend to route plugin requests (not a secret).
        public const string ClientKey = "quvi_dev_NELiELVUdoN3ATPxaw3fPTjEgNDXNTF1";

        private static readonly HttpClient Http = CreateHttp();
        private readonly string _baseUrl;
        private readonly object _lock = new object();
        private string? _access;
        private string? _refresh;

        /// <summary>Raised when tokens change (login or refresh) so the caller can persist them.</summary>
        public event Action<string?, string?>? TokensChanged;

        public QuviClient(string? baseUrl = null, string? accessToken = null, string? refreshToken = null)
        {
            _baseUrl = ValidateBaseUrl(string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl!.Trim());
            _access = string.IsNullOrEmpty(accessToken) ? null : accessToken;
            _refresh = string.IsNullOrEmpty(refreshToken) ? null : refreshToken;
        }

        public bool IsLoggedIn => _access != null;
        public string? AccessToken => _access;
        public string? RefreshToken => _refresh;
        public string BaseUrl => _baseUrl;

        private static HttpClient CreateHttp()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent());
            return h;
        }

        /// <summary>Own User-Agent so the backend can tell Rhino traffic apart (never contains mobile tokens).</summary>
        public static string UserAgent()
        {
            var ver = typeof(QuviClient).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
            var os = OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsWindows() ? "Windows" : "Other";
            return $"QUVIAI-Rhino/{ver} (Rhino; {os})";
        }

        private static string ValidateBaseUrl(string url)
        {
            url = url.TrimEnd('/');
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u))
                throw new QuviException("Invalid server address.");
            var local = u.Host == "localhost" || u.Host == "127.0.0.1" || u.Host == "::1";
            if (u.Scheme != "https" && !(local && u.Scheme == "http"))
                throw new QuviException("The server address must use HTTPS.");
            return url;
        }

        // ------------------------------------------------------------------ auth

        public async Task LoginAsync(string email, string password, CancellationToken ct = default)
        {
            var data = await SendAsync(HttpMethod.Post, "/auth/jwt/create/",
                new JsonObject { ["email"] = email, ["password"] = password }, auth: false, ct: ct).ConfigureAwait(false);
            SetTokens(Str(data, "access"), Str(data, "refresh"));
        }

        /// <summary>Exchange a Google authorization code (desktop loopback flow) for QUVIAI tokens.</summary>
        public async Task LoginWithGoogleCodeAsync(string code, string redirectUri, CancellationToken ct = default)
        {
            var data = await SendAsync(HttpMethod.Post, "/api/auth/google/native/",
                new JsonObject { ["code"] = code, ["redirect_uri"] = redirectUri, ["client_type"] = "android" },
                auth: false, ct: ct).ConfigureAwait(false);
            SetTokens(Str(data, "access"), Str(data, "refresh"));
        }

        public void Logout() => SetTokens(null, null);

        private void SetTokens(string? access, string? refresh)
        {
            lock (_lock)
            {
                if (access != null && string.IsNullOrEmpty(access))
                    throw new QuviException("Login failed: no token received.");
                _access = access;
                if (refresh != null || access == null) _refresh = refresh;
            }
            TokensChanged?.Invoke(_access, _refresh);
        }

        private async Task<bool> TryRefreshAsync(CancellationToken ct)
        {
            var refresh = _refresh;
            if (string.IsNullOrEmpty(refresh)) return false;
            try
            {
                var data = await SendAsync(HttpMethod.Post, "/auth/jwt/refresh/",
                    new JsonObject { ["refresh"] = refresh }, auth: false, ct: ct).ConfigureAwait(false);
                var access = Str(data, "access");
                if (string.IsNullOrEmpty(access)) return false;
                SetTokens(access, Str(data, "refresh") ?? refresh);
                return true;
            }
            catch (QuviException)
            {
                return false;
            }
        }

        // ------------------------------------------------------------------ account

        /// <summary>Current credit balance (-1 if unknown).</summary>
        public async Task<int> GetCreditsAsync(CancellationToken ct = default) =>
            (await GetAccountAsync(ct).ConfigureAwait(false)).Credits;

        /// <summary>Email and credit balance of the logged-in user.</summary>
        public async Task<(string? Email, int Credits)> GetAccountAsync(CancellationToken ct = default)
        {
            var data = await SendAsync(HttpMethod.Get, "/api/user-data/", null, ct: ct).ConfigureAwait(false);
            var credits = Int(data, "credit") ?? -1;
            return (Str(data, "email"), credits);
        }

        /// <summary>
        /// Public per-operation credit costs (render, 3d) from /api/operations/credit-costs/.
        /// Returns null on any problem so callers can fall back to defaults.
        /// </summary>
        public async Task<(int Render, int Object3D)?> GetCostsAsync(CancellationToken ct = default)
        {
            try
            {
                var data = await SendAsync(HttpMethod.Get, "/api/operations/credit-costs/", null, auth: false, ct: ct, timeoutSeconds: 15).ConfigureAwait(false);
                var ops = data?["operations"] as JsonObject;
                var render = Int(ops?["render"], "credits");
                var obj = Int(ops?["3d"], "credits");
                if (render == null || obj == null) return null;
                return (render.Value, obj.Value);
            }
            catch (QuviException)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------ generation

        /// <summary>Submit a render of the captured view (raw base64 image). Returns the task id.</summary>
        public async Task<string> SubmitRenderAsync(RenderRequest r, CancellationToken ct = default)
        {
            var body = new JsonObject { ["prompt"] = r.Prompt ?? "", ["style"] = r.Style ?? "no style" };
            if (!string.IsNullOrEmpty(r.DayTime)) body["dayTime"] = r.DayTime;
            if (!string.IsNullOrEmpty(r.Weather)) body["weather"] = r.Weather;
            if (!string.IsNullOrEmpty(r.RenderType)) body["renderType"] = r.RenderType;
            body["image"] = r.ImageBase64;
            var data = await SendAsync(HttpMethod.Post, "/api/render-td/", body, ct: ct).ConfigureAwait(false);
            return Str(data, "task_id") ?? throw new QuviException("The server did not return a task id.");
        }

        /// <summary>Submit a 3D object generation from a prompt or an image. Returns the task id.</summary>
        public async Task<string> SubmitObjectAsync(string? prompt, string? imageBase64, CancellationToken ct = default)
        {
            var body = new JsonObject();
            if (!string.IsNullOrEmpty(imageBase64)) body["image"] = imageBase64;
            else body["prompt"] = prompt ?? "";
            var data = await SendAsync(HttpMethod.Post, "/api/td-object/", body, ct: ct).ConfigureAwait(false);
            return Str(data, "task_id") ?? throw new QuviException("The server did not return a task id.");
        }

        /// <summary>Poll until the task completes; returns the "result" node.</summary>
        public async Task<JsonNode?> WaitAsync(string taskId, IProgress<TaskProgress>? progress,
                                               TimeSpan timeout, CancellationToken ct = default)
        {
            var deadline = DateTime.UtcNow + timeout;
            var networkErrors = 0;
            while (DateTime.UtcNow < deadline)
            {
                ct.ThrowIfCancellationRequested();
                JsonNode? resp;
                try
                {
                    // A failed task is reported with HTTP 500/400 and a JSON body (status "failed" or a policy code).
                    resp = await SendAsync(HttpMethod.Post, "/api/check-queue-status/",
                        new JsonObject { ["task_id"] = taskId }, ct: ct, timeoutSeconds: 20, jsonOnError: true).ConfigureAwait(false);
                    networkErrors = 0;
                }
                catch (QuviNetworkException)
                {
                    if (++networkErrors > 10) throw;
                    await Task.Delay(2000, ct).ConfigureAwait(false);
                    continue;
                }

                if (Str(resp, "code") == PolicyCode || Str(resp, "error_code") == PolicyCode)
                    throw new QuviException(PolicyMessage);
                var status = Str(resp, "status") ?? "unknown";
                var eta = resp?["eta"] as JsonObject;
                progress?.Report(new TaskProgress
                {
                    Status = status,
                    QueuePosition = Int(resp, "queue_position") ?? Int(resp, "position") ?? 0,
                    Percent = eta?["progress_percentage"] is JsonNode p && double.TryParse(p.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : (double?)null,
                    Eta = eta?["eta_formatted"]?.ToString(),
                });
                if (status == "completed") return resp?["result"];
                if (status == "failed")
                    throw new QuviException(Str(resp, "error") ?? "The task failed. Any credits used were refunded.");
                if (status == "not_found")
                    throw new QuviException("The task could not be found. Please try again.");
                await Task.Delay(2000, ct).ConfigureAwait(false);
            }
            throw new QuviException("The task did not finish in time. Please try again.");
        }

        /// <summary>First output (URL or base64) from a completed result, using the same keys as the web app.</summary>
        public static string? FirstOutput(JsonNode? result)
        {
            if (result == null) return null;
            if (result is JsonArray arr)
            {
                foreach (var v in arr) if (v is JsonValue jv && jv.TryGetValue<string>(out var s) && s.Length > 0) return s;
                return null;
            }
            if (result is JsonValue val && val.TryGetValue<string>(out var single)) return single;
            if (result is JsonObject obj)
            {
                foreach (var key in new[] { "urls", "images", "image", "url", "file_url", "result_url", "download_url", "model_url", "model", "file", "object" })
                {
                    var n = obj[key];
                    if (n is JsonArray a)
                    {
                        foreach (var v in a) if (v is JsonValue jv && jv.TryGetValue<string>(out var s) && s.Length > 0) return s;
                    }
                    else if (n is JsonValue jv2 && jv2.TryGetValue<string>(out var s2) && s2.Length > 0) return s2;
                }
                if (obj["result"] is JsonNode nested) return FirstOutput(nested);
            }
            return null;
        }

        /// <summary>Bytes for an output that is either a URL or (data-URI) base64.</summary>
        public async Task<byte[]> GetOutputBytesAsync(string output, CancellationToken ct = default)
        {
            if (output.StartsWith("//")) output = "https:" + output;
            if (output.StartsWith("http://") || output.StartsWith("https://"))
            {
                using var resp = await Http.GetAsync(output, ct).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) throw new QuviException($"Download failed (HTTP {(int)resp.StatusCode}).");
                return await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            }
            return DecodeBase64(output);
        }

        /// <summary>Authenticated fallback download for 3D objects.</summary>
        public async Task<byte[]> DownloadObjectAsync(string taskId, CancellationToken ct = default)
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, _baseUrl + "/api/3d-objects/download/?task_id=" + Uri.EscapeDataString(taskId));
                AddHeaders(req, auth: true);
                using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
                if (resp.StatusCode == HttpStatusCode.Unauthorized && attempt == 0 && await TryRefreshAsync(ct).ConfigureAwait(false))
                    continue;
                if (!resp.IsSuccessStatusCode) throw new QuviException($"Download failed (HTTP {(int)resp.StatusCode}).");
                return await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            }
            throw new QuviAuthException("Session expired. Please log in again.");
        }

        public static byte[] DecodeBase64(string b64)
        {
            var i = b64.IndexOf("base64,", StringComparison.Ordinal);
            if (b64.StartsWith("data:") && i > 0) b64 = b64.Substring(i + 7);
            b64 = b64.Trim().Replace('-', '+').Replace('_', '/').TrimEnd('=');
            b64 += new string('=', (4 - b64.Length % 4) % 4);
            return Convert.FromBase64String(b64);
        }

        // ------------------------------------------------------------------ transport

        private void AddHeaders(HttpRequestMessage req, bool auth)
        {
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Headers.TryAddWithoutValidation("X-API-Key", ClientKey);
            if (auth && _access != null)
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _access);
        }

        private async Task<JsonNode?> SendAsync(HttpMethod method, string path, JsonNode? body, bool auth = true,
                                                CancellationToken ct = default, int timeoutSeconds = 120,
                                                bool jsonOnError = false)
        {
            if (auth && _access == null) throw new QuviAuthException("Not logged in.");
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var req = new HttpRequestMessage(method, _baseUrl + path);
                AddHeaders(req, auth);
                if (body != null)
                    req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                HttpResponseMessage resp;
                try
                {
                    resp = await Http.SendAsync(req, cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    throw new QuviNetworkException("QUVIAI did not respond in time. Check your internet connection and try again.");
                }
                catch (HttpRequestException)
                {
                    throw new QuviNetworkException("Could not reach QUVIAI. Check your internet connection and try again.");
                }

                using (resp)
                {
                    var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    if (resp.StatusCode == HttpStatusCode.Unauthorized && auth && attempt == 0
                        && await TryRefreshAsync(ct).ConfigureAwait(false))
                        continue;
                    if (resp.IsSuccessStatusCode)
                    {
                        if (string.IsNullOrWhiteSpace(text)) return null;
                        try { return JsonNode.Parse(text); }
                        catch (JsonException) { throw new QuviException("Unexpected response from the server."); }
                    }
                    if (jsonOnError && (int)resp.StatusCode != 401 && (int)resp.StatusCode != 403)
                    {
                        try
                        {
                            var errBody = JsonNode.Parse(text);
                            if (errBody is JsonObject eo && (eo["status"] != null || eo["code"] != null || eo["error_code"] != null))
                                return errBody;
                        }
                        catch (JsonException) { }
                    }
                    throw ErrorFor((int)resp.StatusCode, text, auth);
                }
            }
            throw new QuviAuthException("Session expired. Please log in again.");
        }

        private static QuviException ErrorFor(int status, string text, bool auth)
        {
            JsonNode? body = null;
            try { body = string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text); } catch (JsonException) { }
            var message = Str(body, "error") ?? Str(body, "detail") ?? Str(body, "message")
                          ?? (body?["non_field_errors"] is JsonArray nf && nf.Count > 0 ? nf[0]?.ToString() : null)
                          ?? $"HTTP {status}";
            var lower = message.ToLowerInvariant();
            if (Str(body, "code") == PolicyCode || Str(body, "error_code") == PolicyCode) return new QuviException(PolicyMessage);
            if (status == 401 || status == 403)
                return auth ? new QuviAuthException("Session expired. Please log in again.")
                            : new QuviException(status == 401 ? "Incorrect email or password." : message);
            if (status == 429) return new QuviException("Too many requests. Please wait a moment and try again.");
            if (status == 402 || lower.Contains("credit")) return new QuviException("Not enough credits. You can top up at quvi.ai.");
            if (lower.Contains("moderation") || lower.Contains("content policy") || lower.Contains("not allowed"))
                return new QuviException(PolicyMessage);
            if (status >= 500) return new QuviException("QUVIAI is temporarily unavailable. Please try again shortly.");
            return new QuviException(message);
        }

        private static string? Str(JsonNode? n, string key)
        {
            if (n is not JsonObject o || o[key] is not JsonNode v) return null;
            return v is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : v.ToString();
        }

        private static int? Int(JsonNode? n, string key)
        {
            if (n is not JsonObject o || o[key] is not JsonNode v) return null;
            return int.TryParse(v.ToString(), out var i) ? i : (int?)null;
        }

        public void Dispose() { }
    }

    public sealed class RenderRequest
    {
        public string? Prompt { get; set; }
        public string? Style { get; set; }
        public string? RenderType { get; set; }
        public string? DayTime { get; set; }
        public string? Weather { get; set; }
        public string ImageBase64 { get; set; } = "";
    }

    public class QuviException : Exception
    {
        public QuviException(string message) : base(message) { }
    }

    public sealed class QuviAuthException : QuviException
    {
        public QuviAuthException(string message) : base(message) { }
    }

    public sealed class QuviNetworkException : QuviException
    {
        public QuviNetworkException(string message) : base(message) { }
    }
}
