using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;

namespace Wagang.Desktop;

public partial class BattleBoard
{
    private const int MovieScreen = -1;
    private bool scriptScreenVisible;
    private Texture2D? screenPicture;
    private string screenText = "";
    private int screenClicks, screenId;
    private float screenAlpha;

    private void DrawScriptScreen()
    {
        var view = VisibleField;
        DrawRect(view,Colors.Black);
        float scale = Math.Min(view.Size.X/640,view.Size.Y/480);
        if (scale <= 0) return;
        DrawSetTransform(view.GetCenter()-new Vector2(320,240)*scale,0,Vector2.One*scale);
        var tint = new Color(1,1,1,screenAlpha);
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
            var font = ThemeDB.FallbackFont;
            var position = new Vector2(0,screenId == 4 ? 120 : 240+(font.GetAscent(size)-font.GetDescent(size))/2);
            for (int d = 2; d >= 0; d--)
            {
                float shade = (1-d*0.2f)*screenAlpha;
                DrawString(font,position+new Vector2(d,d),screenText,HorizontalAlignment.Center,640,size,new(shade,shade,shade));
            }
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
        scriptScreenVisible = false;
        screenPicture = null;
        screenText = "";
        QueueRedraw();
    }

    internal async Task ShowChapter(int part,string title,Func<bool> fast)
    {
        string[] names = ["隐龙篇","游龙篇","升龙篇","荡龙篇","惊龙篇"];
        if ((uint)part >= names.Length || fast()) return;
        screenId = 0;
        scriptScreenVisible = true;
        try
        {
            foreach (var (text,seconds) in new[] {(names[part],2),(title,4)})
            {
                screenText = text;
                await FadeScreen(true,fast);
                await ScreenWait(1,fast);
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

    internal async Task ShowScriptScreen(int id,string title,Func<bool> fast)
    {
        if (id != 4) StopStoryAudio();
        if (fast()) return;
        var graphics = storyGraphics ?? new StoryGraphics(soundDirectory);
        using var image = Image.CreateFromData(640,400,false,Image.Format.Rgb8,graphics.Screen(id));
        screenPicture = ImageTexture.CreateFromImage(image);
        screenId = id;
        screenText = title;
        screenAlpha = 1;
        scriptScreenVisible = true;
        try
        {
            if (id == 4)
            {
                ScriptSound(4,0);
                await ScreenWait(1.5,fast);
            }
            else
            {
                if (id == 7) PlaySound(40);
                await FadeScreen(true,fast);
                await ScreenWait(id == 7 ? 2.5 : 5,fast);
                if (id == 6) await ScreenWait(20,fast,true);
                await FadeScreen(false,fast);
            }
        }
        finally
        {
            if (id is 4 or 7) ScriptSound(0,255);
            ClearScriptScreen();
        }
    }

    internal async Task ShowScriptMovie(string directory,int id,Func<bool> fast)
    {
        StopStoryAudio();
        if (fast()) return;
        string? name = id switch { 0 => "LOG.avi", 1 => "OPE.avi", 2 => "End.wmv", 3 => "Pre.wmv",
            >= 4 and <= 43 => $"{id-3:D3}.wmv", >= 44 and < 127 => $"{id-3:D3}.avi", _ => null };
        if (name == null) return;
        screenId = MovieScreen;
        screenAlpha = 1;
        scriptScreenVisible = true;
        int before = screenClicks;
        bool Skip() => fast() || screenClicks != before;
        var player = new VideoStreamPlayer { Expand = true, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(player);
        try
        {
            string original = Path.Combine(directory,name);
            string? file = Path.ChangeExtension(original,".ogv");
            if (!File.Exists(file))
            {
                screenText = "正在准备影片…";
                QueueRedraw();
                file = await PrepareMovie(original,Skip);
            }
            if (file == null || Skip()) return;
            screenText = "";
            player.Stream = new VideoStreamTheora { File = file };
            player.Play();
            if (!player.IsPlaying()) throw new IOException($"无法播放影片 {name}。");
            screenPicture = player.GetVideoTexture();
            while (player.IsPlaying() && !Skip()) await Hold(0.05);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            GD.PushWarning($"影片 {name}：{ex.Message}");
            screenText = $"无法播放 {name}";
            await ScreenWait(2,Skip,true);
        }
        finally
        {
            player.Stop();
            player.QueueFree();
            ClearScriptScreen();
        }
    }

    private async Task<string?> PrepareMovie(string path,Func<bool> skip)
    {
        var source = new FileInfo(path);
        if (!source.Exists) throw new FileNotFoundException("原版目录缺少影片。",path);
        string stamp = $"{source.FullName}|{source.Length}|{source.LastWriteTimeUtc.Ticks}";
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp)));
        string cache = ProjectSettings.GlobalizePath("user://movies");
        Directory.CreateDirectory(cache);
        string target = Path.Combine(cache,key+".ogv");
        if (File.Exists(target)) return target;
        string temp = Path.Combine(cache,Guid.NewGuid().ToString("N")+".ogv");
        using var input = source.OpenRead();
        byte[] signature = new byte[16];
        bool masked = input.Read(signature) == 16 && signature.AsSpan().SequenceEqual(
            (ReadOnlySpan<byte>)[0,0x26,0xb2,0x75,0x8e,0x66,0xcf,0x11,0xa6,0xd9,0,0xaa,0,0x62,0xce,0x6c]);
        var start = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = masked };
        foreach (string arg in new[] { "-nostdin","-loglevel","error","-i",masked ? "pipe:0" : source.FullName,"-map","0:v:0","-map","0:a:0?",
            "-c:v","libtheora","-pix_fmt","yuv420p","-q:v","6","-c:a","libvorbis","-q:a","4",temp })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException("无法启动 FFmpeg。");
        async Task FeedAsf()
        {
            // The release cleared the first byte of its numbered WMV files and End.wmv.
            using var pipe = process.StandardInput.BaseStream;
            signature[0] = 0x30;
            await pipe.WriteAsync(signature).ConfigureAwait(false);
            await input.CopyToAsync(pipe).ConfigureAwait(false);
        }
        Task feed = masked ? FeedAsf() : Task.CompletedTask;
        void StopConversion()
        {
            if (!process.HasExited) process.Kill();
        }
        void OnTreeExit()
        {
            StopConversion();
            process.WaitForExit();
            File.Delete(temp);
        }
        TreeExiting += OnTreeExit;
        try
        {
            while (!process.HasExited && !skip()) await Hold(0.05);
            if (skip()) return null;
            if (process.ExitCode != 0) throw new IOException("FFmpeg 未能解码原版影片。");
            try { File.Move(temp,target); }
            catch (IOException) when (File.Exists(target)) { }
            return target;
        }
        finally
        {
            TreeExiting -= OnTreeExit;
            StopConversion();
            await process.WaitForExitAsync();
            try { await feed; }
            catch (IOException) when (skip() || process.ExitCode != 0) { }
            finally { File.Delete(temp); }
        }
    }
}
