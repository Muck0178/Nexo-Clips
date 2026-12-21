// Captura únicamente el árbol del PID indicado. Sin acceso al proceso no se sustituye por el audio general.
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wasapi.CoreAudioApi.Interfaces;
using NAudio.Wave;
namespace NexoClips;

// WASAPI process loopback, activated on a worker thread to avoid blocking WPF.
internal sealed class ProcessSound : IDisposable
{
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct Variant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public int Length;
        [FieldOffset(16)] public IntPtr Data;
    }
    [DllImport("Mmdevapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int ActivateAudioInterfaceAsync(string path, ref Guid iid, ref Variant parameters,
     IActivateAudioInterfaceCompletionHandler handler, out IActivateAudioInterfaceAsyncOperation operation);
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    sealed class Handler : IActivateAudioInterfaceCompletionHandler
    {
        internal readonly TaskCompletionSource<IAudioClient> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void ActivateCompleted(IActivateAudioInterfaceAsyncOperation op)
        {
            try
            {
                op.GetActivateResult(out int hr, out object obj);
                Marshal.ThrowExceptionForHR(hr);
                Result.TrySetResult((IAudioClient)obj);
            }
            catch (Exception ex) { Result.TrySetException(ex); }
        }
    }
    readonly ManualResetEvent stop = new(false);
    readonly Task worker;
    public ProcessSound(int pid, WaveFormat format, Action<byte[]> push, Action<string> error, bool exclude = false)
    {
        worker = Task.Run(async () =>
        {
            try
            {
                Guid iid = typeof(IAudioClient).GUID;
                var handler = new Handler();
                var args = new Variant { Type = 65, Length = 12, Data = Marshal.AllocCoTaskMem(12) };
                try
                {
                    Marshal.Copy(new int[] { 1, pid, exclude ? 1 : 0 }, 0, args.Data, 3);
                    Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback", ref iid, ref args, handler, out var op));
                    using var client = new AudioClient(await handler.Result.Task.WaitAsync(TimeSpan.FromSeconds(6)));
                    GC.KeepAlive(op);
                    if (stop.WaitOne(0))
                        return;
                    using var ready = new AutoResetEvent(false);
                    client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.Loopback | AudioClientStreamFlags.EventCallback | AudioClientStreamFlags.AutoConvertPcm, 200000, 0, format, Guid.Empty);
                    client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
                    var capture = client.AudioCaptureClient;
                    client.Start();
                    WaitHandle[] handles = [stop, ready];
                    while (WaitHandle.WaitAny(handles) == 1)
                    {
                        while (capture.GetNextPacketSize() > 0)
                        {
                            var ptr = capture.GetBuffer(out int frames, out var flags);
                            try
                            {
                                byte[] packet = new byte[frames * format.BlockAlign];
                                if ((flags & AudioClientBufferFlags.Silent) == 0)
                                    Marshal.Copy(ptr, packet, 0, packet.Length);
                                push(packet);
                            }
                            finally { capture.ReleaseBuffer(frames); }
                        }
                    }
                    client.Stop();
                }
                finally { Marshal.FreeCoTaskMem(args.Data); }
            }
            catch (Exception ex) { error((Spanish ? $"Audio del juego ({ex.HResult:X8}) · {ex.Message}. Puedes desactivar el sonido del juego en Audio." : $"Game audio ({ex.HResult:X8}) · {ex.Message}. You can disable game sound in Audio.")); }
        });
    }
    public void Dispose()
    {
        stop.Set();
        _ = worker.ContinueWith(_ => stop.Dispose());
    }
}
