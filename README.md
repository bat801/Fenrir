# 🐺 Fenrir

[![CI](https://github.com/bat801/Fenrir/actions/workflows/ci.yml/badge.svg)](https://github.com/bat801/Fenrir/actions/workflows/ci.yml)

Voice-controlled personal assistant for Windows — inspired by J.A.R.V.I.S.

## ✨ What it does

- 🎤 **Voice input** — say «Фенрир» and then a command, or hold Ctrl+Shift to talk
- 🔊 **Voice output** — responds in Russian via Windows TTS
- ⌨️ **Text input** — works in parallel with voice
- 🗂 **Tray icon** — status, settings and exit from the notification area
- 🌐 Open browser (Yandex/Google)
- 🧮 Calculate math expressions (including spoken numbers)
- ⏰ Tell time and date
- ⚙️ System control: volume, mute, lock screen, task manager, shutdown
- 🧹 Cleanup: empty recycle bin and Windows/user temp folders (with confirmation)
- 🎮 AMD shader cache cleanup: DxCache, DxcCache, OglCache, VkCache
- 🧨 Full cleanup: recycle bin, temp files, AMD cache, crash dumps and Windows Error Reporting reports

## 🛠 Tech stack

| Component | Technology |
|-----------|------------|
| Core | C# .NET 8 |
| Voice recognition | Python + faster-whisper (small, persistent worker) |
| Wake word | Vosk + Russian small model |
| Speech synthesis | System.Speech |
| Audio capture | NAudio |
| Tray icon | Windows Forms NotifyIcon |
| Hotkey detection | Win32 API |

## 🚀 Quick start

1. Install [.NET 8 Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) and Python 3.10+
2. Install Python dependencies (creates a persistent venv in `python_stt\.venv`):
   ```bat
   python_stt\setup.bat
   ```
   Or install globally: `pip install -r python_stt/requirements.txt`
3. Build and run `Fenrir.sln` (or launch `Fenrir.exe` from a release folder)
4. For system commands (Task Manager, shutdown) run Fenrir as administrator
5. Install the Vosk wake-word model (the release package already includes it):
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\setup-wake-word.ps1
   ```
6. On the first voice request Whisper downloads the model to `%LOCALAPPDATA%\Fenrir\cache` (~500 MB).
   The model is then kept in memory by a persistent worker, so later commands start faster.
   The model is configured in `config.json` (see below), which Fenrir creates on the first run.

To check which paths, interpreter and configuration are used, run:
```bat
Fenrir.exe --diagnose
```

To inspect how a command is routed without starting voice input, run:
```bat
Fenrir.exe --route "сделай, пожалуйста, генеральную уборку"
```

## ⚙️ Configuration

Fenrir stores its settings in JSON and replaces the old environment variables.
The file is created automatically on the first run:

| What | Where |
|------|-------|
| Default | `%APPDATA%\Fenrir\config.json` |
| Custom file | `Fenrir.exe --config "D:\Fenrir\config.json"` |
| Show active values | `Fenrir.exe --diagnose` |

Comments, trailing commas and unknown fields are allowed. Out-of-range values are clamped,
and Fenrir prints a warning instead of failing to start.

```json
{
  "recognition": {
    "pythonPath": null,
    "model": "small",
    "cacheDirectory": null,
    "usePersistentWorker": true,
    "startupTimeoutSeconds": 300,
    "requestTimeoutSeconds": 120
  },
  "speech": {
    "voice": null,
    "rate": 0,
    "volume": 100
  },
  "system": {
    "shutdownDelaySeconds": 10,
    "volumeStepPercent": 10
  },
  "wakeWord": {
    "enabled": true,
    "modelDirectory": null,
    "phrases": ["фенрир", "фенрир проснись", "хей фенрир", "привет фенрир"],
    "commandSilenceMilliseconds": 1200,
    "commandMaxSeconds": 15,
    "cooldownSeconds": 2,
    "silenceThresholdPercent": 3
  }
}
```

| Field | Default | Meaning |
|-------|---------|---------|
| `recognition.pythonPath` | auto | Path to `python.exe`; `null` enables auto-discovery |
| `recognition.model` | `small` | Whisper model: `tiny`, `base`, `small`, `medium`, `large-v3` |
| `recognition.cacheDirectory` | `%LOCALAPPDATA%\Fenrir\cache` | Where the model is cached |
| `recognition.usePersistentWorker` | `true` | Keep the model loaded between commands |
| `recognition.startupTimeoutSeconds` | `300` | Max wait for the worker to load the model |
| `recognition.requestTimeoutSeconds` | `120` | Max wait for one worker transcription |
| `speech.voice` | auto | Installed TTS voice name; `null` picks a Russian voice |
| `speech.rate` | `0` | Speech rate from `-10` to `10` |
| `speech.volume` | `100` | Speech volume from `0` to `100` |
| `system.shutdownDelaySeconds` | `10` | Delay before shutdown/restart (`0`–`600`) |
| `system.volumeStepPercent` | `10` | Volume change per command (`2`–`100`) |
| `wakeWord.enabled` | `true` | Listen for the wake word |
| `wakeWord.modelDirectory` | auto | Vosk model directory; `null` searches next to the exe and in `%LOCALAPPDATA%` |
| `wakeWord.phrases` | «фенрир»… | Activation phrases understood by Vosk |
| `wakeWord.commandSilenceMilliseconds` | `1200` | Silence that ends command recording (`300`–`5000`) |
| `wakeWord.commandMaxSeconds` | `15` | Maximum command length (`3`–`60`) |
| `wakeWord.cooldownSeconds` | `2` | Pause before another activation (`0`–`30`) |
| `wakeWord.silenceThresholdPercent` | `3` | RMS level treated as silence (`1`–`50`) |

If the Vosk model is missing or the microphone is unavailable, Fenrir keeps working with
Ctrl+Shift voice input and text commands, and prints a warning at startup.

## 🧭 Intent routing

Fenrir uses a deterministic two-stage router:

1. The command is normalized (case, `ё` → `е`, punctuation, extra spaces) and matched by whole tokens, not substrings.
2. Each candidate skill is asked `CanHandle` before execution, so a trigger alone is not enough.

This prevents false matches such as «персона» triggering sleep mode or «очисти кэш браузера» cleaning the AMD shader cache.
Say «что ты умеешь» to list the available skills and example phrases.

## 🗣 Everyday commands

| Phrase | Action |
|--------|--------|
| «Фенрир», «Хей, Фенрир» | Wake word: Fenrir beeps and records the next command |
| «что ты умеешь», «помощь» | List available skills |
| «выход», «выйти», «exit» | Quit |
| «список голосов» | List installed TTS voices |
| «отмени выключение», «отмена перезагрузки» | Cancel a scheduled shutdown or restart |

The tray menu can trigger a command manually, show or hide the console, open `config.json`,
and exit Fenrir. Double-clicking the icon restores the console window.

## 🧹 Cleanup commands

All cleanup actions ask for confirmation first.

| Phrase | What it cleans |
|--------|----------------|
| «очисти мусор», «убери мусор» | Recycle bin + Windows/user temp folders |
| «очисти кэш», «очисти кэш амд», «очисти кэш видеокарты», «шейдерный кэш» | AMD shader cache (`DxCache`, `DxcCache`, `OglCache`, `VkCache`) |
| «генеральная уборка», «полная уборка», «полная очистка», «очисти всё», «приберись» | Everything above + crash dumps + WER reports |

Full cleanup also removes `%LOCALAPPDATA%\CrashDumps`, `%WINDIR%\Minidump`, `%WINDIR%\LiveKernelReports`,
`%WINDIR%\MEMORY.DMP` and Windows Error Reporting queues. Run Fenrir as administrator to clean
system-wide WER data and Windows Temp completely.

## 🧪 Tests

```bash
dotnet test
```

## 📋 Roadmap

- [x] Wake word activation ("Fenrir")
- [ ] Weather & news skills
- [ ] Notes & reminders
- [ ] NLU intent classification
- [ ] Local LLM integration
- [x] System tray icon
- [ ] Web settings dashboard

## 📄 License

MIT
