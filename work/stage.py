"""Prepare the isolated runtime only after all inputs pass verification."""
import shutil
import zipfile
from verify import HASHES, ROOT, verify

def stage():
    if not verify():
        raise SystemExit("Missing or damaged input. No files extracted.")
    out = ROOT.parent / "runtime"
    out.mkdir(exist_ok=False)
    for name in HASHES:
        path = ROOT / name
        if path.suffix in (".zip", ".whl"):
            with zipfile.ZipFile(path) as archive:
                for item in archive.namelist():
                    if not (out / item).resolve().is_relative_to(out.resolve()):
                        raise ValueError(item)
                archive.extractall(out)
        else:
            shutil.copyfile(path, out / name)
    print("Staged for testing:", out)

if __name__ == "__main__":
    stage()
