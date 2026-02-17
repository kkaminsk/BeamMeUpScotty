using Windows.Media.Core;
using Windows.Media.Playback;

namespace BeamMeUpScotty.Services;

public sealed class AudioService : IAudioService
{
    private readonly Dictionary<string, MediaPlayer> _players = new();

    public AudioService()
    {
        try
        {
            _players["retrieve"] = CreatePlayer("ms-appx:///Assets/Audio/1.mp3");
            _players["upload"] = CreatePlayer("ms-appx:///Assets/Audio/2.mp3");
            _players["success"] = CreatePlayer("ms-appx:///Assets/Audio/3.mp3");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AudioService init failed: {ex.Message}");
        }
    }

    public void Play(string soundKey)
    {
        try
        {
            if (_players.TryGetValue(soundKey, out var player))
            {
                player.Position = TimeSpan.Zero;
                player.Play();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AudioService.Play failed for '{soundKey}': {ex.Message}");
        }
    }

    private static MediaPlayer CreatePlayer(string uri)
    {
        var player = new MediaPlayer
        {
            Source = MediaSource.CreateFromUri(new Uri(uri)),
            AutoPlay = false
        };
        return player;
    }
}
