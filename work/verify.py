"""Check the pinned offline inputs. No network calls."""
import hashlib
from pathlib import Path
import zipfile

ROOT = Path(__file__).resolve().parent / "GigaAM-v3"
HASHES = {
    "example.wav": "d8aaaa18a5098d7c6de0595ae7ac1e64cacd0d4022af3595213bdaf23be77e69",
    "GigaAM-LICENSE.txt": "f00de6715714c7a63d08639cdbfaa40224eefc407302614bd19f1a8b98c875aa",

    "tokens.txt": "142de7570b3de5b3035ce111a89c228e80e6085273731d944093ddf24fa539cd",
    "model.int8.onnx": "d5fea8df94263c285e54b21e5774b707c707192d3bdbeffd7b1eb07fb6743b35",
    "sherpa_onnx-2.0.3-cp313-cp313-win_amd64.whl": "472329ad2f8ca5e2d0e517cba279d61c86c23729060920abe6a5816fb6e50fab",
    "sherpa_onnx_core-2.0.3-py3-none-win_amd64.whl": "798ba3803b6461bac9eca5a7f3927f04e7a54173155e3f0479e6abd89bb4bc59",
}

def verify():
    ready = True
    for name, expected in HASHES.items():
        path = ROOT / name
        if not path.is_file():
            print("MISSING", name)
            ready = False
            continue
        with path.open("rb") as file:
            actual = hashlib.file_digest(file, "sha256").hexdigest()
        if actual != expected:
            print("HASH MISMATCH", name, actual)
            ready = False
            continue
        if path.suffix in (".zip", ".whl"):
            with zipfile.ZipFile(path) as archive:
                if archive.testzip() is not None:
                    print("BAD ZIP", name)
                    ready = False
                    continue
        print("OK", name, path.stat().st_size)
    return ready

if __name__ == "__main__":
    raise SystemExit(0 if verify() else 1)
