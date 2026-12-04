using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.Graphics.Imaging;
using Windows.Win32.Media.MediaFoundation;
using Windows.Win32.System.Com;
using static Windows.Win32.Foundation.HRESULT;
using static Windows.Win32.PInvoke;

namespace Wagang.Original;

// Synchronous Source Reader. Creation, reads and disposal belong to the same COM thread.
[SupportedOSPlatform("windows6.1")]
internal sealed unsafe class WindowsMovie : IDisposable
{
    private const uint Video = unchecked((uint)MF_SOURCE_READER_CONSTANTS.MF_SOURCE_READER_FIRST_VIDEO_STREAM);
    private const uint Audio = unchecked((uint)MF_SOURCE_READER_CONSTANTS.MF_SOURCE_READER_FIRST_AUDIO_STREAM);
    private MemoryMappedViewAccessor? view;
    private byte* mapped;
    private IMFSourceReader* reader;
    private bool comStarted, mfStarted;
    private int stride;
    internal int Width { get; private set; }
    internal int Height { get; private set; }
    internal int SampleRate { get; private set; }
    internal int Channels { get; private set; }
    internal double FrameDuration { get; private set; }

    internal WindowsMovie(string path)
    {
        try
        {
            var hr = CoInitializeEx(COINIT.COINIT_MULTITHREADED);
            if (hr != RPC_E_CHANGED_MODE)
            {
                hr.ThrowOnFailure();
                comStarted = true;
            }
            MFStartup(MF_VERSION,0).ThrowOnFailure();
            mfStarted = true;
            Open(path);
            Configure(Video);
            try { Configure(Audio); }
            catch (COMException ex) when (ex.HResult == MF_E_INVALIDSTREAMNUMBER.Value) { } // Video-only movie.
        }
        catch { Dispose(); throw; }
    }

