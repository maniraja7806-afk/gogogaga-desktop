using System.Speech.Recognition;
using System.Speech.Synthesis;

namespace GogoGaga.Windows.Services;

public sealed class LocalSpeechService : IDisposable
{
    private SpeechSynthesizer? _synthesizer;
    private SpeechRecognitionEngine? _recognizer;

    public bool IsSpeaking { get; private set; }
    public bool IsListening { get; private set; }

    public event EventHandler<string>? SpeechRecognized;
    public event EventHandler<bool>? ListeningStateChanged;

    public void Speak(string text, int rate = 0)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        StopSpeaking();

        _synthesizer ??= new SpeechSynthesizer();
        _synthesizer.Rate = Math.Clamp(rate, -5, 5);
        _synthesizer.SpeakCompleted += (_, _) => IsSpeaking = false;
        IsSpeaking = true;
        _synthesizer.SpeakAsync(text);
    }

    public void StopSpeaking()
    {
        _synthesizer?.SpeakAsyncCancelAll();
        IsSpeaking = false;
    }

    public (bool Started, string? Error) StartVoiceTyping(bool explicitPermissionGranted)
    {
        if (!explicitPermissionGranted)
            return (false, "Explicit microphone permission is required before starting voice typing.");

        if (IsListening) return (true, null);

        try
        {
            _recognizer = new SpeechRecognitionEngine();
            _recognizer.LoadGrammar(new DictationGrammar());
            _recognizer.SetInputToDefaultAudioDevice();
            _recognizer.SpeechRecognized += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Result?.Text))
                    SpeechRecognized?.Invoke(this, e.Result.Text);
            };
            _recognizer.RecognizeAsync(RecognizeMode.Multiple);
            IsListening = true;
            ListeningStateChanged?.Invoke(this, true);
            return (true, null);
        }
        catch (Exception ex)
        {
            StopVoiceTyping();
            return (false, $"Microphone/speech recognizer unavailable: {ex.Message}");
        }
    }

    public void StopVoiceTyping()
    {
        if (_recognizer != null)
        {
            try
            {
                _recognizer.RecognizeAsyncStop();
                _recognizer.Dispose();
            }
            catch { }
            _recognizer = null;
        }
        if (IsListening)
        {
            IsListening = false;
            ListeningStateChanged?.Invoke(this, false);
        }
    }

    public void Dispose()
    {
        StopSpeaking();
        StopVoiceTyping();
        _synthesizer?.Dispose();
    }
}
