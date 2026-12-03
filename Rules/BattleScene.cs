using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Wagang.Rules;

internal enum SceneOp
{
    Say, Reveal, Revive, Move, Retire, Face, Focus, SetAi, SetFlag, ClearFlag, TurnLimit,
    Conditions, Goal, Mark, FlashArea, Choice, Victory, Reward, RestoreParty, ResultBonus, Spoils,
    AddVariable, Chronicle
}

internal sealed record SceneStep(SceneOp Kind, int Person = -1, int X = -1, int Y = -1,
    int Value = 0, string Text = "");

// The offsets belong to the shipped S_00. Validate the opcode and each argument tag before use.
internal sealed class SceneReader : IDisposable
{
    private readonly BinaryReader file;
    public SceneReader(string directory)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        file = new BinaryReader(File.OpenRead(Path.Combine(directory, "S_00.wagan")));
        if (!file.ReadBytes(4).AsSpan().SequenceEqual("EEX\0"u8))
        {
            file.Dispose();
            throw new InvalidDataException("S_00.wagan 缺少 EEX 文件头。");
        }
    }

    public int[] Words(int offset, int opcode, params int[] tags)
    {
        file.BaseStream.Position = offset;
        Expect(opcode);
        var values = new int[tags.Length];
        for (int i = 0; i < tags.Length; i++)
        {
            Expect(tags[i]);
            values[i] = tags[i] == 4 ? file.ReadInt32() : file.ReadUInt16();
        }
        return values;
    }

    public string Text(int offset, int opcode)
    {
        file.BaseStream.Position = offset;
        Expect(opcode);
        Expect(5);
        var bytes = new List<byte>();
        for (byte b = file.ReadByte(); b != 0; b = file.ReadByte()) bytes.Add(b);
        return Encoding.GetEncoding(936).GetString(bytes.ToArray());
    }

    private void Expect(int word)
    {
        if (file.ReadUInt16() != word)
            throw new InvalidDataException($"S_00.wagan 指令格式不符，位置 0x{file.BaseStream.Position-2:X}。");
    }

    public void Dispose() => file.Dispose();
}
