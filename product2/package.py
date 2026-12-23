from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import sys
import hashlib
import wave

base = Path("build/v2/app")
# Never ship files accidentally left in the build directory.
items = [base / name for name in Path("product2/files.txt").read_text("utf8").splitlines()]
if sys.argv[1] in ("zip", "list"):
    for path in items:
        if path.resolve().parent != base.resolve() or not path.is_file():
            raise ValueError(f"Missing or unexpected payload path: {path}")
if sys.argv[1] == "list":
    Path("build/v2/list.txt").write_text("\n".join(str(p.relative_to(base)) for p in items), "utf8")
elif sys.argv[1] == "zip":
    with ZipFile("dist/2.3.1/Slyshno-portable.zip","w",ZIP_DEFLATED,compresslevel=6) as archive:
        for path in items:
            archive.write(path,path.relative_to(base))
    with ZipFile("dist/2.3.1/Slyshno-portable.zip") as archive:
        assert archive.testzip() is None
    with ZipFile("build/v2/payload.zip","w",ZIP_DEFLATED,compresslevel=6) as archive:
        for path in items+[base/"Remove.exe"]:
            archive.write(path,path.relative_to(base))
    with Path("build/v2/digests.txt").open("w",encoding="utf8") as manifest:
        for path in items+[base/"Remove.exe"]:
            with path.open("rb") as f:print(hashlib.file_digest(f,"sha256").hexdigest(),path.name,file=manifest)
elif sys.argv[1] == "sample":
    sample=Path(sys.argv[2]).absolute()
    sample.mkdir(parents=True,exist_ok=True)
    with wave.open("work/GigaAM-v3/example.wav") as f:
        pcm=f.readframes(f.getnframes())
    (sample/"info").write_text(str(sample.parent)+"\nПроверка\n","utf8")
    (sample/"ready").write_text(str(len(pcm)//2))
    (sample/"0-0.pcm").write_bytes(pcm)
    (sample/"1-0.pcm").write_bytes(bytes(len(pcm)))

else:
    with Path("dist/2.3.1/SHA256SUMS.txt").open("w",encoding="utf8") as out:
        for file in sorted(Path("dist/2.3.1").iterdir()):
            if file.suffix in (".exe",".zip"):
                with file.open("rb") as f:
                    print(hashlib.file_digest(f,"sha256").hexdigest(),file.name,file=out)

