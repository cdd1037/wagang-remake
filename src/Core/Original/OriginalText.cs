using System;
using System.Text;

namespace Wagang.Original;

internal static class OriginalText
{
    internal static Encoding Gbk { get; } = CodePagesEncodingProvider.Instance.GetEncoding(936)!;

    internal static string ReadField(ReadOnlySpan<byte> field)
    {
        int end = field.IndexOf((byte)0);
        return Gbk.GetString(end < 0 ? field : field[..end]);
    }
}
