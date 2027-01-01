using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MyEngineeringLogbook.Logbook.Export;

/// <summary>
/// Commits one file to GitHub with the REST "contents" API: one request
/// creates (or updates) the file and makes the commit on the chosen branch.
/// Auth: the token from "Sign in with GitHub" (GitHubAuth.cs).
/// </summary>
public static class GitHubClient
{
    /// <summary>API address. Tests can point it at a local fake server.</summary>
    public static string ApiBase =
        Environment.GetEnvironmentVariable("LOGBOOK_GITHUB_API") ?? "https://api.github.com";

    private static readonly HttpClient Http = new();

    /// <summary>Returns the web address of the committed file.</summary>
    public static async Task<string> CommitFileAsync(AppSettings s, string pathInRepo, byte[] content, string message)
    {
        string url = UrlOf(s, pathInRepo);

        // Updating an existing file needs its current "sha"; a new file does not.
        string sha = (await FindAsync(s, pathInRepo))?.Sha;
        var body = new
        {
            message,
            content = Convert.ToBase64String(content),
            branch = s.Branch,
            sha,
        };
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
        using HttpRequestMessage req = Request(HttpMethod.Put, url, s);
        req.Content = new StringContent(json, Encoding.UTF8, "application/json");
        using HttpResponseMessage res = await Http.SendAsync(req);
        string text = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode)
            throw new Exception($"GitHub said {(int)res.StatusCode}: {Message(text)}");

        using JsonDocument doc = JsonDocument.Parse(text);
        return doc.RootElement.GetProperty("content").GetProperty("html_url").GetString();
    }

    /// <summary>The signed-in user's login name (also checks that the token works).</summary>
    public static async Task<string> UserLoginAsync(AppSettings s) =>
        (await GetJson($"{ApiBase}/user", s)).GetProperty("login").GetString();

    /// <summary>Repositories you can push to, most recently used first ("owner/name").</summary>
    public static async Task<List<string>> RepositoriesAsync(AppSettings s)
    {
        var list = new List<string>();
        foreach (JsonElement r in (await GetJson($"{ApiBase}/user/repos?per_page=100&sort=pushed", s)).EnumerateArray())
            if (r.GetProperty("permissions").GetProperty("push").GetBoolean())
                list.Add(r.GetProperty("full_name").GetString());
        return list;
    }

    /// <summary>Branch names of one repository, default branch first.</summary>
    public static async Task<List<string>> BranchesAsync(AppSettings s, string repo)
    {
        string main = (await GetJson($"{ApiBase}/repos/{repo}", s)).GetProperty("default_branch").GetString();
        var list = new List<string> { main };
        foreach (JsonElement b in (await GetJson($"{ApiBase}/repos/{repo}/branches?per_page=100", s)).EnumerateArray())
            if (b.GetProperty("name").GetString() is { } n && n != main) list.Add(n);
        return list;
    }

    private static async Task<JsonElement> GetJson(string url, AppSettings s)
    {
        using HttpRequestMessage req = Request(HttpMethod.Get, url, s);
        using HttpResponseMessage res = await Http.SendAsync(req);
        string text = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode)
            throw new Exception($"GitHub said {(int)res.StatusCode}: {Message(text)}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static string UrlOf(AppSettings s, string pathInRepo) => $"{ApiBase}/repos/{s.Repo}/contents/{Uri.EscapeDataString(pathInRepo).Replace("%2F", "/")}";

    public record RepoFile(string Sha, string Url, long Size);

    /// <summary>A file of the repository, or null if it is not there.</summary>
    public static async Task<RepoFile> FindAsync(AppSettings s, string pathInRepo)
    {
        using HttpRequestMessage req = Request(HttpMethod.Get, $"{UrlOf(s, pathInRepo)}?ref={Uri.EscapeDataString(s.Branch)}", s);
        using HttpResponseMessage res = await Http.SendAsync(req);
        if (res.StatusCode == HttpStatusCode.NotFound) return null;
        if (!res.IsSuccessStatusCode)
            throw new Exception($"GitHub said {(int)res.StatusCode}: {Message(await res.Content.ReadAsStringAsync())}");
        using JsonDocument doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        JsonElement f = doc.RootElement;
        return new RepoFile(f.GetProperty("sha").GetString(), f.GetProperty("html_url").GetString(), f.TryGetProperty("size", out JsonElement size) ? size.GetInt64() : -1);
    }

    private static HttpRequestMessage Request(HttpMethod m, string url, AppSettings s)
    {
        var req = new HttpRequestMessage(m, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s.GitHubToken);
        req.Headers.UserAgent.ParseAdd("MyEngineeringLogbook/0.1");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        req.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        return req;
    }

    private static string Message(string json)
    {
        try { using JsonDocument d = JsonDocument.Parse(json); return d.RootElement.GetProperty("message").GetString(); }
        catch { return json.Length > 200 ? json[..200] : json; }
    }
}
