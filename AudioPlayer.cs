using System;
using System.Runtime.InteropServices;
using NAudio.Wave;
using STTApp;

public class AudioPlayer : IDisposable
{
    private readonly MainForm _form;
    private IWavePlayer _outputDevice;
    private AudioFileReader _audioFile;

    public event Action<TimeSpan> PositionChanged; // событие для обновления прогрессбара
    public event Action PlaybackPaused;           // событие конца воспроизведения


    private System.Windows.Forms.Timer _timer;

    public TimeSpan TotalTime => _audioFile?.TotalTime ?? TimeSpan.Zero;
    public TimeSpan CurrentTime => _audioFile?.CurrentTime ?? TimeSpan.Zero;
    public bool IsPlaying => _outputDevice?.PlaybackState == PlaybackState.Playing;

    public void Load(string filePath)
    {
        Stop();
        _audioFile = new AudioFileReader(filePath);
        _outputDevice = new WaveOutEvent();
        _outputDevice.Init(_audioFile);

        _outputDevice.PlaybackStopped += (s, e) =>
        {
            _timer?.Stop();
        };

        _timer = new System.Windows.Forms.Timer { Interval = 100 };
        _timer.Tick += (s, e) => PositionChanged?.Invoke(CurrentTime);
        Console.WriteLine($"аудиофайл {Path.GetFileName(filePath)} загружен");

        
    }

    public void Play()
    {
        if (_outputDevice == null) return;
        _outputDevice.Play();
        _timer?.Start();
    }

    public void Pause()
    {
        _outputDevice?.Pause();
        _timer?.Stop();
        PlaybackPaused?.Invoke();
    }

    public void Stop()
    {
        if (_outputDevice != null)
        {
            _outputDevice.Stop();
            _timer?.Stop();
            _audioFile.Position = 0;
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _outputDevice?.Dispose();
        _audioFile?.Dispose();
    }

    // при изменении трекбара подвинуть время в плеере
    public void ChangeOnTrackBar(TimeSpan trackBarRecievedValue)
    {
        _audioFile.CurrentTime = trackBarRecievedValue;
        PositionChanged?.Invoke(CurrentTime);
    }
}
