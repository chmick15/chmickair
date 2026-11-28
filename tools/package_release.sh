#!/usr/bin/env bash
# Construit les versions Mac et Windows puis les emballe en .zip prêts pour itch.io dans build/release/.
# Usage : tools/package_release.sh [version]   (version par défaut : date du jour, ex. 2026-11-16)
set -eu
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VER="${1:-$(date +%Y-%m-%d)}"
OUT="$ROOT/build/release"
B="$ROOT/unity/ChMickair/Builds"
mkdir -p "$OUT"

"$ROOT/tools/unity_batch.sh" --nographics -executeMethod ChMickair.EditorTools.BuildMac.Build
"$ROOT/tools/unity_batch.sh" --nographics -executeMethod ChMickair.EditorTools.BuildMac.BuildWindows

# Mac : ditto garde les attributs et liens symboliques du paquet .app (zip -r les casserait).
# Icône Mac : Unity ne produit pas PlayerIcon.icns ; on copie celle de Assets/Branding (générée depuis icon.png).
cp unity/ChMickair/Assets/Branding/PlayerIcon.icns "$B/Mac/ChMickair.app/Contents/Resources/PlayerIcon.icns" 2>/dev/null || true
# Re-signature ad hoc après l'ajout de l'icône (sinon macOS dit « endommagé »).
xattr -cr "$B/Mac/ChMickair.app"; codesign --force --deep --sign - "$B/Mac/ChMickair.app"
rm -f "$OUT/ChMickair-mac-$VER.zip"
ditto -c -k --sequesterRsrc --keepParent "$B/Mac/ChMickair.app" "$OUT/ChMickair-mac-$VER.zip"

# Windows : tout le dossier (exe + ChMickair_Data + UnityPlayer.dll…), sans les symboles de débogage.
rm -f "$OUT/ChMickair-windows-$VER.zip"
(cd "$B/Windows" && zip -qr -9 "$OUT/ChMickair-windows-$VER.zip" . -x "*_BurstDebugInformation_DoNotShip/*" -x "*_BackUpThisFolder_ButDontShipItWithYourGame/*")

ls -lh "$OUT"/*"$VER".zip
