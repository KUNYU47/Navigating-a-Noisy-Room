"""Shared ElevenLabs helpers. The API key is read from elevenlab.env (git-ignored) and is
never printed, logged or written anywhere; error text is scrubbed of it before display."""
from __future__ import annotations

import json
import time
import urllib.error
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
API = "https://api.elevenlabs.io"


def _load_key() -> str:
    env = ROOT / "elevenlab.env"
    if not env.exists():
        raise SystemExit("elevenlab.env not found in the repo root")
    for line in env.read_text(encoding="utf-8-sig").splitlines():
        k, sep, v = line.strip().partition("=")
        if sep and k.strip() == "ELEVENLABS_API_KEY":
            return v.strip().strip('"').strip("'")
    raise SystemExit("ELEVENLABS_API_KEY missing from elevenlab.env")


_KEY = _load_key()


def redact(text: str) -> str:
    return text.replace(_KEY, "***") if _KEY else text


def request(method: str, path: str, body: dict | None = None, accept: str = "application/json",
            retries: int = 6) -> tuple[bytes, dict]:
    """Returns (body bytes, response headers). Retries 429/5xx with backoff."""
    data = json.dumps(body).encode() if body is not None else None
    for attempt in range(retries):
        req = urllib.request.Request(API + path, data=data, method=method)
        req.add_header("xi-api-key", _KEY)
        req.add_header("Accept", accept)
        if data is not None:
            req.add_header("Content-Type", "application/json")
        try:
            with urllib.request.urlopen(req, timeout=120) as r:
                return r.read(), dict(r.headers)
        except urllib.error.HTTPError as e:
            msg = redact(e.read().decode(errors="replace"))[:400]
            if e.code in (429, 500, 502, 503, 504) and attempt < retries - 1:
                wait = 2 ** attempt * 2
                print(f"  HTTP {e.code}, retrying in {wait}s: {msg[:120]}")
                time.sleep(wait)
                continue
            raise SystemExit(f"ElevenLabs HTTP {e.code} on {method} {path}: {msg}")
        except urllib.error.URLError as e:
            if attempt < retries - 1:
                time.sleep(2 ** attempt * 2)
                continue
            raise SystemExit(f"network error on {path}: {redact(str(e))}")
    raise SystemExit("unreachable")


def get_json(path: str):
    return json.loads(request("GET", path)[0])


def subscription() -> dict:
    return get_json("/v1/user/subscription")
