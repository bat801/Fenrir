using System.Runtime.InteropServices;
using System.Text;

namespace Fenrir.Core.WakeWord;

/// <summary>
/// Минимальная обёртка над нативным libvosk. Managed-пакет Vosk маршалит
/// строки как ANSI, поэтому кириллическая грамматика превращается в «??????».
/// Здесь все строки передаются в UTF-8.
/// </summary>
internal static class VoskNative
{
    private const string Library = "libvosk";

    [DllImport(Library, EntryPoint = "vosk_model_new")]
    private static extern IntPtr ModelNew(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string modelPath);

    [DllImport(Library, EntryPoint = "vosk_model_free")]
    private static extern void ModelFree(IntPtr model);

    [DllImport(Library, EntryPoint = "vosk_recognizer_new_grm")]
    private static extern IntPtr RecognizerNewGrm(
        IntPtr model,
        float sampleRate,
        byte[] grammar);

    [DllImport(Library, EntryPoint = "vosk_recognizer_free")]
    private static extern void RecognizerFree(IntPtr recognizer);

    [DllImport(Library, EntryPoint = "vosk_recognizer_accept_waveform")]
    private static extern int RecognizerAcceptWaveform(
        IntPtr recognizer,
        byte[] data,
        int length);

    [DllImport(Library, EntryPoint = "vosk_recognizer_result")]
    private static extern IntPtr RecognizerResult(IntPtr recognizer);

    [DllImport(Library, EntryPoint = "vosk_recognizer_partial_result")]
    private static extern IntPtr RecognizerPartialResult(IntPtr recognizer);

    [DllImport(Library, EntryPoint = "vosk_recognizer_final_result")]
    private static extern IntPtr RecognizerFinalResult(IntPtr recognizer);

    [DllImport(Library, EntryPoint = "vosk_recognizer_reset")]
    private static extern void RecognizerReset(IntPtr recognizer);

    public static IntPtr CreateModel(string path)
    {
        IntPtr handle = ModelNew(path);

        if (handle == IntPtr.Zero)
            throw new InvalidOperationException(
                $"Не удалось загрузить модель Vosk: {path}");

        return handle;
    }

    public static void FreeModel(IntPtr handle)
    {
        if (handle != IntPtr.Zero)
            ModelFree(handle);
    }

    public static IntPtr CreateRecognizer(
        IntPtr model,
        float sampleRate,
        string grammar)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(grammar);
        byte[] terminated = new byte[utf8.Length + 1];
        Buffer.BlockCopy(utf8, 0, terminated, 0, utf8.Length);

        IntPtr handle = RecognizerNewGrm(model, sampleRate, terminated);

        if (handle == IntPtr.Zero)
            throw new InvalidOperationException(
                "Не удалось создать Vosk recognizer.");

        return handle;
    }

    public static void FreeRecognizer(IntPtr handle)
    {
        if (handle != IntPtr.Zero)
            RecognizerFree(handle);
    }

    public static bool Accept(IntPtr recognizer, byte[] data, int length)
        => RecognizerAcceptWaveform(recognizer, data, length) == 1;

    public static string Result(IntPtr recognizer)
        => ReadString(RecognizerResult(recognizer));

    public static string PartialResult(IntPtr recognizer)
        => ReadString(RecognizerPartialResult(recognizer));

    public static string FinalResult(IntPtr recognizer)
        => ReadString(RecognizerFinalResult(recognizer));

    public static void Reset(IntPtr recognizer)
        => RecognizerReset(recognizer);

    private static string ReadString(IntPtr pointer)
        => pointer == IntPtr.Zero
            ? string.Empty
            : Marshal.PtrToStringUTF8(pointer) ?? string.Empty;
}

internal sealed class VoskModel : IDisposable
{
    private IntPtr _handle;

    public VoskModel(string modelPath)
    {
        _handle = VoskNative.CreateModel(modelPath);
    }

    public IntPtr Handle => _handle;

    public void Dispose()
    {
        VoskNative.FreeModel(_handle);
        _handle = IntPtr.Zero;
    }
}

internal sealed class VoskGrammarRecognizer : IDisposable
{
    private IntPtr _handle;

    public VoskGrammarRecognizer(
        VoskModel model,
        float sampleRate,
        string grammar)
    {
        _handle = VoskNative.CreateRecognizer(model.Handle, sampleRate, grammar);
    }

    public bool AcceptWaveform(byte[] data, int length)
        => VoskNative.Accept(_handle, data, length);

    public string Result() => VoskNative.Result(_handle);

    public string PartialResult() => VoskNative.PartialResult(_handle);

    public string FinalResult() => VoskNative.FinalResult(_handle);

    public void Reset() => VoskNative.Reset(_handle);

    public void Dispose()
    {
        VoskNative.FreeRecognizer(_handle);
        _handle = IntPtr.Zero;
    }
}