    private void Open(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length < 16 || file.Length > uint.MaxValue) throw new InvalidDataException("影片大小无效。");
        using var mapping = MemoryMappedFile.CreateFromFile(file,null,0,MemoryMappedFileAccess.CopyOnWrite,
            HandleInheritability.None,true);
        view = mapping.CreateViewAccessor(0,0,MemoryMappedFileAccess.CopyOnWrite);
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref mapped);
        byte* start = mapped+view.PointerOffset;
        // Only the first page becomes private. The native seekable stream borrows this view until the reader closes.
        if (new ReadOnlySpan<byte>(start,16).SequenceEqual((ReadOnlySpan<byte>)[0,0x26,0xb2,0x75,0x8e,0x66,0xcf,0x11,0xa6,0xd9,0,0xaa,0,0x62,0xce,0x6c]))
            start[0] = 0x30;
        CoCreateInstance(CLSID_WICImagingFactory,null,CLSCTX.CLSCTX_INPROC_SERVER,IWICImagingFactory.IID_Guid,out void* factory).ThrowOnFailure();
        IWICStream* stream = null;
        IMFByteStream* bytes = null;
        IMFAttributes* attributes = null;
        try
        {
            ((IWICImagingFactory*)factory)->CreateStream(&stream);
            stream->InitializeFromMemory(start,(uint)file.Length);
            MFCreateMFByteStreamOnStream((IStream*)stream,&bytes).ThrowOnFailure();
            MFCreateAttributes(&attributes,1).ThrowOnFailure();
            attributes->SetUINT32(MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING,1);
            IMFSourceReader* created;
            MFCreateSourceReaderFromByteStream(bytes,attributes,&created).ThrowOnFailure();
            reader = created;
        }
        finally
        {
            if (attributes != null) attributes->Release();
            if (bytes != null) bytes->Release();
            if (stream != null) stream->Release();
            ((IWICImagingFactory*)factory)->Release();
        }
    }

    private void Configure(uint stream)
    {
        IMFMediaType* output = null;
        IMFMediaType* actual = null;
        try
        {
            MFCreateMediaType(&output).ThrowOnFailure();
            bool video = stream == Video;
            output->SetGUID(MF_MT_MAJOR_TYPE,video ? MFMediaType_Video : MFMediaType_Audio);
            output->SetGUID(MF_MT_SUBTYPE,video ? MFVideoFormat_RGB32 : MFAudioFormat_PCM);
            if (!video) output->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE,16);
            reader->SetCurrentMediaType(stream,output);
            reader->GetCurrentMediaType(stream,&actual);
            if (video)
            {
                actual->GetUINT64(MF_MT_FRAME_SIZE,out ulong size);
                Width = checked((int)(size>>32));
                Height = checked((int)(size & uint.MaxValue));
                if (Width <= 0 || Height <= 0 || (long)Width*Height > 4096*4096)
                    throw new InvalidDataException("影片分辨率无效。");
                actual->GetUINT64(MF_MT_FRAME_RATE,out ulong rate);
                FrameDuration = (rate>>32) == 0 ? 0 : (uint)rate/(double)(rate>>32);
                try { actual->GetUINT32(MF_MT_DEFAULT_STRIDE,out uint pitch); stride = (int)pitch; }
                catch (COMException ex) when (ex.HResult == MF_E_ATTRIBUTENOTFOUND.Value) { stride = -Width*4; }
            }
            else
            {
                actual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND,out uint rate);
                actual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS,out uint channels);
                if (channels is not (1 or 2) || rate is < 8000 or > 192000)
                    throw new InvalidDataException("影片音轨格式无效。");
                Channels = (int)channels;
                SampleRate = (int)rate;
            }
        }
        finally
        {
            if (actual != null) actual->Release();
            if (output != null) output->Release();
        }
    }

    private delegate void CopyBuffer(ReadOnlySpan<byte> data);
    private bool Read(uint stream,CopyBuffer copy,out double time,out double duration)
    {
        time = duration = 0;
        if (reader == null) throw new ObjectDisposedException(nameof(WindowsMovie));
        while (true)
        {
            IMFSample* sample = null;
            IMFMediaBuffer* buffer = null;
            try
            {
                reader->ReadSample(stream,0,out _,out uint flags,out long timestamp,&sample);
                var status = (MF_SOURCE_READER_FLAG)flags;
                if ((status & (MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_ERROR | MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED)) != 0)
                    throw new InvalidDataException("影片输出格式发生变化或解码失败。");
                if (sample == null)
                {
                    if ((status & MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_ENDOFSTREAM) != 0) return false;
                    continue;
                }
                sample->ConvertToContiguousBuffer(&buffer);
                buffer->Lock(out byte* data,out _,out uint length);
                try { copy(new ReadOnlySpan<byte>(data,checked((int)length))); }
                finally { buffer->Unlock(); }
                time = timestamp/10000000.0;
                if (stream == Video)
                {
                    try { sample->GetSampleDuration(out long ticks); duration = ticks/10000000.0; }
                    catch (COMException ex) when (ex.HResult == MF_E_NO_SAMPLE_DURATION.Value) { duration = FrameDuration; }
                }
                return true;
            }
            finally
            {
                if (buffer != null) buffer->Release();
                if (sample != null) sample->Release();
            }
        }
    }

    internal bool ReadVideo(byte[] rgba,out double time,out double duration)
    {
        return Read(Video,bytes =>
        {
            int pitch = Math.Abs(stride);
            if (pitch < Width*4 || (long)(Height-1)*pitch+Width*4 > bytes.Length || rgba.Length != Width*Height*4)
                throw new InvalidDataException("影片画面数据不完整。");
            var pixels = MemoryMarshal.Cast<byte,uint>(rgba.AsSpan());
            for (int y = 0; y < Height; y++)
            {
                int row = stride < 0 ? Height-1-y : y;
                var input = MemoryMarshal.Cast<byte,uint>(bytes.Slice(row*pitch,Width*4));
                var output = pixels.Slice(y*Width,Width);
                int x = 0;
                for (; x <= Width-Vector<uint>.Count; x += Vector<uint>.Count)
                {
                    var p = new Vector<uint>(input[x..]);
                    (((p & new Vector<uint>(255)) << 16) | (p & new Vector<uint>(0xff00)) |
                        ((p >> 16) & new Vector<uint>(255)) | new Vector<uint>(0xff000000)).CopyTo(output[x..]);
                }
                for (; x < Width; x++)
                {
                    uint p = input[x];
                    output[x] = 0xff000000 | ((p & 255)<<16) | (p & 0xff00) | ((p>>16)&255);
                }
            }
        },out time,out duration);
    }

    internal short[]? ReadAudio(out double time)
    {
        short[]? pcm = null;
        Read(Audio,bytes =>
        {
            if (bytes.Length%(2*Channels) != 0) throw new InvalidDataException("影片音频采样不完整。");
            pcm = MemoryMarshal.Cast<byte,short>(bytes).ToArray();
        },out time,out _);
        return pcm;
    }

    public void Dispose()
    {
        if (reader != null) { reader->Release(); reader = null; }
        if (mapped != null) { view!.SafeMemoryMappedViewHandle.ReleasePointer(); mapped = null; }
        view?.Dispose();
        view = null;
        if (mfStarted) { MFShutdown(); mfStarted = false; }
        if (comStarted) { CoUninitialize(); comStarted = false; }
    }
}
