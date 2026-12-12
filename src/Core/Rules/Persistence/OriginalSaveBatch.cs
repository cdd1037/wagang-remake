using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed record OriginalImportResult(int Imported,(int Treasures,int Endings)? Added,List<string> Errors);

internal sealed class OriginalSaveBatch
{
    private readonly (FileInfo Source,string Id,ImportTarget Target)[] slots;
    private readonly string originalRecord;
    private readonly ImportTarget system;
    internal int Count => slots.Length;
    internal int Conflicts => slots.Count(slot => slot.Target.Exists);
    internal bool IncludesQuickSave => slots.Any(slot => slot.Id == "00");
    internal bool HasRecords { get; }

    internal OriginalSaveBatch(string source,string userRoot)
    {
        string folder = Path.Combine(userRoot,"saves");
        slots = new DirectoryInfo(source).EnumerateFiles()
            .Where(file => OriginalSave.IsMainFile(file.Name))
            .Select(file => (Source:file,Id:file.Name.Substring(2,2)))
            .OrderBy(slot => slot.Id)
            .Select(slot => (slot.Source,slot.Id,new ImportTarget(SaveSlots.SlotPath(folder,int.Parse(slot.Id)))))
            .ToArray();
        if (slots.DistinctBy(slot => slot.Id).Count() != Count)
            throw new InvalidDataException("原版存档目录有重复的同号主档，请先检查大小写。");
        originalRecord = OriginalFiles.Resolve(source,"Niuniu.wa");
        HasRecords = File.Exists(originalRecord);
        system = new(Path.Combine(userRoot,"Niuniu.wa"));
        if (Count == 0 && !HasRecords) throw new InvalidDataException("原版 savedata 目录中没有存档或系统记录。");
    }

    internal OriginalImportResult Run(string directory,IProgress<int>? progress = null)
    {
        var errors = new List<string>();
        int imported = 0;
        foreach (var (source,id,target) in slots)
        {
            try
            {
                CampaignSession.ConvertOriginalSave(directory,new(source.FullName),target,source.LastWriteTimeUtc);
                imported++;
            }
            catch (Exception ex) when (IsImportError(ex)) { errors.Add($"No.{id}  {ex.Message}"); }
            progress?.Report(imported+errors.Count);
        }

        (int Treasures,int Endings)? added = null;
        if (HasRecords)
        {
            try
            {
                var merged = new SystemRecordFile(system.Path).MergeOriginal(originalRecord,new OriginalData(directory).Items);
                if (merged.Treasures+merged.Endings > 0)
                    system.Publish(temp => File.WriteAllBytes(temp,merged.Bytes));
                added = (merged.Treasures,merged.Endings);
            }
            catch (Exception ex) when (IsImportError(ex))
            {
                errors.Add($"Niuniu.wa  {ex.Message}");
            }
        }
        return new(imported,added,errors);
    }

    private static bool IsImportError(Exception error) => error is IOException or InvalidDataException
        or UnauthorizedAccessException or InvalidOperationException or ArgumentException or OverflowException
        or IndexOutOfRangeException or KeyNotFoundException;
}

// Only replace files present at confirmation, after validating the new contents in the same directory.
internal sealed class ImportTarget
{
    private readonly DateTime? modified;
    internal string Path { get; }
    internal bool Exists => modified.HasValue;

    internal ImportTarget(string path)
    {
        var file = new FileInfo(path);
        Path = file.FullName;
        modified = file.Exists ? file.LastWriteTimeUtc : null;
    }

    internal void Publish(Action<string> write)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        string temp = Path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            write(temp);
            if (Exists && File.GetLastWriteTimeUtc(Path) != modified)
                throw new IOException("确认后目标文件已改变，未覆盖。");
            File.Move(temp,Path,Exists);
        }
        finally { File.Delete(temp); }
    }
}
