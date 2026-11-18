#!/usr/bin/env python3
"""Petit serveur local pour tester l'export Web : http://localhost:8060

Usage : python3 tools/serve_web.py [port]

- Sert build/web/ avec les bons types MIME (.wasm, .pck).
- Désactive le cache (on voit toujours la dernière version exportée).
- Ajoute les en-têtes COOP/COEP : inutiles avec notre export sans threads,
  mais inoffensifs et prêts si on active les threads un jour.
"""
import functools
import http.server
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent / "build" / "web"


class Handler(http.server.SimpleHTTPRequestHandler):
    extensions_map = {
        **http.server.SimpleHTTPRequestHandler.extensions_map,
        ".wasm": "application/wasm",
        ".pck": "application/octet-stream",
        ".js": "text/javascript",
    }

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        self.send_header("Cross-Origin-Opener-Policy", "same-origin")
        self.send_header("Cross-Origin-Embedder-Policy", "require-corp")
        super().end_headers()


def main():
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8060
    if not (ROOT / "index.html").exists():
        sys.exit("build/web/index.html absent : lance d'abord tools/export_web.sh")
    handler = functools.partial(Handler, directory=str(ROOT))
    with http.server.ThreadingHTTPServer(("127.0.0.1", port), handler) as httpd:
        print(f"Ch'Mickair → http://localhost:{port}  (Ctrl+C pour arrêter)", flush=True)
        httpd.serve_forever()


if __name__ == "__main__":
    main()
