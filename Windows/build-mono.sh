#!/bin/sh
# Cross-build for Windows against the .NET Framework 4.0 reference profile.
set -eu
cd "$(dirname "$0")/.."
refs=${PLC_FRAMEWORK_REF_DIR:-/usr/lib/mono/4.0-api}
tempdir=$(mktemp -d ./.plc-build-XXXXXX)
trap 'rm -rf "$tempdir"' EXIT
"${PLC_MCS:-mcs}" -noconfig -nostdlib -r:"$refs/mscorlib.dll" -r:"$refs/System.dll" \
  -r:"$refs/System.Core.dll" -r:"$refs/System.Windows.Forms.dll" -r:"$refs/System.Drawing.dll" \
  -r:"$refs/System.Web.Extensions.dll" -target:winexe -platform:x64 -optimize+ -codepage:65001 \
  -out:"$tempdir/PLCpanel.exe" -resource:Panel.html,PanelHTML Windows/*.cs
# The runtime profile used by some Mono releases puts Queue<T> in mscorlib.
"${PLC_MONODIS:-monodis}" --typeref "$tempdir/PLCpanel.exe" >"$tempdir/types"
if ! grep -Fq '[System]System.Collections.Generic.Queue`1' "$tempdir/types"; then
  echo 'Za Windows izdanje potreban je referentni profil .NET Framework 4.0 (4.0-api).' >&2
  exit 1
fi
mv "$tempdir/PLCpanel.exe" PLCpanel.exe
