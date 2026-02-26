using Windows.Media.Core;
using Windows.Media.Playback;

namespace BeamMeUpScotty.Services;

public sealed class AudioService : IAudioService
{
    private readonly Dictionary<string, MediaPlayer> _players = new();
    private readonly ILogger<AudioService> _logger;

    public AudioService(ILogger<AudioService> logger)
    {
        _logger = logger;
        try
        {
            _players["retrieve"] = CreatePlayer("ms-appx:///Assets/Audio/1.mp3");
            _players["upload"] = CreatePlayer("ms-appx:///Assets/Audio/2.mp3");
            _players["success"] = CreatePlayer("ms-appx:///Assets/Audio/3.mp3");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AudioService init failed");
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
            _logger.LogWarning(ex, "AudioService.Play failed for '{SoundKey}'", soundKey);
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
