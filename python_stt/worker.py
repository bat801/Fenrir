"""
Fenrir STT worker — загружает Whisper один раз и распознаёт WAV по запросу.

Протокол (по одной JSON-строке):
  stdout при старте: {"ready": true, "model": "small"}
  stdout на запрос:  {"ok": true, "text": "..."}
  ошибка:            {"ok": false, "error": "..."}

Запрос — путь к WAV-файлу в одной строке stdin.
Строка "__exit__" завершает воркер.
"""

import json
import os
import sys

MODEL_SIZE = os.environ.get("FENRIR_WHISPER_MODEL", "small")


def emit(payload):
    print(json.dumps(payload, ensure_ascii=False), flush=True)


def main():
    sys.stdin.reconfigure(encoding="utf-8")
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

    try:
        from faster_whisper import WhisperModel
        model = WhisperModel(MODEL_SIZE, device="cpu", compute_type="int8")
    except Exception as exc:
        emit({"ready": False, "error": str(exc)})
        return

    emit({"ready": True, "model": MODEL_SIZE})

    for line in sys.stdin:
        wav_path = line.strip().lstrip("\ufeff")

        if not wav_path:
            continue

        if wav_path in ("__exit__", "exit", "quit"):
            break

        if not os.path.exists(wav_path):
            emit({"ok": False, "error": f"file not found: {wav_path}"})
            continue

        try:
            segments, _ = model.transcribe(wav_path, language="ru", beam_size=5)
            text = " ".join(segment.text for segment in segments).strip()
            emit({"ok": True, "text": text})
        except Exception as exc:
            emit({"ok": False, "error": str(exc)})


if __name__ == "__main__":
    main()
