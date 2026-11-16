import httpx
from .config import https_url


class ApiClient:
    def __init__(self, base, token="", scheme="TtsAgent"):
        self.client = httpx.Client(base_url=https_url(base).rstrip("/") + "/", timeout=40,
            headers={"Authorization": f"{scheme} {token}"} if token else {}, follow_redirects=False)

    def post(self, path, body=None):
        response = self.client.post(path, json=body or {})
        response.raise_for_status()
        result = response.json()
        if not result.get("success"):
            raise RuntimeError("Backend rejected the operation")
        return result.get("data")

    def close(self):
        self.client.close()
