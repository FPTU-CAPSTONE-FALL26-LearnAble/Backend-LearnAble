import logging
from pathlib import Path
import random
import tempfile
import threading
import time
import httpx
from .audio_validation import validate
from .config import https_url

log = logging.getLogger(__name__)


def upload(url, path):
    # Isolated client prevents forwarding backend credentials to S3.
    with path.open("rb") as stream, httpx.Client(timeout=120, follow_redirects=False) as client:
        response = client.put(https_url(url), content=stream, headers={"Content-Type": "audio/wav", "Content-Length": str(path.stat().st_size)})
        response.raise_for_status()


def process(api, job, adapter, stop):
    prefix = f"tts-jobs/{job['jobId']}"
    lease = {"leaseToken": job["leaseToken"]}
    if job["modelId"] != adapter.model_id or job["modelVersion"] != adapter.model_version:
        api.post(prefix + "/fail", {**lease, "retryable": False})
        raise ValueError("Claimed job needs a different verified model")
    done, lost = threading.Event(), threading.Event()
    def renew():
        while not done.wait(15):
            try:
                api.post(prefix + "/heartbeat", lease)
            except Exception:
                lost.set()
                return
    heartbeat = threading.Thread(target=renew, daemon=True)
    heartbeat.start()
    started = time.monotonic()
    try:
        with tempfile.TemporaryDirectory(prefix="learnable-tts-") as folder:
            output = Path(folder) / "audio.wav"
            adapter.synthesize(job["textSnapshot"], job["voiceId"], job["speed"], output)
            validate(output)
            if lost.is_set() or stop.is_set():
                raise RuntimeError("Lease lost or shutdown requested")
            link = api.post(prefix + "/upload-url", lease)
            upload(link["url"], output)
            if lost.is_set():
                raise RuntimeError("Lease lost during upload")
            for attempt in range(3):
                try:
                    api.post(prefix + "/complete", lease)
                    break
                except Exception:
                    if attempt == 2:
                        raise
                    stop.wait(2**attempt)
        log.info("Completed job %s in %.1fs", job["jobId"], time.monotonic() - started)
    except Exception as error:
        log.warning("Job %s failed (%s)", job["jobId"], type(error).__name__)
        if not lost.is_set():
            try:
                api.post(prefix + "/fail", {**lease, "retryable": True})
            except Exception:
                pass  # Lease expiry safely recovers work after disconnection.
    finally:
        done.set()
        heartbeat.join(timeout=45)


def run(api, adapter, stop):
    import json
    delay = 2
    while not stop.is_set():
        try:
            api.post("tts-agents/heartbeat", {"modelVersion": adapter.model_version, "capabilities": json.dumps(adapter.capabilities)})
            job = api.post("tts-agents/jobs/claim")
            if job:
                log.info("Processing job %s", job["jobId"])
                process(api, job, adapter, stop)
            else:
                stop.wait(5)
            delay = 2
        except Exception as error:
            if isinstance(error, httpx.HTTPStatusError) and error.response.status_code == 401:
                log.error("Device credentials expired or revoked; pair again")
                return
            log.warning("Connection failed (%s); retrying", type(error).__name__)
            stop.wait(delay + random.random())
            delay = min(delay * 2, 60)
