using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

public partial class BattleBoard
{
    private const int MovieScreen = -1;
    private const int CreditsPicture = 6;
    private const int GameOverPicture = 7;
    private bool scriptScreenVisible, compactBattleCard;
    private Texture2D? screenPicture;
    private string screenText = "";
    private int screenClicks, screenId;
    private float screenAlpha;

    private void DrawScriptScreen()
    {
        var view = VisibleField;
        if (!view.HasArea()) return;
        DrawRect(view,Colors.Black);
        var tint = new Color(1,1,1,screenAlpha);
        if (screenId is CreditsPicture or GameOverPicture && screenPicture is {} fullPicture)
        {
            DrawTexture(fullPicture,Vector2.Zero,tint);
            return;
        }
        if (compactBattleCard && screenPicture is {} picture)
        {
            var clipped = view.Intersection(new Rect2(Vector2.Zero,picture.GetSize()));
            if (!clipped.HasArea()) return;
            DrawTextureRectRegion(picture,clipped,clipped,tint);
            const int size = 64;
            var top = new Vector2(view.Position.X,view.GetCenter().Y-headings.Font.GetHeight(size)/2);
            headings.Draw(screenText,top,view.Size.X,size,Chrome.PaletteColor(0x12),
                Chrome.PaletteColor(0x15),Chrome.PaletteColor(0x18),alpha:screenAlpha);
            return;
        }
        float scale = Math.Min(view.Size.X/640,view.Size.Y/480);
        var origin = view.GetCenter()-new Vector2(320,240)*scale;
        DrawSetTransform(origin,0,Vector2.One*scale);
        if (screenPicture != null && screenPicture.GetWidth() > 0 && screenPicture.GetHeight() > 0)
        {
            var size = screenPicture.GetSize();
            size *= Math.Min(640/size.X,(screenId == MovieScreen ? 480 : 400)/size.Y);
            var center = new Vector2(320,screenId == 4 ? 256 : 240);
            DrawTextureRect(screenPicture,new Rect2(center-size/2,size),false,tint);
        }
        if (screenText.Length != 0)
        {
            int size = screenId switch { 4 => 32, MovieScreen => 18, _ => 64 };
            float top = screenId == 4 ? 120-headings.Font.GetAscent(size) : 240-headings.Font.GetHeight(size)/2;
            headings.Draw(screenText,origin+new Vector2(0,top)*scale,640,size,Colors.White,
                new Color(0.8f,0.8f,0.8f),new Color(0.6f,0.6f,0.6f),scale:scale,alpha:screenAlpha);
        }
        DrawSetTransform(Vector2.Zero);
    }

    private async Task ScreenWait(double seconds,Func<bool> fast,bool clickable = false)
    {
        int before = screenClicks;
        for (int i = 0; i < Math.Ceiling(seconds*20) && !fast() && (!clickable || before == screenClicks); i++)
            await Hold(0.05);
    }

    private async Task FadeScreen(bool appear,Func<bool> fast)
    {
        for (int i = 1; i <= 10 && !fast(); i++)
        {
            screenAlpha = appear ? i/10f : 1-i/10f;
            await Hold(0.05);
        }
    }

    private void ClearScriptScreen()
    {
        scriptScreenVisible = compactBattleCard = false;
        screenPicture = null;
        screenText = "";
        QueueRedraw();
    }

    private void KeepStoryBlack()
    {
        fade = 1;
        QueueRedraw();
    }

    internal async Task ShowChapter(int part,string title,Func<bool> fast)
    {
        string[] names = ["隐龙篇","游龙篇","升龙篇","荡龙篇","惊龙篇"];
        if ((uint)part >= names.Length) return;
        KeepStoryBlack();
        if (fast()) return;
        screenId = 0;
        scriptScreenVisible = true;
        try
        {
            foreach (var (text,seconds) in new[] {(names[part],2),(title,4)})
            {
                screenText = text;
                await FadeScreen(true,fast);
                await ScreenWait(seconds,fast,true);
                await FadeScreen(false,fast);
            }
        }
        finally { ClearScriptScreen(); }
    }

    private void StopStoryAudio()
    {
        storyMusic = 255;
        PlayMusic(255);
        ScriptSound(0,255);
    }

    private Texture2D LoadScreenPicture(int id)
    {
        var graphics = storyGraphics ?? new StoryGraphics(soundDirectory);
        using var image = Image.CreateFromData(StoryGraphics.Width,StoryGraphics.Height,false,Image.Format.Rgb8,graphics.Screen(id));
        return ImageTexture.CreateFromImage(image);
    }

