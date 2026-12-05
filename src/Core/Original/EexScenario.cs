using System;
using System.IO;
using System.Security.Cryptography;

namespace Wagang.Original;

internal sealed record EexScenario(int Number,byte[] Digest,EexSection[][] Scenes)
{
    // The original campaign interleaves R_00, S_00, R_01, S_01, ... by scenario number.
    internal static string FileName(int number)
    {
        if ((uint)number >= 200) throw new InvalidDataException($"剧本编号 {number} 越界。");
        return $"{((number & 1) == 0 ? 'R' : 'S')}_{number/2:D2}.wagan";
    }

    internal static EexScenario Load(string directory,int number,EexScenario? cached = null,
        Func<int,int,string,int?>? routine = null)
    {
        string file = FileName(number);
        byte[] data = File.ReadAllBytes(OriginalFiles.Resolve(directory,file));
        byte[] digest = SHA256.HashData(data);
        if (cached != null && cached.Number == number && digest.AsSpan().SequenceEqual(cached.Digest)) return cached;
        using var reader = new BinaryReader(new MemoryStream(data,false));
        try
        {
            var scenes = EexSection.ReadFile(reader,routine);
            OriginalScenarioPatches.ApplyScriptPatches(number,scenes);
            return new(number,digest,scenes);
        }
        catch (IOException e) { throw new InvalidDataException($"{file}：{e.Message}",e); }
        catch (InvalidDataException e) { throw new InvalidDataException($"{file}：{e.Message}",e); }
    }
}
