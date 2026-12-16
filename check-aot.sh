#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

if ! command -v dotnet >/dev/null || ! command -v python3 >/dev/null; then
  echo "Required: .NET 10 SDK, Native AOT toolchain, python3 and curl." >&2
  exit 2
fi
sdk="$(dotnet --version)"
if [[ "$sdk" != 10.* ]]; then
  echo "Expected .NET 10 SDK; found $sdk" >&2
  exit 2
fi
case "$(uname -s)" in
  Linux) os=linux ;;
  Darwin) os=osx ;;
  *) echo "Use the manual Windows instructions in UPGRADE-7.0.md." >&2; exit 2 ;;
esac
case "$(uname -m)" in
  x86_64) arch=x64 ;;
  aarch64|arm64) arch=arm64 ;;
  *) echo "Unsupported architecture" >&2; exit 2 ;;
esac
rid="${RID:-$os-$arch}"
out="$(mktemp -d)"
pid=""
cleanup() {
  if [[ -n "$pid" ]]; then kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true; fi
  rm -rf "$out"
}
trap cleanup EXIT

# JIT with JSON reflection disabled, followed by the actual native linker and binary.
dotnet build Alga.wwwcore/wwwcore.csproj -c Release
dotnet run --project Alga.wwwcore.Tests/Alga.wwwcore.Tests.csproj -c Release
dotnet publish Alga.wwwcore.Tests/Alga.wwwcore.Tests.csproj -c Release -r "$rid" -p:PublishAot=true -o "$out/tests"
"$out/tests/Alga.wwwcore.Tests" --require-native

# A real ASP.NET Core Native AOT host with the vendored minifier in the core.
dotnet publish Alga.wwwcore.AotSmoke/Alga.wwwcore.AotSmoke.csproj -c Release -r "$rid" -o "$out/host"
if find "$out/host" -maxdepth 1 -iname '*NUglify*.dll' | grep -q .; then
  echo "Unexpected NUglify runtime file in AOT host." >&2
  exit 1
fi
# Prebuild the output wwwroot using the same built-in minifier.
# Raw fallback is supported for NUglify-unsupported valid modern JS syntax.
# Add a sufficiently large test stylesheet to the published fixture, so
# compression verification does not depend on a tiny demo asset.
python3 - "$out/host/wwwroot/Pages/Home/style.css" <<'PYTEST'
import sys
with open(sys.argv[1], "a") as f:
    for i in range(300):
        f.write(f"\n.compress-test-{i} {{margin: {i}px; color: #123456; padding: 10px;}}")
PYTEST
dotnet run --project Alga.wwwcore.AssetTool/Alga.wwwcore.AssetTool.csproj -c Release -- --wwwroot "$out/host/wwwroot"
cat > "$out/verify-sidecars.py" <<'PYTEST'
from pathlib import Path
import gzip, shutil, subprocess, sys
root=Path(sys.argv[1])
files=list(root.rglob("style.*.min.css"))+list(root.rglob("style.*.raw.css"))
assert files, "no generated CSS"
source=max(files, key=lambda p:p.stat().st_size)
original=source.read_bytes()
gz=Path(str(source)+".gz")
br=Path(str(source)+".br")
assert gzip.decompress(gz.read_bytes())==original, "gzip roundtrip"
assert 0<br.stat().st_size<len(original), "brotli sidecar"
try:
    import brotli
except ImportError:
    pass
else:
    assert brotli.decompress(br.read_bytes())==original, "brotli roundtrip"
if shutil.which("zstd"):
    zst=Path(str(source)+".zst")
    assert subprocess.check_output(["zstd","-q","-d","-c","--",str(zst)])==original, "zstd roundtrip"
    print("PASS: zstd/gzip sidecars roundtrip, Brotli sidecar verified.")
else:
    print("PASS: gzip roundtrip, Brotli sidecar verified; zstd CLI not installed.")
PYTEST
python3 "$out/verify-sidecars.py" "$out/host/wwwroot"
# Delete only sidecars in the disposable test fixture: native Root startup
# itself must recreate them, even when the bundles were prebuilt.
find "$out/host/wwwroot" -type f \( -name '*.gz' -o -name '*.br' -o -name '*.zst' -o -name '*.alga-skip' \) -delete
port="$(python3 - <<'PY'
import socket
with socket.socket() as s:
    s.bind(('127.0.0.1', 0))
    print(s.getsockname()[1])
PY
)"
url="http://127.0.0.1:$port"
ALGA_REQUIRE_PREBUILT=1 ALGA_BASE_URL="$url" ASPNETCORE_URLS="$url" "$out/host/Alga.wwwcore.AotSmoke" >"$out/host.log" 2>&1 &
pid=$!
for i in $(seq 1 100); do
  kill -0 "$pid" 2>/dev/null || { cat "$out/host.log"; exit 1; }
  if curl --silent --fail "$url/health" > "$out/health.json"; then break; fi
  sleep 0.1
done
python3 - "$url" "$out/health.json" <<'PY'
import json,sys,urllib.request
from html.parser import HTMLParser
url, health = sys.argv[1:]
with open(health) as f:
    data=json.load(f)
assert data['DynamicCodeSupported'] is False, data
assert data['ReflectionEnabled'] is False, data

class Assets(HTMLParser):
    def __init__(self):
        super().__init__()
        self.assets=[]
    def handle_starttag(self, tag, attrs):
        attrs=dict(attrs)
        if tag == 'link' and attrs.get('rel') in ('modulepreload','stylesheet'):
            self.assets.append(attrs['href'])

with urllib.request.urlopen(url + '/') as response:
    html=response.read().decode('utf-8')
    assert response.headers['Cache-Control'] == 'no-store'
assert '<title>Alga.wwwcore AOT</title>' in html
assert 'page-model' in html and 'DynamicCodeSupported' in html
parser=Assets()
parser.feed(html)
assert len(parser.assets)>=2, parser.assets
for path in parser.assets:
    with urllib.request.urlopen(url+path) as response:
        assert response.status == 200 and len(response.read()) > 0, path
print('PASS: native executable, reflection-free JSON, HTML, page model and prebuilt static assets over HTTP.')
PY
python3 "$out/verify-sidecars.py" "$out/host/wwwroot"
echo "PASS: Native AOT Root recreated missing compression sidecars at startup."
if command -v node >/dev/null; then node Alga.wwwcore.Tests/check-app-js.mjs; fi
echo "AOT verification passed. You may now pack with -p:AlgaVerifiedAot=true."
