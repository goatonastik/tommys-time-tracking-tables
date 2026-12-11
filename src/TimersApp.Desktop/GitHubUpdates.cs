using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace TimersApp.Desktop;

internal sealed record GitHubRelease(string Version,string Tag,string Url,string Sha256,long Size);
internal static class GitHubUpdates
{
    internal const string Repository="goatonastik/tommys-time-tracking-tables";
    internal const string ZipName="Tommys-Time-Tracking-Tables-win-x64.zip";
    internal static readonly HttpClient Client=CreateClient();
    private static HttpClient CreateClient(){var client=new HttpClient{Timeout=TimeSpan.FromMinutes(5)};client.DefaultRequestHeaders.UserAgent.ParseAdd("Tommys-Time-Tracking-Tables-Updater/0.8.0");client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));return client;}
    internal static Version? TagVersion(string tag)
    {
        var match=System.Text.RegularExpressions.Regex.Match(tag,@"^v?(\d+\.\d+\.\d+)(?:-preview(?:\.\d+)?)?$",System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        return match.Success&&Version.TryParse(match.Groups[1].Value,out var version)?version:null;
    }
    internal static GitHubRelease? Parse(string json,Version installed)
    {
        using var document=JsonDocument.Parse(json);GitHubRelease? best=null;
        foreach(var release in document.RootElement.EnumerateArray())
        {
            if(release.GetProperty("draft").GetBoolean())continue;
            // Preview builds are intentional for this pre-1.0 app. Stable installs after 1.0 use stable releases only.
            if(installed.Major>=1&&release.GetProperty("prerelease").GetBoolean())continue;
            string tag=release.GetProperty("tag_name").GetString()??"";var version=TagVersion(tag);
            if(version is null||version<=installed||(best is not null&&version<=Version.Parse(best.Version)))continue;
            foreach(var asset in release.GetProperty("assets").EnumerateArray())
            {
                if(asset.GetProperty("name").GetString()!=ZipName)continue;
                string url=asset.GetProperty("browser_download_url").GetString()??"",digest=asset.TryGetProperty("digest",out var d)?d.GetString()??"":"";
                string expected=$"https://github.com/{Repository}/releases/download/{tag}/{ZipName}";
                long size=asset.GetProperty("size").GetInt64();
                if(url!=expected||!System.Text.RegularExpressions.Regex.IsMatch(digest,"^sha256:[A-Fa-f0-9]{64}$")||size is <1 or >600_000_000)throw new InvalidDataException("The newer GitHub release lacks a valid Windows package/checksum.");
                best=new(version.ToString(3),tag,url,digest[7..],size);
            }
        }
        return best;
    }
    internal static async Task<GitHubRelease?> Check(Version installed,CancellationToken cancel=default)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);deadline.CancelAfter(TimeSpan.FromMinutes(1));cancel=deadline.Token;
        using var response=await Client.GetAsync($"https://api.github.com/repos/{Repository}/releases?per_page=100",HttpCompletionOption.ResponseHeadersRead,cancel);response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength>4_000_000)throw new InvalidDataException("GitHub release response is too large.");
        using var input=await response.Content.ReadAsStreamAsync(cancel);using var memory=new MemoryStream();var buffer=new byte[32768];int read;
        while((read=await input.ReadAsync(buffer,cancel))>0){if(memory.Length+read>4_000_000)throw new InvalidDataException("GitHub release response is too large.");memory.Write(buffer,0,read);}
        return Parse(System.Text.Encoding.UTF8.GetString(memory.ToArray()),installed);
    }
    internal static async Task Download(GitHubRelease release,string path,IProgress<string> progress,CancellationToken cancel)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);deadline.CancelAfter(TimeSpan.FromSeconds(60));cancel=deadline.Token;
        string expected=$"https://github.com/{Repository}/releases/download/{release.Tag}/{ZipName}";
        if(release.Url!=expected||TagVersion(release.Tag)?.ToString(3)!=release.Version)throw new InvalidDataException("Invalid update download URL.");
        using var response=await Client.GetAsync(release.Url,HttpCompletionOption.ResponseHeadersRead,cancel);response.EnsureSuccessStatusCode();
        using var input=await response.Content.ReadAsStreamAsync(cancel);using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write);var buffer=new byte[65536];long received=0;int read;
        while((read=await input.ReadAsync(buffer,cancel))>0){deadline.CancelAfter(TimeSpan.FromSeconds(60));received+=read;if(received>release.Size||received>600_000_000)throw new InvalidDataException("Downloaded update exceeds its expected size.");await file.WriteAsync(buffer.AsMemory(0,read),cancel);progress.Report($"Downloading update… {received*100/release.Size}%");}
        if(received!=release.Size)throw new InvalidDataException("Update download is incomplete.");await file.FlushAsync(cancel);
    }
}


