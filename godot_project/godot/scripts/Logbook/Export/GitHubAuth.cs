using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MyEngineeringLogbook.Logbook.Export;

/// <summary>
/// "Sign in with GitHub" using GitHub's device flow (the same thing the GitHub
/// CLI does): the app shows a short code, the browser opens
/// github.com/login/device, you type the code and approve, and the app
/// receives a token. The app never sees your password.
///
/// Needs the Client ID of a GitHub OAuth App with "Enable Device Flow" ticked
/// (see README). A Client ID is public, it is not a secret.
/// </summary>
public static class GitHubAuth
{
    /// <summary>
    /// Paste your OAuth App's Client ID here (README: "GitHub sign-in"), or set
    /// the LOGBOOK_GITHUB_CLIENT_ID environment variable.
    /// </summary>
    public static readonly string ClientId =
        Environment.GetEnvironmentVariable("LOGBOOK_GITHUB_CLIENT_ID") ?? "PASTE_YOUR_CLIENT_ID";

    /// <summary>"repo" lets the app write PDFs to your private repositories too.</summary>
    private const string Scope = "repo";

    /// <summary>Login pages. Tests can point this at a local fake server.</summary>
    public static string WebBase =
        Environment.GetEnvironmentVariable("LOGBOOK_GITHUB_WEB") ?? "https://github.com";

    public static bool Configured => !ClientId.StartsWith("PASTE");

    public record DeviceCode(string Code, string UserCode, string VerifyUrl, int Interval, int ExpiresIn);

    private static readonly HttpClient Http = new();

    /// <summary>Step 1: ask GitHub for a code to show the user.</summary>
    public static async Task<DeviceCode> StartAsync()
    {
        JsonElement j = await PostForm("/login/device/code", new() { ["client_id"] = ClientId, ["scope"] = Scope });
        return new DeviceCode(j.GetProperty("device_code").GetString(), j.GetProperty("user_code").GetString(),
            j.GetProperty("verification_uri").GetString(), j.GetProperty("interval").GetInt32(), j.GetProperty("expires_in").GetInt32());
    }

    /// <summary>Step 2: wait until the user approved in the browser. Returns the token.</summary>
    public static async Task<string> WaitForTokenAsync(DeviceCode d, CancellationToken cancel)
    {
        int interval = Math.Max(d.Interval, 5);
        DateTime until = DateTime.Now.AddSeconds(d.ExpiresIn);
        while (DateTime.Now < until)
        {
            await Task.Delay(interval * 1000, cancel);
            JsonElement j = await PostForm("/login/oauth/access_token", new()
            {
                ["client_id"] = ClientId,
                ["device_code"] = d.Code,
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code",
            });
            if (j.TryGetProperty("access_token", out JsonElement tok)) return tok.GetString();
            string error = j.TryGetProperty("error", out JsonElement e) ? e.GetString() : "unknown";
            switch (error)
            {
                case "authorization_pending": break;              // not approved yet: keep waiting
                case "slow_down": interval += 5; break;           // GitHub asks us to poll slower
                case "access_denied": throw new Exception("Sign-in was cancelled on GitHub.");
                case "expired_token": throw new Exception("The code expired. Try again.");
                default: throw new Exception("GitHub sign-in failed: " + error);
            }
        }
        throw new Exception("The code expired. Try again.");
    }

    private static async Task<JsonElement> PostForm(string path, Dictionary<string, string> form)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, WebBase + path) { Content = new FormUrlEncodedContent(form) };
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.UserAgent.ParseAdd("MyEngineeringLogbook/0.1");
        using HttpResponseMessage res = await Http.SendAsync(req);
        string text = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Exception($"GitHub said {(int)res.StatusCode}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
