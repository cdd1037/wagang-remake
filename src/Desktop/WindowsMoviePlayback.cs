using System;
using System.IO;
using System.Runtime.Versioning;
using Godot;
using Wagang.Original;

namespace Wagang.Desktop;

[SupportedOSPlatform("windows6.1")]
internal sealed class WindowsMoviePlayback : IDisposable
{
    private readonly WindowsMovie movie;
    private readonly byte[] frame;
    private readonly Vector2[] mix = new Vector2[4096];
    private Image? image;
    internal ImageTexture? Texture { get; private set; }
    private AudioStreamGenerator? generator;
    private AudioStreamPlayer? player;
    private AudioStreamGeneratorPlayback? output;
    private int capacity;
    private long submitted, packetStart;
    private short[]? pcm;
    private bool videoReady, audioEnded, disposed;
    private double origin, position, videoTime, frameDuration, videoEnd, latency;

    internal WindowsMoviePlayback(Node owner,string path)
    {
        movie = new WindowsMovie(path);
        try
        {
            frame = new byte[checked(movie.Width*movie.Height*4)];
            videoReady = movie.ReadVideo(frame,out videoTime,out frameDuration);
            if (!videoReady) throw new InvalidDataException("影片缺少画面。");
            origin = videoTime;
            if (movie.Channels != 0)
            {
                pcm = movie.ReadAudio(out double start);
                if (pcm != null)
                {
                    origin = Math.Min(origin,start);
                    packetStart = SampleAt(start);
                    generator = new AudioStreamGenerator { MixRate = movie.SampleRate, BufferLength = 0.35f };
                    player = new AudioStreamPlayer { Stream = generator };
                    owner.AddChild(player);
                    player.Play();
                    output = (AudioStreamGeneratorPlayback)player.GetStreamPlayback();
                    capacity = output.GetFramesAvailable();
                    latency = AudioServer.GetOutputLatency();
                    FillAudio();
                }
            }
            position = origin;
            Present();
        }
        catch { Dispose(); throw; }
    }

    private long SampleAt(double timestamp) => (long)Math.Round((timestamp-origin)*movie.SampleRate);

    private void FillAudio()
    {
        int free = output!.GetFramesAvailable();
        while (free > 0 && !audioEnded)
        {
            if (pcm == null)
            {
                pcm = movie.ReadAudio(out double time);
                if (pcm == null) { audioEnded = true; break; }
                packetStart = SampleAt(time);
                // ASF timestamps are rounded to milliseconds. Keep contiguous PCM gapless.
                if (Math.Abs(packetStart-submitted) <= movie.SampleRate/1000+1) packetStart = submitted;
            }
            int frames = pcm.Length/movie.Channels;
            int count = Math.Min(free,mix.Length);
            if (packetStart > submitted)
            {
                count = (int)Math.Min(count,packetStart-submitted);
                Array.Clear(mix,0,count);
            }
            else
            {
                int packetOffset = (int)Math.Clamp(submitted-packetStart,0,frames);
                count = Math.Min(count,frames-packetOffset);
                int index = packetOffset*movie.Channels;
                for (int i = 0; i < count; i++)
                {
                    float left = pcm[index++]/32768f;
                    mix[i] = new(left,movie.Channels == 2 ? pcm[index++]/32768f : left);
                }
                if (packetOffset+count == frames) pcm = null;
            }
            if (count == 0) continue;
            if (!output.PushBuffer(mix.AsSpan(0,count))) throw new InvalidDataException("影片音频缓冲写入失败。");
            submitted += count;
            free -= count;
        }
    }

    private void Present()
    {
        while (videoReady && videoTime <= position)
        {
            if (image == null)
            {
                image = Image.CreateFromData(movie.Width,movie.Height,false,Image.Format.Rgba8,frame);
                Texture = ImageTexture.CreateFromImage(image);
            }
            else
            {
                image.SetData(movie.Width,movie.Height,false,Image.Format.Rgba8,frame);
                Texture!.Update(image);
            }
            videoEnd = videoTime+(frameDuration > 0 ? frameDuration : movie.FrameDuration);
            videoReady = movie.ReadVideo(frame,out videoTime,out frameDuration);
        }
    }

    internal bool Advance(double delta)
    {
        bool playingAudio = false;
        double end = videoEnd;
        if (output != null)
        {
            FillAudio();
            int queued = capacity-output.GetFramesAvailable();
            playingAudio = !audioEnded || queued > 0;
            end = Math.Max(end,origin+(double)submitted/movie.SampleRate);
            if (playingAudio)
            {
                double played = (double)(submitted-queued)/movie.SampleRate;
                position = Math.Max(position,origin+played+AudioServer.GetTimeSinceLastMix()-latency);
            }
        }
        if (!playingAudio) position += delta;
        Present();
        return videoReady || playingAudio || position < Math.Max(videoEnd,end);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (player != null)
        {
            player.Stop();
            player.Stream = null;
            player.QueueFree();
        }
        output?.Dispose();
        generator?.Dispose();
        Texture?.Dispose();
        image?.Dispose();
        movie.Dispose();
    }
}
