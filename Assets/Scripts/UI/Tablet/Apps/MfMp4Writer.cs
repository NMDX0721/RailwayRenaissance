using System;
using System.Runtime.InteropServices;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// Writes an mp4 (H.264 video + AAC audio) with the encoders that ship inside Windows (Media Foundation): no ffmpeg and no extra files.
    /// Frames are BGRA, bottom-up rows exactly as Texture2D.ReadPixels returns them; audio is 16-bit PCM.
    /// </summary>
    public sealed class MfMp4Writer : IDisposable
    {
        // ---- the few Media Foundation calls and COM interfaces that are needed (vtable order matters, unused slots are placeholders) ----
        [DllImport("mfplat.dll")] static extern int MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IMFAttributes attributes, uint size);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMFAttributes type);
        [DllImport("mfplat.dll")] static extern int MFCreateSample(out IMFSample sample);
        [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(uint maxLength, out IMFMediaBuffer buffer);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string url, IntPtr byteStream, IMFAttributes attributes, out IMFSinkWriter writer);

        [ComImport, Guid("2CD2D921-C447-44A7-A13C-4ADABFC247E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFAttributes
        {
            [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
            [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
            [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
            [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
            [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems();
            [PreserveSig] int SetUINT32(ref Guid key, uint value);
            [PreserveSig] int SetUINT64(ref Guid key, ulong value);
            [PreserveSig] int SetDouble();
            [PreserveSig] int SetGUID(ref Guid key, ref Guid value);
            [PreserveSig] int SetString(); [PreserveSig] int SetBlob(); [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore(); [PreserveSig] int UnlockStore();
            [PreserveSig] int GetCount(); [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
        }

        [ComImport, Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSample
        {
            // IMFAttributes (30 slots)
            [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
            [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
            [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
            [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
            [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems(); [PreserveSig] int SetUINT32(); [PreserveSig] int SetUINT64();
            [PreserveSig] int SetDouble(); [PreserveSig] int SetGUID(); [PreserveSig] int SetString(); [PreserveSig] int SetBlob();
            [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore(); [PreserveSig] int UnlockStore(); [PreserveSig] int GetCount();
            [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
            // IMFSample
            [PreserveSig] int GetSampleFlags(); [PreserveSig] int SetSampleFlags();
            [PreserveSig] int GetSampleTime(); [PreserveSig] int SetSampleTime(long time);
            [PreserveSig] int GetSampleDuration(); [PreserveSig] int SetSampleDuration(long duration);
            [PreserveSig] int GetBufferCount(); [PreserveSig] int GetBufferByIndex(); [PreserveSig] int ConvertToContiguousBuffer();
            [PreserveSig] int AddBuffer(IMFMediaBuffer buffer);
            [PreserveSig] int RemoveBufferByIndex(); [PreserveSig] int RemoveAllBuffers(); [PreserveSig] int GetTotalLength(); [PreserveSig] int CopyToBuffer();
        }

        [ComImport, Guid("045FA593-8799-42B8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaBuffer
        {
            [PreserveSig] int Lock(out IntPtr buffer, out int maxLength, out int currentLength);
            [PreserveSig] int Unlock();
            [PreserveSig] int GetCurrentLength();
            [PreserveSig] int SetCurrentLength(int length);
            [PreserveSig] int GetMaxLength();
        }

        [ComImport, Guid("3137F1CD-FE5E-4805-A5D8-FB477448CB3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSinkWriter
        {
            [PreserveSig] int AddStream(IMFAttributes targetType, out int streamIndex);
            [PreserveSig] int SetInputMediaType(int streamIndex, IMFAttributes inputType, IMFAttributes encodingParameters);
            [PreserveSig] int BeginWriting();
            [PreserveSig] int WriteSample(int streamIndex, IMFSample sample);
            [PreserveSig] int SendStreamTick(); [PreserveSig] int PlaceMarker(); [PreserveSig] int NotifyEndOfSegment(); [PreserveSig] int Flush(int streamIndex);
            [PreserveSig] int Finalize_();
            [PreserveSig] int GetServiceForStream(); [PreserveSig] int GetStatistics();
        }

        static Guid K(string g) => new Guid(g);
        static readonly Guid MajorType = K("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Subtype = K("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            AvgBitrate = K("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), Interlace = K("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"), FrameSize = K("1652c33d-d6b2-4012-b834-72030849a37d"),
            FrameRate = K("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"), PixelAspect = K("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), DefaultStride = K("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),
            AllSamplesIndependent = K("c9173739-5e56-461c-b713-46fb995cb95f"),
            Channels = K("37e48bf5-645e-4c5b-89de-ada9e29b696a"), SampleRate = K("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), Bits = K("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"),
            BlockAlign = K("322de230-9eeb-43bd-ab7a-ff412251541d"), BytesPerSecond = K("1aab75c8-cfef-451c-ab95-ac034b8e1731"),
            AacPayload = K("bfbabe79-7434-4d1c-94f0-72a3b9e17188"), AacProfile = K("7632f0e6-9538-4d61-acda-ea29c8c14456");
        static readonly Guid Video = K("73646976-0000-0010-8000-00aa00389b71"), Audio = K("73647561-0000-0010-8000-00aa00389b71"),
            H264 = K("34363248-0000-0010-8000-00aa00389b71"), Rgb32 = K("00000016-0000-0010-8000-00aa00389b71"),
            Aac = K("00001610-0000-0010-8000-00aa00389b71"), Pcm = K("00000001-0000-0010-8000-00aa00389b71");

        IMFSinkWriter writer; int videoStream, audioStream = -1; bool started, shutdown, finished;
        readonly int width, height;
        public string Error { get; private set; }

        MfMp4Writer(int width, int height) { this.width = width; this.height = height; }

        /// <summary>Opens the file. Null (with the reason in `error`) when this Windows has no usable encoder.</summary>
        public static MfMp4Writer Create(string path, int width, int height, int fps, int videoBitrate, int sampleRate, int channels, out string error)
        {
            error = null;
            var w = new MfMp4Writer(width, height);
            try
            {
                Check(MFStartup(0x00020070, 0), "MFStartup");
                Check(MFCreateAttributes(out var attributes, 2), "MFCreateAttributes");
                Guid disableThrottling = K("08b845d8-2b74-4afe-9d53-be16d2d5ae4f"); attributes.SetUINT32(ref disableThrottling, 1);
                Check(MFCreateSinkWriterFromURL(path, IntPtr.Zero, attributes, out w.writer), "MFCreateSinkWriterFromURL");

                // video: H.264 out, BGRA in
                Check(MFCreateMediaType(out var vOut), "MFCreateMediaType");
                Set(vOut, MajorType, Video); Set(vOut, Subtype, H264); U32(vOut, AvgBitrate, (uint)videoBitrate); U32(vOut, Interlace, 2);
                U64(vOut, FrameSize, Pack(width, height)); U64(vOut, FrameRate, Pack(fps, 1)); U64(vOut, PixelAspect, Pack(1, 1));
                Check(w.writer.AddStream(vOut, out w.videoStream), "AddStream(video)");
                Check(MFCreateMediaType(out var vIn), "MFCreateMediaType");
                Set(vIn, MajorType, Video); Set(vIn, Subtype, Rgb32); U32(vIn, Interlace, 2);
                U64(vIn, FrameSize, Pack(width, height)); U64(vIn, FrameRate, Pack(fps, 1)); U64(vIn, PixelAspect, Pack(1, 1));
                U32(vIn, DefaultStride, unchecked((uint)(-(width * 4))));   // negative stride = bottom-up rows, as ReadPixels returns them
                U32(vIn, AllSamplesIndependent, 1);
                Check(w.writer.SetInputMediaType(w.videoStream, vIn, null), "SetInputMediaType(video)");

                // audio: AAC out, PCM in
                if (sampleRate > 0 && channels > 0)
                {
                    Check(MFCreateMediaType(out var aOut), "MFCreateMediaType");
                    Set(aOut, MajorType, Audio); Set(aOut, Subtype, Aac); U32(aOut, Bits, 16); U32(aOut, SampleRate, (uint)sampleRate); U32(aOut, Channels, (uint)channels);
                    U32(aOut, BytesPerSecond, 24000); U32(aOut, AacPayload, 0); U32(aOut, AacProfile, 0x29);
                    Check(w.writer.AddStream(aOut, out w.audioStream), "AddStream(audio)");
                    Check(MFCreateMediaType(out var aIn), "MFCreateMediaType");
                    Set(aIn, MajorType, Audio); Set(aIn, Subtype, Pcm); U32(aIn, Bits, 16); U32(aIn, SampleRate, (uint)sampleRate); U32(aIn, Channels, (uint)channels);
                    U32(aIn, BlockAlign, (uint)(channels * 2)); U32(aIn, BytesPerSecond, (uint)(sampleRate * channels * 2));
                    Check(w.writer.SetInputMediaType(w.audioStream, aIn, null), "SetInputMediaType(audio)");
                }
                Check(w.writer.BeginWriting(), "BeginWriting");
                w.started = true;
                return w;
            }
            catch (Exception ex) { error = ex.Message; w.Dispose(); return null; }
        }

        static ulong Pack(int high, int low) => ((ulong)(uint)high << 32) | (uint)low;
        static void Set(IMFAttributes a, Guid key, Guid value) => Check(a.SetGUID(ref key, ref value), "SetGUID");
        static void U32(IMFAttributes a, Guid key, uint value) => Check(a.SetUINT32(ref key, value), "SetUINT32");
        static void U64(IMFAttributes a, Guid key, ulong value) => Check(a.SetUINT64(ref key, value), "SetUINT64");
        static void Check(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " 失败 (0x" + hr.ToString("X8") + ")"); }

        /// <summary>One frame: width*height*4 bytes, BGRA, bottom-up. Times are in 100 ns units.</summary>
        public bool WriteVideo(byte[] bgra, long time, long duration) => Write(videoStream, bgra, bgra.Length, time, duration);

        public bool WriteAudio(byte[] pcm16, int length, long time, long duration) => audioStream >= 0 && Write(audioStream, pcm16, length, time, duration);

        bool Write(int stream, byte[] data, int length, long time, long duration)
        {
            if (!started || finished || length <= 0) return false;
            IMFMediaBuffer buffer = null; IMFSample sample = null;
            try
            {
                Check(MFCreateMemoryBuffer((uint)length, out buffer), "MFCreateMemoryBuffer");
                Check(buffer.Lock(out IntPtr target, out _, out _), "Lock");
                Marshal.Copy(data, 0, target, length);
                buffer.Unlock(); buffer.SetCurrentLength(length);
                Check(MFCreateSample(out sample), "MFCreateSample");
                Check(sample.AddBuffer(buffer), "AddBuffer"); sample.SetSampleTime(time); sample.SetSampleDuration(duration);
                Check(writer.WriteSample(stream, sample), "WriteSample");
                return true;
            }
            catch (Exception ex) { Error = ex.Message; return false; }
            finally { if (sample != null) Marshal.ReleaseComObject(sample); if (buffer != null) Marshal.ReleaseComObject(buffer); }
        }

        /// <summary>Finishes the file (writes the index) and releases everything.</summary>
        public bool Finish()
        {
            if (!started || finished) return false;
            finished = true;
            try { Check(writer.Finalize_(), "Finalize"); return true; }
            catch (Exception ex) { Error = ex.Message; return false; }
            finally { Dispose(); }
        }

        public void Dispose()
        {
            if (writer != null) { Marshal.ReleaseComObject(writer); writer = null; }
            if (!shutdown) { shutdown = true; try { MFShutdown(); } catch (Exception) { } }
        }
    }
}
#else
namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>Only Windows has the built-in encoder; elsewhere export falls back to ffmpeg.</summary>
    public sealed class MfMp4Writer : IDisposable
    {
        public string Error => null;
        public static MfMp4Writer Create(string path, int width, int height, int fps, int videoBitrate, int sampleRate, int channels, out string error) { error = "此系统没有内置编码器"; return null; }
        public bool WriteVideo(byte[] bgra, long time, long duration) => false;
        public bool WriteAudio(byte[] pcm16, int length, long time, long duration) => false;
        public bool Finish() => false;
        public void Dispose() { }
    }
}
#endif
