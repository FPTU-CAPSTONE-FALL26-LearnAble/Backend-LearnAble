import wave


def validate(path):
    if not 44 < path.stat().st_size <= 32 * 1024**2:
        raise ValueError("Audio size exceeds the backend contract")
    with wave.open(str(path), "rb") as audio:
        channels, rate, width, frames = audio.getnchannels(), audio.getframerate(), audio.getsampwidth(), audio.getnframes()
        if channels not in (1, 2) or not 8000 <= rate <= 48000 or width != 2 or frames <= 0 or audio.getcomptype() != "NONE":
            raise ValueError("Expected nonempty PCM16 WAV, mono/stereo at 8–48 kHz")
        if len(audio.readframes(frames)) != frames * channels * width:
            raise ValueError("Truncated WAV")
        return frames / rate
