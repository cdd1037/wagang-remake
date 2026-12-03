using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class Battlefield
{
    private AftermathScene? storyScene;
    private bool fastStory;

    private Texture2D? StoryFace(int person)
    {
        if (storyScene == null || person < 0) return null;
        return FaceTexture(OfficerRecords.Portrait(person,storyScene.Face(person)));
    }

    private async Task ContinueStory()
    {
        var battle = game!;
        bool minimap = smallWindow.Visible;
        try
        {
            storyScene = battle.BeginStory(directory);
            smallWindow.Hide();
            officerWindow?.Hide();
            board.BeginStoryView(directory);
            int answer = 0;
            var walks = new List<EexInstruction>();
            async Task Walk()
            {
                if (walks.Count == 0) return;
                await board.WalkFigures(walks,() => fastStory);
                walks.Clear();
            }
            foreach (var op in storyScene.Play(() => answer))
            {
                if (op.Code == 0x32) { walks.Add(op); continue; }
                await Walk();
                switch (op.Code)
                {
                    case 0x12:
                        answer = await ScriptChoice(storyScene.Title,op.Text,false);
                        break;
                    case 0x6a: case 0x0f:
                        board.PlayMusic(255);
                        await Dialog(storyScene.Title,op.Code == 0x6a ? "游戏结束" : "全剧终");
                        break;
                    case 0x3d:
                        if (!fastStory) await Dialog("获得道具",$"得到了{battle.ItemName(op.Args[0])}！");
                        break;
                    case 0x14: case 0x15: case 0x16: case 0x69:
                        if (!fastStory) await ShowScript(storyScene.Title,op.Text);
                        break;
                    case 0x67:
                        if (!fastStory) await Dialog($"第 {op.Args[0]} 章",op.Text);
                        break;
                    case 0x3a:
                        if (!fastStory) await Dialog("路线倾向",$"{storyScene.Progress.Alignment} / 100");
                        break;
                    default: await board.StoryCommand(op,() => fastStory,StoryFace,storyScene.Graphic); break;
                }
            }
            await Walk();
            battle.FinishStory(storyScene);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            await Dialog("读取战后剧情失败",ex.Message);
        }
        finally
        {
            storyScene = null;
            fastStory = false;
            board.EndStoryView();
            if (minimap) OpenMinimap();
        }
    }
}
