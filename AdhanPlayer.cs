using System.IO;
using System.Media;
using System.Windows.Media;

namespace MawaqitAlexandria;

public sealed class AdhanPlayer
{
    private readonly MediaPlayer _player = new();

    public void SetVolume(double volume)
    {
        _player.Volume = Math.Clamp(volume, 0.0, 1.0);
    }

    public bool Play(string? filePath, double volume)
    {
        SetVolume(volume);

        if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
        {
            try
            {
                _player.Stop();
                _player.Open(new Uri(filePath));
                _player.Play();
                return true;
            }
            catch
            {
                // Fall back to system chime below
            }
        }

        SystemSounds.Asterisk.Play();
        return false;
    }

    public void Stop()
    {
        try
        {
            _player.Stop();
        }
        catch
        {
            // Ignore
        }
    }
}
