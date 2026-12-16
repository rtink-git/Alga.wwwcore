#!/usr/bin/env python3
"""Import only the library sources/resources from an official NUglify release ZIP.
Run manually with a verified tag archive; review all changes and run check-aot.sh.
"""
import argparse
import hashlib
import re
import shutil
import tempfile
import zipfile
from pathlib import Path
from xml.etree import ElementTree

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("archive", type=Path)
parser.add_argument("--version", required=True)
parser.add_argument("--commit", required=True, help="40-character upstream Git commit")
args = parser.parse_args()
if not re.fullmatch(r"\d+\.\d+\.\d+", args.version) or not re.fullmatch(r"[0-9a-f]{40}", args.commit):
    parser.error("provide a stable version and its full Git commit")

project = Path(__file__).resolve().parents[1] / "Alga.wwwcore"
target = project / "ThirdParty" / "NUglify"
digest = hashlib.sha256(args.archive.read_bytes()).hexdigest()
with zipfile.ZipFile(args.archive) as z:
    if z.comment.decode("ascii", errors="replace").strip() != args.commit:
        raise ValueError("GitHub ZIP comment does not match the supplied upstream commit")
    prefix = f"NUglify-{args.version}/"
    library = prefix + "src/NUglify/"
    version = ElementTree.fromstring(z.read(library + "NUglify.csproj")).findtext(".//Version")
    if version != args.version:
        raise ValueError(f"ZIP version {version} does not match {args.version}")
    with tempfile.TemporaryDirectory() as tmp:
        staging = Path(tmp)
        for info in z.infolist():
            if not info.filename.startswith(library) or info.is_dir():
                continue
            relative = Path(info.filename[len(library):])
            if relative.is_absolute() or ".." in relative.parts:
                raise ValueError("Unexpected ZIP path")
            if relative.suffix not in {".cs", ".resx"}:
                continue
            output = staging / "Source" / relative
            output.parent.mkdir(parents=True, exist_ok=True)
            data = z.read(info)
            if relative.suffix == ".cs":
                # Isolate upstream type names from any independently referenced NUglify
                # package. Change resource lookup strings in generated designers too.
                source = data.decode("utf-8-sig")
                source = re.sub(r"\bNUglify(?=\.)", "AlgaVendored.NUglify", source)
                source = re.sub(r"\b(namespace|using)\s+NUglify(?=\s*[;{])",
                                r"\1 AlgaVendored.NUglify", source)
                # Upstream builds with nullable annotations disabled.
                source = "#nullable disable\n" + source
                data = source.encode("utf-8")
            output.write_bytes(data)
        if not (staging / "Source" / "Uglify.cs").exists():
            raise ValueError("Missing NUglify source")
        (staging / "LICENSE.txt").write_bytes(z.read(prefix + "license.txt"))
        (staging / "CHANGELOG.md").write_bytes(z.read(prefix + "changelog.md"))
        source_count = len(list((staging / "Source").rglob("*.cs")))
        resources = len(list((staging / "Source").rglob("*.resx")))
        if resources != 3:
            raise ValueError("Resource layout changed: review project resource mappings")
        (staging / "UPSTREAM.md").write_text(
            f"# NUglify {args.version}\n\n"
            f"- Tag: v{args.version}\n- Commit (verified against GitHub ZIP comment): {args.commit}\n"
            f"- Source: https://github.com/jbest84/NUglify/releases/tag/v{args.version}\n"
            f"- Archive SHA-256: `{digest}`\n"
            f"- Imported: {source_count} C# files and {resources} .resx files.\n\n"
            "Alga changes: namespace prefix AlgaVendored; matching resource base names; "
            "nullable disabled per file to match upstream; no parser/algorithm changes. "
            "Original copyright and license notices are retained. No upstream test data, "
            "signing key, project files, or executables are imported.\n",
            encoding="utf-8")
        # Retain the separate Apache full license on future imports.
        target.mkdir(parents=True, exist_ok=True)
        if (target / "Source").exists():
            shutil.rmtree(target / "Source")
        for child in staging.iterdir():
            if child.is_dir():
                shutil.copytree(child, target / child.name)
            else:
                shutil.copy2(child, target / child.name)

# Keep minifier cache fingerprints in sync with the imported upstream version.
asset = project / "AssetMinification.cs"
contents = asset.read_text(encoding="utf-8")
contents, count = re.subn(r'(DefaultCacheKey\s*=\s*"nuglify-)\d+\.\d+\.\d+(-alga-v\d+")',
                        lambda m: m.group(1) + args.version + m.group(2), contents)
if count != 1:
    raise ValueError("Cache key not found; update AssetMinification.DefaultCacheKey")
asset.write_text(contents, encoding="utf-8")
print(f"Imported {source_count} C# files, {resources} resources; SHA-256 {digest}")
