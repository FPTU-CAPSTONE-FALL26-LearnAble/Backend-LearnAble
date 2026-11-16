import os
from pathlib import Path
from urllib.parse import urlsplit


def https_url(value):
    url = urlsplit(value)
    if url.scheme != "https" or not url.hostname or url.username or url.password or url.fragment:
        raise ValueError("Supply an HTTPS URL without embedded credentials")
    return value


def api_url():
    return https_url(os.environ.get("LEARNABLE_API_URL", "")).rstrip("/")


def cache_root():
    return Path(os.environ.get("LEARNABLE_TTS_CACHE", str(Path.home() / ".learnable-tts")))
