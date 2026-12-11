using System.Linq;
using Godot;

namespace Wagang.Game;

internal static class UserData
{
    internal static bool IsEditor { get; } = OS.HasFeature("editor");
    internal static bool IsBattleTest { get; } = IsEditor && OS.GetCmdlineUserArgs().Contains("--battle-test");
    internal static string Root { get; } = IsBattleTest ? "user://battle-test" : IsEditor ? "user://" :
        OS.GetExecutablePath().GetBaseDir().PathJoin("userdata");

    internal static string GetPath(string name) => Root.PathJoin(name);

    internal static void EnsureDirectory()
    {
        if ((!IsEditor || IsBattleTest) && DirAccess.MakeDirRecursiveAbsolute(Root) != Error.Ok)
            GD.PushWarning($"无法创建游戏数据目录：{Root}");
    }
}