    internal async Task<bool> ShowGameOver(Func<bool> fast,Func<Task<bool>> confirmReplay)
    {
        StopStoryAudio();
        if (!fast()) PlaySound(40);
        screenId = GameOverPicture;
        screenAlpha = 0;
        scriptScreenVisible = true;
        try
        {
            try { screenPicture = LoadScreenPicture(GameOverPicture); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                GD.PushWarning($"读取游戏结束画面失败：{ex.Message}");
            }
            await FadeScreen(true,fast);
            screenAlpha = 1;
            QueueRedraw();
            if (!fast()) await Hold(2.5);
            return await confirmReplay();
        }
        finally
        {
            StopSound();
            ClearScriptScreen();
        }
    }

    internal async Task ShowScriptScreen(int id,string title,Func<bool> fast,bool compactBattleCard = false)
    {
        if (id != 4) StopStoryAudio();
        if (fast()) return;
        screenPicture = LoadScreenPicture(id);
        screenId = id;
        screenText = title;
        this.compactBattleCard = compactBattleCard;
        screenAlpha = compactBattleCard ? 0 : 1;
        scriptScreenVisible = true;
        try
        {
            if (id == 4)
            {
                ScriptSound(4,0);
                if (compactBattleCard) await FadeScreen(true,fast);
                await ScreenWait(1.5,fast);
                if (compactBattleCard) await FadeScreen(false,fast);
            }
            else
            {
                await FadeScreen(true,fast);
                await ScreenWait(5,fast);
                await ScreenWait(20,fast,true);
            }
        }
        finally
        {
            if (id == 4) ScriptSound(0,255);
            ClearScriptScreen();
        }
    }

    internal async Task ShowScriptMovie(string directory,int id,Func<bool> fast)
    {
        string? name = id switch { 0 => "LOG.avi", 1 => "OPE.avi", 2 => "End.wmv", 3 => "Pre.wmv",
            >= 4 and <= 43 => $"{id-3:D3}.wmv", >= 44 and < 127 => $"{id-3:D3}.avi", _ => null };
        if (name != null && storyGraphics != null) KeepStoryBlack();
        if (!OperatingSystem.IsWindowsVersionAtLeast(6,1)) return;
        StopStoryAudio();
        if (name == null || fast()) return;
        screenId = MovieScreen;
        screenAlpha = 1;
        scriptScreenVisible = true;
        int before = screenClicks;
        bool Skip() => fast() || screenClicks != before;
        try
        {
            string ogv = OriginalFiles.Resolve(directory,Path.ChangeExtension(name,".ogv"));
            if (File.Exists(ogv)) await PlayOggMovie(ogv,Skip);
            else await PlayWindowsMovie(OriginalFiles.Resolve(directory,name),Skip);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException or
            PlatformNotSupportedException or DllNotFoundException or InvalidDataException)
        {
            GD.PushWarning($"影片 {name}：{ex.Message}");
            screenPicture = null;
            screenText = $"无法播放 {name}";
            await ScreenWait(2,Skip,true);
        }
        finally { if (IsInstanceValid(this)) ClearScriptScreen(); }
    }

    [SupportedOSPlatform("windows6.1")]
    private async Task PlayWindowsMovie(string path,Func<bool> skip)
    {
        using var playback = new WindowsMoviePlayback(this,path);
        var tree = GetTree();
        bool leftTree = false;
        void OnExit()
        {
            TreeExiting -= OnExit;
            leftTree = true;
            screenPicture = null;
            playback.Dispose();
        }
        TreeExiting += OnExit;
        try
        {
            ulong last = Time.GetTicksUsec();
            do
            {
                screenPicture = playback.Texture;
                QueueRedraw();
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                if (leftTree || skip()) break;
                ulong now = Time.GetTicksUsec();
                double elapsed = (now-last)/1000000.0;
                last = now;
                if (!playback.Advance(elapsed)) break;
            } while (true);
        }
        finally
        {
            if (!leftTree) TreeExiting -= OnExit;
            screenPicture = null;
        }
    }

    private async Task PlayOggMovie(string path,Func<bool> skip)
    {
        var player = new VideoStreamPlayer { Expand = true, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(player);
        try
        {
            player.Stream = new VideoStreamTheora { File = path };
            player.Play();
            if (!player.IsPlaying()) throw new IOException("无法播放 OGV 影片。");
            screenPicture = player.GetVideoTexture();
            while (player.IsPlaying() && !skip())
            {
                // Keep the same playback rate as the native movie player.
                player.SpeedScale = (float)(1 / Engine.TimeScale);
                QueueRedraw();
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
        }
        finally
        {
            player.Stop();
            player.QueueFree();
        }
    }
}
