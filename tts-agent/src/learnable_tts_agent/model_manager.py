import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import httpx
from .config import https_url


def digest(path):
    h = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(block)
    return h.hexdigest()


def validate_manifest(manifest):
    for field in ("modelId", "modelVersion", "license", "provenance"):
        if not isinstance(manifest.get(field), str) or not manifest[field].strip():
            raise ValueError(f"Manifest requires {field}")
    if not re.fullmatch(r"[A-Za-z0-9_-][A-Za-z0-9_.-]{0,99}", manifest["modelVersion"]) or manifest["modelVersion"].endswith("."):
        raise ValueError("Invalid model version")
    files = manifest.get("files", [])
    if not 0 < len(files) <= 2000:
        raise ValueError("Manifest requires 1–2000 files")
    seen = set()
    reserved = {"CON", "PRN", "AUX", "NUL", *(f"COM{i}" for i in range(1, 10)), *(f"LPT{i}" for i in range(1, 10))}
    for item in files:
        name = item["path"]
        path = PurePosixPath(name)
        if path.is_absolute() or str(path) != name or len(path.parts) > 12 or any(
                not re.fullmatch(r"[A-Za-z0-9_-][A-Za-z0-9_.-]{0,150}", part) or part.endswith(".") or part.split(".")[0].upper() in reserved for part in path.parts):
            raise ValueError("Unsafe package path")
        if name.casefold() in seen or name.casefold() in {"manifest.json", "manifest.sha256"} or name.lower().endswith(".part"):
            raise ValueError("Duplicate or reserved package path")
        seen.add(name.casefold())
        if not isinstance(item["size"], int) or not 0 < item["size"] <= 20 * 1024**3 or not re.fullmatch(r"[0-9a-fA-F]{64}", item["sha256"]):
            raise ValueError("Invalid package integrity metadata")
        https_url(item["url"])


def download(url, checksum, root):
    if not re.fullmatch(r"[0-9a-fA-F]{64}", checksum):
        raise ValueError("Supply an operator-verified manifest SHA-256")
    with httpx.Client(timeout=60, follow_redirects=False) as client:
        raw = bytearray()
        with client.stream("GET", https_url(url)) as response:
            response.raise_for_status()
            for block in response.iter_bytes():
                raw.extend(block)
                if len(raw) > 1024**2:
                    raise ValueError("Manifest exceeds 1 MB")
        if hashlib.sha256(raw).hexdigest() != checksum.lower():
            raise ValueError("Manifest checksum mismatch")
        manifest = json.loads(raw)
        validate_manifest(manifest)
        folder = root / manifest["modelVersion"]
        folder.mkdir(parents=True, exist_ok=True)
        for item in manifest["files"]:
            target = folder / item["path"]
            if not target.resolve().is_relative_to(folder.resolve()):
                raise ValueError("Package path resolves outside the cache")
            target.parent.mkdir(parents=True, exist_ok=True)
            if target.is_file() and target.stat().st_size == item["size"] and digest(target) == item["sha256"].lower():
                continue
            partial = target.with_name(target.name + ".part")
            offset = partial.stat().st_size if partial.exists() else 0
            if offset == item["size"] and digest(partial) == item["sha256"].lower():
                os.replace(partial, target)
                continue
            if offset >= item["size"]:
                partial.unlink()
                offset = 0
            with client.stream("GET", item["url"], headers={"Range": f"bytes={offset}-"} if offset else {}) as response:
                response.raise_for_status()
                resume = offset > 0 and response.status_code == 206
                if resume and not response.headers.get("content-range", "").startswith(f"bytes {offset}-"):
                    raise ValueError("Invalid resume response")
                size = offset if resume else 0
                with partial.open("ab" if resume else "wb") as output:
                    for block in response.iter_bytes():
                        size += len(block)
                        if size > item["size"]:
                            raise ValueError("File exceeds declared size")
                        output.write(block)
            if partial.stat().st_size != item["size"] or digest(partial) != item["sha256"].lower():
                partial.unlink(missing_ok=True)
                raise ValueError("Model file checksum mismatch")
            os.replace(partial, target)
        (folder / "manifest.json").write_bytes(raw)
        (folder / "manifest.sha256").write_text(checksum.lower(), encoding="ascii")
        return folder


def verify(folder):
    if digest(folder / "manifest.json") != (folder / "manifest.sha256").read_text(encoding="ascii").strip():
        raise ValueError("Cached manifest changed")
    manifest = json.loads((folder / "manifest.json").read_bytes())
    validate_manifest(manifest)
    for item in manifest["files"]:
        path = folder / item["path"]
        if path.is_symlink() or not path.resolve().is_relative_to(folder.resolve()) or path.stat().st_size != item["size"] or digest(path) != item["sha256"].lower():
            raise ValueError("Cached model failed integrity verification")
    return manifest
