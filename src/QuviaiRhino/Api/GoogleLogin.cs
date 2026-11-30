using System;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Quviai.Rhino.Api
{
    /// <summary>
    /// Google sign-in for desktop apps: opens the browser, receives the authorization code on a
    /// localhost loopback address and exchanges it with the QUVIAI backend. The client id is public
    /// (it identifies the QUVIAI app to Google); the secret stays on the QUVIAI server.
    /// </summary>
    public static class GoogleLogin
    {
        public const string ClientId = "200337983560-h4e25beo1p0vh56peq52qo1fd9tnoaom.apps.googleusercontent.com";
        public const int Port = 8765;
        public static readonly string RedirectUri = $"http://localhost:{Port}";

        public static async Task LoginAsync(QuviClient client, CancellationToken ct)
        {
            var state = Guid.NewGuid().ToString("N");
            var url = "https://accounts.google.com/o/oauth2/v2/auth"
                      + "?client_id=" + Uri.EscapeDataString(ClientId)
                      + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri)
                      + "&response_type=code&scope=" + Uri.EscapeDataString("email profile")
                      + "&access_type=offline&prompt=select_account"
                      + "&state=" + state;

            using var listener = new HttpListener();
            listener.Prefixes.Add(RedirectUri + "/");
            try
            {
                listener.Start();
            }
            catch (HttpListenerException)
            {
                throw new QuviException($"Port {Port} is in use (another QUVIAI plugin may be waiting for a login). Close it and try again.");
            }

            OpenBrowser(url);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            string? code = null, error = null;
            while (code == null && error == null)
            {
                var getContext = listener.GetContextAsync();
                var done = await Task.WhenAny(getContext, Task.Delay(Timeout.Infinite, timeout.Token)).ConfigureAwait(false);
                if (done != getContext)
                    throw new QuviException("Google login timed out. Please try again.");
                var ctx = await getContext.ConfigureAwait(false);
                var q = ctx.Request.QueryString;
                if (q["state"] != state && q["code"] == null && q["error"] == null)
                {
                    Respond(ctx, 404, "Not found");     // e.g. favicon request
                    continue;
                }
                if (q["state"] != state)
                {
                    Respond(ctx, 400, "Login could not be verified. Please try again from Rhino.");
                    error = "state mismatch";
                    break;
                }
                code = q["code"];
                error = q["error"];
                Respond(ctx, 200, code != null
                    ? "Login successful. You can close this tab and return to Rhino."
                    : "Login was cancelled. You can close this tab.");
            }
            listener.Stop();

            if (code == null)
                throw new QuviException("Google login failed: " + (error ?? "no code received"));
            await client.LoginWithGoogleCodeAsync(code, RedirectUri, ct).ConfigureAwait(false);
        }

        private static void Respond(HttpListenerContext ctx, int status, string message)
        {
            var html = "<!doctype html><meta charset=\"utf-8\"><title>QUVIAI</title>"
                       + "<body style=\"font-family:sans-serif;text-align:center;padding-top:15vh\"><h2>"
                       + WebUtility.HtmlEncode(message) + "</h2></body>";
            var bytes = Encoding.UTF8.GetBytes(html);
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "text/html; charset=utf-8";
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.Close();
        }

        public static void OpenBrowser(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
                if (OperatingSystem.IsMacOS()) Process.Start("open", url);
                else throw;
            }
        }
    }
}
