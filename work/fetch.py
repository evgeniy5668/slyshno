"""Download missing desktop inputs. Keep unpacking offline and fail on hash errors."""
import hashlib
import shutil
import urllib.request
from tempfile import NamedTemporaryFile
from verify import HASHES, ROOT, verify

MODEL = "https://huggingface.co/csukuangfj/sherpa-onnx-nemo-ctc-punct-giga-am-v3-russian-2025-12-16/resolve/main/"
WHEELS = {
    "sherpa_onnx-": "d0/fd/7d0cc54be0e809019745739cef60e1967c3b9db78ee44f31bbdd3c018ae2/",
    "sherpa_onnx_core-": "86/60/267823e104a5856b38601784ae6ca388cd00f219b49c8e78de380ceb63b0/",
}

def url(name):
    for prefix, folder in WHEELS.items():
        if name.startswith(prefix):
            return "https://files.pythonhosted.org/packages/" + folder + name
    return MODEL + {"example.wav": "test_wavs/example.wav", "GigaAM-LICENSE.txt": "LICENSE"}.get(name, name)

def fetch(name, expected):
    target = ROOT / name
    if target.exists():
        return
    print("Downloading", name, flush=True)
    with NamedTemporaryFile(dir=ROOT, delete=False, suffix=".part") as temp:
        path = ROOT / temp.name
    try:
        with urllib.request.urlopen(url(name), timeout=180) as src, path.open("wb") as out:
            shutil.copyfileobj(src, out)
        with path.open("rb") as f:
            if hashlib.file_digest(f, "sha256").hexdigest() != expected:
                raise ValueError(f"SHA-256 mismatch for {name}")
        path.rename(target)
    finally:
        path.unlink(missing_ok=True)

if __name__ == "__main__":
    ROOT.mkdir(exist_ok=True)
    for name, digest in HASHES.items():
        fetch(name, digest)
    raise SystemExit(0 if verify() else 1)
