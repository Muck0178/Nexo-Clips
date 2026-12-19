using NAudio.Wave;
namespace NexoClips;

public partial class MainWindow
{
    bool Tones => cfg.ToneError || cfg.ToneSave || cfg.ToneStart;
    void PlayEffect(Alert type)
    {
        if (rec?.CanPlayTone == false || movie?.CanPlayTone == false || finishing)
            return;
        if (!(type switch
        {
            Alert.Active or Alert.Recording => cfg.ToneStart,
            Alert.Failure => cfg.ToneError,
            Alert.Saved or Alert.MovieSaved or Alert.PhotoSaved => cfg.ToneSave,
            _ => false
        }))
            return;
        try
        {
            var output = new WaveOutEvent();
            var buffer = new BufferedWaveProvider(new WaveFormat(24000, 16, 1)) { ReadFully = false };
            byte[] samples = new byte[4800];
            double level = Math.Clamp(cfg.ToneVolume, 0, 100) * 150;
            // Breve clic amortiguado, sin archivo musical.
            for (int i = 0; i < 2400; i++)
            {
                double value = Math.Exp(-i / 450d) * Math.Sin(i * (type == Alert.Failure ? .07 : type == Alert.Active ? .15 : .24));
                BitConverter.TryWriteBytes(samples.AsSpan(i * 2), (short)(level * value));
            }
            buffer.AddSamples(samples, 0, samples.Length);
            output.PlaybackStopped += (_, _) => output.Dispose();
            output.Init(buffer);
            output.Play();
        }
        catch (Exception e) { Log.Write("Sonido", e); }
    }
}
