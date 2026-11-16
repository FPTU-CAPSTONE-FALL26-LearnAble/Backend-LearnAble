import argparse
import getpass
import json
import logging
import os
from pathlib import Path
import signal
import threading
import keyring
from .api_client import ApiClient
from .config import api_url, cache_root
from .model_manager import download, verify, digest
from .inference.vieneu_adapter import VieNeuAdapter, SmokeAdapter, from_package, cuda_info
from .job_worker import run


def main():
    parser = argparse.ArgumentParser(description="LearnAble outbound-only TTS agent")
    parser.add_argument("--sdk-path", type=Path, default=os.environ.get("LEARNABLE_VIENEU_PATH"))
    commands = parser.add_subparsers(dest="command", required=True)
    pair = commands.add_parser("pair")
    pair.add_argument("--device-name", required=True)
    pair.add_argument("--model-version", default="ngoc-huyen-kaggle-20261108")
    pair.add_argument("--identifier", required=True)
    model = commands.add_parser("download-model")
    model.add_argument("--manifest-url", required=True)
    model.add_argument("--manifest-sha256", required=True)
    commands.add_parser("doctor")
    worker = commands.add_parser("run")
    worker.add_argument("--model-dir", type=Path)
    worker.add_argument("--adapter-dir", type=Path)
    worker.add_argument("--adapter-sha256")
    worker.add_argument("--model-version", default="ngoc-huyen-kaggle-20261108")
    worker.add_argument("--preset-voice")
    worker.add_argument("--smoke", action="store_true")
    args = parser.parse_args()
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")
    try:
        if args.command == "doctor":
            print(json.dumps(cuda_info(), indent=2))
        elif args.command == "download-model":
            print(download(args.manifest_url, args.manifest_sha256, cache_root()))
        elif args.command == "pair":
            url = api_url()
            login = ApiClient(url)
            try:
                account = login.post("auth/login", {"identifier": args.identifier, "password": getpass.getpass("Password: ")})
                if account["role"] != "Lecturer" or account.get("mustChangePassword"):
                    raise RuntimeError("An active lecturer account without a pending password change is required")
                api = ApiClient(url, account["accessToken"], "Bearer")
                try:
                    device = api.post("tts-agents/register", {"deviceName": args.device_name, "agentVersion": "0.1.0", "modelVersion": args.model_version})
                    keyring.set_password("LearnAble.TTS", url, device["token"])
                    print(f"Paired until {device['expiresAt']}. Re-pair to rotate; revoke unused devices in the web page.")
                finally:
                    api.close()
            finally:
                login.close()
        else:
            if args.smoke:
                adapter = SmokeAdapter()
                logging.warning("SMOKE MODE: silent protocol-test audio only")
            elif args.model_dir:
                adapter = from_package(args.model_dir, verify(args.model_dir), args.sdk_path)
            elif args.adapter_dir and args.adapter_sha256:
                if digest(args.adapter_dir / "adapter_model.safetensors") != args.adapter_sha256.lower():
                    raise ValueError("Local Kaggle adapter checksum mismatch")
                adapter = VieNeuAdapter("pnnbao-ump/VieNeu-TTS-0.3B", args.adapter_dir, args.model_version, args.preset_voice, args.sdk_path)
            else:
                parser.error("Provide --model-dir, or --adapter-dir with --adapter-sha256 for the existing local Kaggle environment")
            try:
                url = api_url()
                token = keyring.get_password("LearnAble.TTS", url)
                if not token:
                    raise RuntimeError("Pair this device first")
                api = ApiClient(url, token)
                stop = threading.Event()
                signal.signal(signal.SIGINT, lambda *_: stop.set())
                signal.signal(signal.SIGTERM, lambda *_: stop.set())
                try:
                    run(api, adapter, stop)
                finally:
                    api.close()
            finally:
                if hasattr(adapter, "close"):
                    adapter.close()
    except Exception as error:
        # SDK/httpx exception messages can contain private text or signed URLs. Do not print them.
        parser.exit(1, f"Operation failed ({type(error).__name__}); check pairing, model files and runtime compatibility.\n")


if __name__ == "__main__":
    main()
