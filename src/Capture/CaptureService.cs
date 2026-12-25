namespace NexoClips;

enum CaptureState
{
    Idle, Waiting, Starting, Active, Reconnecting, Saving, Failed
}
enum MovieState
{
    Idle, Recording, Finishing
}
enum PhotoState
{
    Idle, Selecting
}
sealed class CaptureService
{
    internal CaptureState State;
    internal CaptureState Transfer;
    internal MovieState Movie;
    internal PhotoState Photo;
    internal Recorder? Recorder;
    internal Profile? Running;
    internal bool Alternate;
    internal int Retries;
    internal long RetryAt;
    internal bool Recover(string error, bool single)
    {
        if (Running?.Exe != "" || Retries >= 3)
            return false;
        if (!Alternate && !error.Contains("887a0026", StringComparison.OrdinalIgnoreCase) && !error.Contains("AcquireNextFrame", StringComparison.OrdinalIgnoreCase))
            return false;
        Retries++;
        Alternate = Retries != 2 && single;
        RetryAt = Environment.TickCount64 + Retries * 600;
        return true;
    }
    internal void Stop()
    {
        Recorder?.Dispose();
        Recorder = null;
        Running = null;
    }
    internal bool Sync(Profile? target, IntPtr actual, IntPtr expected, bool alive)
    {
        return !(target == Running && (actual == 0 || alive && actual == expected));
    }
    internal void Start(Profile target, IntPtr handle, int pid, bool quiet, bool microphoneMuted)
    {
        Running = target with
        {
        };
        Recorder = new Recorder(Running, window: handle, pid: pid, quiet: quiet, graphics: Alternate && handle == 0, microphoneMuted: microphoneMuted);
    }
}
