using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace TimersApp.Desktop;

internal sealed record ReleaseFiles(string Version, Dictionary<string,string> Files);
internal sealed record UpdateChange(string Path,bool Existed);
internal sealed class UpdateJournal
{
    public string Phase {get;set;}="Prepared";
    public List<UpdateChange> Changes {get;set;}=[];
}

internal static class UpdatePackage
{
    internal const string ManifestName="update-files.json";
    internal static bool InstalledFilesValid(string root)
    {
        try
        {
            var manifest=ReadManifest(root);
            return System.Reflection.AssemblyName.GetAssemblyName(PathIn(root,"TimersApp.dll")).Version?.ToString(3)==manifest.Version
                &&Version.Parse(System.Diagnostics.FileVersionInfo.GetVersionInfo(PathIn(root,"TimersApp.exe")).FileVersion!).ToString(3)==manifest.Version
                &&manifest.Files.All(p=>Hash(PathIn(root,p.Key)).Equals(p.Value,StringComparison.OrdinalIgnoreCase));
        }catch{return false;}
    }
    internal static string Hash(string path){using var input=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(input));}
    internal static string PathIn(string root,string relative)
    {
        for(string? ancestor=Path.GetFullPath(root);ancestor is not null;ancestor=Path.GetDirectoryName(ancestor))
            if((Directory.Exists(ancestor)||File.Exists(ancestor))&&(File.GetAttributes(ancestor)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Update folders cannot be reached through links.");
        if(string.IsNullOrWhiteSpace(relative)||relative.Length>220||relative.Contains('\\')||relative.Contains(':')||relative.StartsWith('/')||relative.Split('/').Any(s=>s.Length==0||s is "." or ".."||s.EndsWith('.')||s.EndsWith(' ')||s.IndexOfAny(Path.GetInvalidFileNameChars())>=0))throw new InvalidDataException("Invalid update file path.");
        foreach(var segment in relative.Split('/'))
        {string name=segment.Split('.')[0].ToUpperInvariant();if(name is "CON" or "PRN" or "AUX" or "NUL"||System.Text.RegularExpressions.Regex.IsMatch(name,@"^(COM|LPT)[0-9]$"))throw new InvalidDataException("Reserved update file path.");}
        string fullRoot=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        string path=Path.GetFullPath(Path.Combine(fullRoot,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!path.StartsWith(fullRoot,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Update path escapes its folder.");
        for(string? parent=path;parent is not null&&parent.StartsWith(fullRoot,StringComparison.OrdinalIgnoreCase);parent=Path.GetDirectoryName(parent))
            if((File.Exists(parent)||Directory.Exists(parent))&&(File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Update paths cannot contain links.");
        if(Directory.Exists(root)&&(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Update folder cannot be a link.");
        return path;
    }
    internal static ReleaseFiles ReadManifest(string root)
    {
        string path=PathIn(root,ManifestName);if(new FileInfo(path).Length>4_000_000)throw new InvalidDataException("Update manifest is too large.");
        var manifest=JsonSerializer.Deserialize<ReleaseFiles>(File.ReadAllText(path))??throw new InvalidDataException("Missing update manifest.");
        if(!System.Version.TryParse(manifest.Version,out _)||manifest.Files is null||manifest.Files.Count is <4 or >10000)throw new InvalidDataException("Invalid update manifest.");
        var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in manifest.Files)
        {
            _=PathIn(root,entry.Key);
            if(!unique.Add(entry.Key)||entry.Key.Equals(ManifestName,StringComparison.OrdinalIgnoreCase)||!System.Text.RegularExpressions.Regex.IsMatch(entry.Value??"","^[a-fA-F0-9]{64}$"))throw new InvalidDataException("Invalid or duplicate update manifest entry.");
            string file=Path.GetFileName(entry.Key);
            if(file.StartsWith("unins",StringComparison.OrdinalIgnoreCase)||file.EndsWith(".db",StringComparison.OrdinalIgnoreCase)||file.EndsWith(".t4backup",StringComparison.OrdinalIgnoreCase)||file.EndsWith(".t4style",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Update cannot replace installer or personal data files.");
        }
        foreach(string required in new[]{"TimersApp.exe","TimersApp.dll","TimersApp.deps.json","TimersApp.runtimeconfig.json"})if(!manifest.Files.ContainsKey(required))throw new InvalidDataException("The update is missing application files.");
        return manifest;
    }
    internal static ReleaseFiles Extract(string zip,string destination,string digest,string expectedVersion)
    {
        if(!Hash(zip).Equals(digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Downloaded update checksum does not match GitHub.");
        if(Directory.Exists(destination))throw new IOException("Update staging folder already exists.");
        Directory.CreateDirectory(destination);using var archive=ZipFile.OpenRead(zip);
        if(archive.Entries.Count>12000)throw new InvalidDataException("Update contains too many files.");
        long total=0;var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in archive.Entries)
        {
            if(((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new InvalidDataException("Update contains a link.");
            string name=entry.FullName.TrimEnd('/');string target=PathIn(destination,name);
            if(!paths.Add(name))throw new InvalidDataException("Update contains duplicate file paths.");
            if(entry.FullName.EndsWith('/')){Directory.CreateDirectory(target);continue;}
            total=checked(total+entry.Length);if(total>2_000_000_000||entry.Length>600_000_000)throw new InvalidDataException("Update expands beyond its size limit.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);entry.ExtractToFile(target);
        }
        var manifest=ReadManifest(destination);
        if(manifest.Version!=expectedVersion)throw new InvalidDataException("Update package version does not match the release.");
        foreach(var entry in manifest.Files)if(!Hash(PathIn(destination,entry.Key)).Equals(entry.Value,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("An update file failed verification.");
        var files=Directory.GetFiles(destination,"*",SearchOption.AllDirectories).Select(p=>Path.GetRelativePath(destination,p).Replace('\\','/'));
        if(files.Any(p=>!p.Equals(ManifestName,StringComparison.OrdinalIgnoreCase)&&!manifest.Files.ContainsKey(p)))throw new InvalidDataException("Update contains unlisted files.");
        return manifest;
    }
    internal static void SaveJournal(string work,UpdateJournal journal)
    {
        string path=PathIn(work,"journal.json"),temp=path+".tmp";
        using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write)){JsonSerializer.Serialize(stream,journal);stream.Flush(true);}File.Move(temp,path,true);
    }
    internal static UpdateJournal Apply(string target,string stage,string work,Action? beforeReplace=null,Action<int>? afterReplace=null)
    {
        var old=ReadManifest(target);var next=ReadManifest(stage);var journal=new UpdateJournal();string backup=PathIn(work,"backup");Directory.CreateDirectory(backup);
        // Back up every file before changing any of them. Unknown files (including uninstaller data) stay untouched.
        var names=old.Files.Keys.Union(next.Files.Keys,StringComparer.OrdinalIgnoreCase).Append(ManifestName)
            .Where(name=>!File.Exists(PathIn(target,name))||!File.Exists(PathIn(stage,name))||!Hash(PathIn(target,name)).Equals(Hash(PathIn(stage,name)),StringComparison.OrdinalIgnoreCase))
            .OrderBy(name=>name==ManifestName?100:name=="TimersApp.exe"?90:name=="TimersApp.dll"?80:name=="TimersApp.Core.dll"?70:0).ToArray();
        foreach(string name in names)
        {
            string original=PathIn(target,name);bool exists=File.Exists(original);journal.Changes.Add(new(name,exists));
            if(exists){string copy=PathIn(backup,name);Directory.CreateDirectory(Path.GetDirectoryName(copy)!);File.Copy(original,copy,false);using var durable=new FileStream(copy,FileMode.Open,FileAccess.ReadWrite,FileShare.Read);durable.Flush(true);}
        }
        journal.Phase="Replacing";SaveJournal(work,journal);
        try
        {
            beforeReplace?.Invoke();
            int completed=0;foreach(string name in names)
            {
                string destination=PathIn(target,name),source=PathIn(stage,name);
                if(File.Exists(source))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);string temp=PathIn(target,name+".t4-update-"+Guid.NewGuid().ToString("N")+".tmp");
                    try{File.Copy(source,temp,false);File.Move(temp,destination,true);}finally{if(File.Exists(temp))File.Delete(temp);}
                }
                else if(File.Exists(destination))File.Delete(destination);
                afterReplace?.Invoke(++completed);
            }
            journal.Phase="Installed";SaveJournal(work,journal);return journal;
        }
        catch(Exception failure)
        {
            try{Restore(target,work,journal);}catch(Exception recovery){throw new AggregateException("Update failed and rollback is incomplete. Keep the recovery folder: "+work,failure,recovery);}
            throw;
        }
    }
    internal static void Restore(string target,string work,UpdateJournal journal)
    {
        journal.Phase="Replacing";SaveJournal(work,journal);
        var errors=new List<Exception>();
        foreach(var change in journal.Changes.AsEnumerable().Reverse())
        {
            try
            {
                string destination=PathIn(target,change.Path);
                if(change.Existed){string backup=PathIn(PathIn(work,"backup"),change.Path);if(!File.Exists(destination)||!Hash(destination).Equals(Hash(backup),StringComparison.OrdinalIgnoreCase))File.Copy(backup,destination,true);}
                else if(File.Exists(destination))File.Delete(destination);
            }catch(Exception ex){errors.Add(ex);}
        }
        if(errors.Count>0)throw new AggregateException("Some old app files could not be restored. Keep the recovery folder: "+work,errors);
        journal.Phase="RolledBack";SaveJournal(work,journal);
    }
}
