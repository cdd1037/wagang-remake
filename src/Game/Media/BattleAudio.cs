using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

public partial class BattleBoard
{
    private readonly Dictionary<int, AudioStreamWav> sounds = [];
    private string soundDirectory = "";
    private readonly AudioStreamPlayer soundPlayer = new() { MaxPolyphony = 1 };
    private readonly AudioStreamPlayer musicPlayer = new();
    private int currentTrack = 255;
    private string[] tracks = [];
    private AudioStreamPlayer? scriptLoop;
    internal int MoveSpeed { get => moveSpeed; set => moveSpeed = Math.Clamp(value,0,2); }
    internal bool SoundEffectsEnabled => SoundVolume > 0;
    internal int SoundVolume
    {
        get;
        set
        {
            field = Math.Clamp(value,0,100);
            soundPlayer.VolumeLinear = field/100f;
            scriptLoop?.VolumeLinear = field/100f;
        }
    }

    internal int MusicVolume
    {
        get;
        set
        {
            field = Math.Clamp(value,0,100);
            musicPlayer.VolumeLinear = field/100f;
        }
    }

    internal void BindAudio(string directory,int soundVolume,int musicVolume,int openingTrack)
    {
        soundDirectory = directory;
        StopSound();
        sounds.Clear();
        SoundVolume = soundVolume;
        MusicVolume = musicVolume;
        tracks = [];
        if (AudioServer.GetDriverName() != "Dummy")
        {
            string list = OriginalFiles.Resolve(directory,"mp3list.txt");
            if (File.Exists(list))
                tracks = File.ReadAllLines(list,OriginalText.Gbk).Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
        }
        PlayMusic(openingTrack,restart:true);
    }

    internal void ScriptSound(int number,int mode)
    {
        if (mode is 0 or 255) StopSound();
        if (!SoundEffectsEnabled || SkipPresentation || mode == 255) return;
        if (mode != 0) { PlaySound(number); return; }
        // Loop settings belong to this playback, not to the cached one-shot stream.
        if (Sound(number)?.Duplicate() is not AudioStreamWav wave) return;
        if (scriptLoop == null) { scriptLoop = new AudioStreamPlayer(); AddChild(scriptLoop); }
        scriptLoop.VolumeLinear = SoundVolume/100f;
        wave.LoopEnd = Math.Max(0,(int)Math.Round(wave.GetLength()*wave.MixRate)-1);
        wave.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        scriptLoop.Stream = wave;
        scriptLoop.Play();
    }

    private void StopSound()
    {
        scriptLoop?.Stop();
        soundPlayer.Stop();
    }

    public override void _ExitTree()
    {
        PlayMusic(255);
        StopSound();
        soundPlayer.Stream = null;
        scriptLoop?.Stream = null;
        sounds.Clear();
    }

    internal void PlayMusic(int id,bool restart = false)
    {
        if (!restart && id == currentTrack) return;
        currentTrack = id;
        musicPlayer.Stop();
        musicPlayer.Stream = null;
        if (id is 255 or 0xffff || (uint)id >= tracks.Length) return;
        string path = OriginalFiles.Resolve(soundDirectory,tracks[id].Replace('\\',Path.DirectorySeparatorChar));
        if (!File.Exists(path) || AudioStreamMP3.LoadFromFile(path) is not {} song) return;
        song.Loop = true;
        musicPlayer.Stream = song;
        musicPlayer.Play();
    }

    private AudioStreamWav? Sound(int number)
    {
        if (sounds.TryGetValue(number,out var cached)) return cached;
        string name = number >= 200 ? $"Se_e_{number-200:D2}.wav" :
            number >= 100 ? $"Se_m_{number-100:D2}.wav" : $"Se{number:D2}.wav";
        string path = OriginalFiles.Resolve(soundDirectory,name);
        if (!File.Exists(path) || AudioStreamWav.LoadFromFile(path) is not {} sound) return null;
        sounds.Add(number,sound);
        return sound;
    }

    internal void PlaySound(int number, bool restart = true)
    {
        if (!SoundEffectsEnabled || SkipPresentation || scriptLoop?.Playing == true || Sound(number) is not {} sound) return;
        if (!restart && soundPlayer.Playing && soundPlayer.Stream == sound) return;
        soundPlayer.Stream = sound;
        soundPlayer.Play();
    }

    internal void PlaySoundIfIdle(int number)
    {
        if (!soundPlayer.Playing) PlaySound(number);
    }

    private void PlayFootstep(int family, byte terrain)
    {
        // wagan.wa 0x43F38B uses terrain sounds first, then the movement-family table.
        int number = terrain switch
        {
            2 => 27,
            7 => 26,
            9 or 13 => 29,
            10 => 28,
            _ => session!.World.Tables.MovementClass(family) switch
            {
                0 => 24, 1 => 25,
                _ => 23
            }
        };
        PlaySound(number, restart:false);
    }
}
