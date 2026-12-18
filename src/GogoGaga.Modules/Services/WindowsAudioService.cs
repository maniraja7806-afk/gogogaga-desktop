using NAudio.CoreAudioApi;

namespace GogoGaga.Modules.Services;

public sealed record AudioEndpointSnapshot(
    int MasterVolumePercent,
    bool IsOutputMuted,
    string OutputDeviceName,
    bool HasInputDevice,
    string InputDeviceName,
    bool IsInputMuted);

public sealed class WindowsAudioService : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();

    public AudioEndpointSnapshot GetSnapshot()
    {
        int vol = 0;
        bool outMuted = false;
        string outName = "No Output Device";
        bool hasIn = false;
        string inName = "No Microphone";
        bool inMuted = false;

        try
        {
            using var render = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            outName = render.FriendlyName;
            vol = (int)Math.Clamp(Math.Round(render.AudioEndpointVolume.MasterVolumeLevelScalar * 100f), 0, 100);
            outMuted = render.AudioEndpointVolume.Mute;
        }
        catch { }

        try
        {
            using var capture = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            hasIn = true;
            inName = capture.FriendlyName;
            inMuted = capture.AudioEndpointVolume.Mute;
        }
        catch { }

        return new AudioEndpointSnapshot(vol, outMuted, outName, hasIn, inName, inMuted);
    }

    public void SetMasterVolume(int percent)
    {
        try
        {
            using var render = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            render.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(percent, 0, 100) / 100f;
        }
        catch { }
    }

    public bool ToggleOutputMute()
    {
        try
        {
            using var render = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            bool next = !render.AudioEndpointVolume.Mute;
            render.AudioEndpointVolume.Mute = next;
            return next;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose() => _enumerator.Dispose();
}
