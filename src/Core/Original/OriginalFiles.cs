using System;
using System.IO;
using System.Linq;

namespace Wagang.Original;

internal static class OriginalFiles
{
    internal static string SaveDirectory(string directory) =>
        FindEntry(directory,"savedata",false) ?? throw new DirectoryNotFoundException("原版目录中未找到 savedata 文件夹。");

    internal static string Resolve(string directory,string name)
    {
        string requested = Path.Combine(directory,name);
        if (File.Exists(requested) || Path.EndsInDirectorySeparator(requested)) return requested;

        if (Path.IsPathRooted(name))
        {
            directory = Path.GetPathRoot(name)!;
            name = name[directory.Length..];
        }

        string[] parts = name.Split([Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar],StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string? entry = FindEntry(directory,parts[i],i == parts.Length-1);
            if (entry == null) return requested;
            directory = entry;
        }
        return parts.Length == 0 ? requested : directory;
    }

    private static string? FindEntry(string directory,string name,bool isFile)
    {
        string exact = Path.Combine(directory,name);
        if (isFile ? File.Exists(exact) : Directory.Exists(exact)) return exact;
        if (!Directory.Exists(directory)) return null;

        var entries = isFile ? Directory.EnumerateFiles(directory) : Directory.EnumerateDirectories(directory);
        string[] matches = entries.Where(entry => StringComparer.OrdinalIgnoreCase.Equals(Path.GetFileName(entry),name)).ToArray();
        return matches.Length switch
        {
            0 => null,
            1 => matches[0],
            _ => throw new IOException($"原版资源路径 {exact} 有多个大小写匹配项：{string.Join("、",matches)}")
        };
    }
}
