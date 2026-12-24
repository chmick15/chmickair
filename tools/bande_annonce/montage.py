#!/usr/bin/env python3
"""Bande-annonce de Ch'Mickair (1920 × 1080, 60 i/s, 63,5 s), en français et en espagnol.
Un temps de musique = 28 images : chaque coupe tombe sur un temps. Étapes : voir tools/bande_annonce/LISEZMOI.md.
Usage : montage.py <dossier des plans> <musique.wav> <fr|es> <sortie.mp4> [--brouillon]"""
import os, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../.."))
FONTS = ROOT + "/unity/ChMickair/Assets/Fonts/Sora"
LOGO = ROOT + "/branding/logo-sombre-transparent-1200.png"
D, WAV, LANG, OUT = sys.argv[1:5]
DRAFT = "--brouillon" in sys.argv
FPS, BEAT = 60, 28

# plan | 1re image | temps | options : p = coup de zoom à la coupe, f = éclair blanc, v = vitesse, ui = interface du jeu, in = ouverture au noir, logo = carton de fin
SHOTS = [
    # 0-3 ouverture
    ("t_sommet", 20, 8, "in"),
    ("t_gonfle", 68, 4, ""), ("t_course", 40, 4, "v1.8"),
    # 4 titre
    ("t_passage", 288, 4, "p f"),
    # 5-11 la vallée
    ("t_marche", 60, 2, "p"), ("t_velo", 40, 2, "p"), ("t_siege", 30, 2, "p"), ("t_cable", 150, 2, "p"),
    ("h_lucie", 130, 1, "p"), ("h_vendeur", 80, 1, "p"), ("h_elena", 130, 1, "p"), ("h_bruno", 80, 1, "p"),
    ("t_boutique_@", 1, 4, "ui"), ("t_ecole", 90, 4, "p v1.4"), ("t_thermique", 120, 4, "p"), ("t_mission_@", 150, 4, "ui p"),
    # 12-13 montée, puis un temps noir
    ("t_speedface", 60, 2, "p"), ("t_speedfpv", 60, 2, "p"), ("t_speed", 330, 1, "p"), ("t_thermique", 250, 1, "p"), ("t_village", 200, 1, "p"), ("noir", 0, 1, ""),
    # 14-21 voltige
    ("t_wingover2", 10, 2, "p f"), ("t_hero", 165, 2, "p"), ("t_spirale", 150, 2, "p"), ("t_spirale2", 80, 2, "p"),
    ("t_sat", 22, 4, "p v1.2"), ("t_loop", 75, 8, "p"), ("t_loopfpv", 60, 4, "p"), ("t_infinity", 12, 4, "p v1.4"), ("t_infinity2", 60, 4, "p v1.4"),
    # 22-25 multijoueur
    ("t_multi5", 108, 4, "p f"), ("t_multi2", 60, 4, "p"), ("t_multi3", 60, 4, "p"), ("t_multihud_@", 100, 4, "ui p"),
    # 26-29 final
    ("t_hero", 300, 1, "p f"), ("t_sat2", 40, 1, "p"), ("t_speedface", 200, 1, "p"), ("t_infinityfpv", 60, 1, "p"),
    ("t_wingover", 40, 1, "p"), ("t_velo", 200, 1, "p"), ("t_loop2", 140, 1, "p"), ("t_multi5", 60, 1, "p"),
    ("t_spirale", 220, 1, "p"), ("t_village", 60, 1, "p"), ("t_infinity", 290, 1, "p"), ("t_loopfpv", 150, 1, "p"),
    ("t_wingover2", 300, .5, "p"), ("t_speed", 330, .5, "p"), ("t_sat", 95, .5, "p"), ("t_multi3", 200, .5, "p"), ("t_infinity2", 200, .5, "p"), ("t_passage", 292, .5, "p"),
    ("noir", 0, 1, ""),
    # 30-33 logo
    ("t_soir", 60, 16, "logo f"),
]

# mesure, temps, durée (temps), style, texte, sous-texte
T = {
    "fr": [
        (0, 2, 5.6, "murmure", "Et si tu pouvais voler ?", ""),
        (3, 0, 1.8, "mot", "COURS.", ""),
        (4, 0, 3.9, "titre", "CH’MICKAIR", "SIMULATEUR DE HIKE & FLY"),
        (5, 0, 1.9, "mot", "MARCHE", ""), (5, 2, 1.9, "mot", "ROULE", ""), (6, 0, 1.9, "mot", "GRIMPE", ""), (6, 2, 1.9, "mot", "PLUS HAUT", ""),
        (7, 0, 3.9, "info", "22 HABITANTS", "leurs défis, leurs secrets"),
        (8, 0, 3.9, "infob", "24 VOILES", "du premier vol à la voltige"),
        (9, 0, 3.9, "info", "UNE ÉCOLE DE VOL", "de la première course au brevet"),
        (10, 0, 3.9, "info", "DE VRAIS THERMIQUES", "lis le ciel, trouve l’ascendance"),
        (11, 0, 3.9, "infob", "18 MISSIONS", "et un défi chaque jour"),
        (12, 0, 3.9, "mot", "SPEEDFLY", ""),
        (13, 0, 2.8, "mot", "ET MAINTENANT…", ""),
        (14, 0, 3.9, "figure", "WING-OVER", ""), (15, 0, 3.9, "figure", "SPIRALE", ""), (16, 0, 3.9, "figure", "SAT", ""),
        (17, 0, 7.9, "figure", "LOOPING", ""), (19, 0, 3.9, "figure", "DANS TES YEUX", ""), (20, 0, 7.9, "figure", "INFINITY", ""),
        (22, 0, 3.9, "info", "JUSQU’À 6 PILOTES", "en ligne, dans le même ciel"),
        (23, 0, 3.9, "info", "5 DISCIPLINES", "slalom, altitude, speedfly, soaring, précision"),
        (24, 0, 3.9, "info", "CRÉE TA SALLE", "partage le code, décollez ensemble"),
        (25, 0, 3.9, "infob", "ET GAGNE LA MANCHE", ""),
        (31, 0, 11, "fin", "GRATUIT SUR MAC ET WINDOWS", "chmick.itch.io/chmickair"),
    ],
    "es": [
        (0, 2, 5.6, "murmure", "¿Y si pudieras volar?", ""),
        (3, 0, 1.8, "mot", "CORRE.", ""),
        (4, 0, 3.9, "titre", "CH’MICKAIR", "SIMULADOR DE HIKE & FLY"),
        (5, 0, 1.9, "mot", "CAMINA", ""), (5, 2, 1.9, "mot", "PEDALEA", ""), (6, 0, 1.9, "mot", "SUBE", ""), (6, 2, 1.9, "mot", "MÁS ALTO", ""),
        (7, 0, 3.9, "info", "22 HABITANTES", "sus retos, sus secretos"),
        (8, 0, 3.9, "infob", "24 VELAS", "del primer vuelo a la acrobacia"),
        (9, 0, 3.9, "info", "UNA ESCUELA DE VUELO", "de la primera carrera al título"),
        (10, 0, 3.9, "info", "TÉRMICAS DE VERDAD", "lee el cielo, sube más alto"),
        (11, 0, 3.9, "infob", "18 MISIONES", "y un reto cada día"),
        (12, 0, 3.9, "mot", "SPEEDFLY", ""),
        (13, 0, 2.8, "mot", "Y AHORA…", ""),
        (14, 0, 3.9, "figure", "WING-OVER", ""), (15, 0, 3.9, "figure", "ESPIRAL", ""), (16, 0, 3.9, "figure", "SAT", ""),
        (17, 0, 7.9, "figure", "LOOPING", ""), (19, 0, 3.9, "figure", "CON TUS OJOS", ""), (20, 0, 7.9, "figure", "INFINITY", ""),
        (22, 0, 3.9, "info", "HASTA 6 PILOTOS", "en línea, en el mismo cielo"),
        (23, 0, 3.9, "info", "5 DISCIPLINAS", "slalom, altitud, speedfly, soaring, precisión"),
        (24, 0, 3.9, "info", "CREA TU SALA", "comparte el código, despeguen juntos"),
        (25, 0, 3.9, "infob", "Y GANA LA MANGA", ""),
        (31, 0, 11, "fin", "GRATIS EN MAC Y WINDOWS", "chmick.itch.io/chmickair"),
    ],
}


def stamp(beats):
    c = round(beats * BEAT / FPS * 100)
    return f"{c // 360000}:{c // 6000 % 60:02d}:{c // 100 % 60:02d}.{c % 100:02d}"


def titles(path):
    head = """[Script Info]
ScriptType: v4.00+
PlayResX: 1920
PlayResY: 1080
WrapStyle: 2
ScaledBorderAndShadow: yes

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: G,Sora,150,&H00FFFFFF,&H00FFFFFF,&H7808050A,&H9608050A,-1,0,0,0,100,100,0,0,1,0,3,5,0,0,0,1
Style: P,Sora,60,&H00FFFFFF,&H00FFFFFF,&H7808050A,&H9608050A,0,0,0,0,100,100,1,0,1,0,2,5,0,0,0,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""
    GOLD = r"\1c&H73DBFF&"
    ev = []

    def add(layer, a, b, style, text):
        ev.append(f"Dialogue: {layer},{stamp(a)},{stamp(b)},{style},,0,0,0,,{text}")

    # Entrée : le mot arrive grand et flou, se pose en un huitième de seconde, puis dérive lentement ; sortie sèche.
    def pop(size, x, y, an, dur, extra="", start=132, spacing=0, colour=""):
        ms = int(dur * BEAT / FPS * 1000)
        return (rf"{{\an{an}\pos({x},{y})\fs{size}\fsp{spacing}{colour}{extra}\blur9\alpha&H60&\fscx{start}\fscy{start}"
                rf"\t(0,130,0.5,\blur0.5\alpha&H00&\fscx100\fscy100)\t(130,{ms},\fscx104\fscy104)\t({ms - 90},{ms},\alpha&HFF&)}}")

    def bar(a, b, x, y, w, h=8):
        ev.append(f"Dialogue: 2,{stamp(a)},{stamp(b)},G,,0,0,0,,{{\\an7\\pos({x},{y})\\shad0\\bord0{GOLD}\\fscx0\\t(60,260,0.4,\\fscx100)\\p1}}m 0 0 l {w} 0 {w} {h} 0 {h}{{\\p0}}")

    for m, t, d, style, big, small in T[LANG]:
        a = m * 4 + t
        b = a + d
        if style == "murmure":
            ms = int(d * BEAT / FPS * 1000)
            add(3, a, b, "G", rf"{{\an5\pos(960,945)\fs110\blur6\alpha&HFF&\fsp6\t(0,700,\blur0.5\alpha&H00&)\t(0,{ms},\fsp10)\t({ms - 350},{ms},\alpha&HFF&)}}" + big)
        elif style == "mot":
            add(3, a, b, "G", pop(230, 960, 880, 5, d, start=150) + big)
        elif style == "titre":
            add(3, a, b, "G", pop(230, 960, 500, 5, d, start=170, spacing=4) + big)
            bar(a + .3, b, 760, 636, 400)
            add(3, a + .5, b, "P", pop(62, 960, 712, 5, d - .5, start=110, spacing=10) + small)
        elif style == "figure":
            add(3, a, b, "G", pop(190, 110, 930, 4, d, start=140) + big)
            bar(a + .25, b, 118, 1032, 260, 10)
        elif style in ("info", "infob"):
            # infob : au-dessus d'une interface ; un bandeau sombre porte le texte.
            if style == "infob":
                ms = int(d * BEAT / FPS * 1000)
                add(1, a, b, "G", rf"{{\an7\pos(0,810)\shad0\bord0\1c&H0A0508&\1a&H28&\p1}}m 0 0 l 1920 0 1920 270 0 270{{\p0}}")
            y = 880 if small else 945
            add(3, a, b, "G", pop(150, 110, y, 4, d, start=130) + big)
            if small:
                bar(a + .25, b, 118, 972, 90)
                add(3, a + .2, b, "P", pop(62, 236, 975, 4, d - .2, start=106) + small)
        elif style == "fin":
            ms = int(d * BEAT / FPS * 1000)
            def soft(late):   # apparaît en fondu, puis s'éteint avec le logo
                e = ms + round((1 - late) * BEAT / FPS * 1000)
                return rf"\blur6\alpha&HFF&\t(0,260,\blur0.4\alpha&H00&)\t({e - 830},{e - 60},\alpha&HFF&)"
            add(3, a, b + 1, "G", rf"{{\an5\pos(960,760)\fs84\fsp3{soft(0)}}}" + big)
            add(3, a + 2, b + 1, "P", rf"{{\an5\pos(960,872)\fs68{GOLD}{soft(2)}}}" + small)
    with open(path, "w", encoding="utf-8") as f:
        f.write(head + "\n".join(ev) + "\n")


def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode:
        raise SystemExit(" ".join(cmd)[:900] + "\n" + r.stderr[-2500:])


def clip(job):
    k, (name, first, beats, opt), n, tmp = job
    out = f"{tmp}/{k:03d}.mp4"
    enc = ["-frames:v", str(n), "-r", str(FPS), "-pix_fmt", "yuv420p", "-c:v", "libx264", "-crf", "14", "-preset", "ultrafast" if DRAFT else "veryfast", out]
    if name == "noir":
        run(["ffmpeg", "-v", "error", "-y", "-f", "lavfi", "-i", f"color=c=black:s=1920x1080:r={FPS}"] + enc)
        return out, n
    opts = opt.split()
    speed = next((float(o[1:]) for o in opts if o[0] == "v"), 1.0)
    folder = f"{D}/{name.replace('@', LANG)}"
    have = len(os.listdir(folder))
    if first + n * speed > have + 1:
        raise SystemExit(f"{name} : {have} images, il en faut {first + n * speed:.0f}")
    vf = []
    if speed != 1:
        vf.append(f"setpts=PTS/{speed},fps={FPS}")
    # Étalonnage : contraste, ombres froides, hautes lumières chaudes, léger halo.
    if "ui" in opts:
        vf.append("eq=contrast=1.04:saturation=1.12")
    else:
        vf.append("eq=contrast=1.10:saturation=1.26:gamma=1.07,format=gbrp,colorbalance=rs=-0.02:gs=-0.012:bs=0.04:rm=0.03:gm=-0.012:rh=0.03:bh=-0.02")
        vf.append("split[a][b];[b]scale=480:270,gblur=sigma=7,curves=all='0/0 0.55/0 1/0.75',scale=1920:1080:flags=bilinear[h];[a][h]blend=all_mode=screen:all_opacity=0.35")
    if "p" in opts:
        k = 0.035 if "ui" in opts else 0.13
        vf.append(f"scale=w='2*trunc(1920*(1+{k}*exp(-n/4.5))/2)':h='2*trunc(1080*(1+{k}*exp(-n/4.5))/2)':eval=frame:flags=bicubic,crop=1920:1080")
        # Léger décalage des couleurs sur les premières images de la coupe.
        vf.append("format=gbrp,rgbashift=rh=-7:bh=7:enable='lt(n,3)',rgbashift=rh=-3:bh=3:enable='between(n,3,5)'")
    if "ui" not in opts:
        vf.append("vignette=PI/7")
    if "f" in opts:
        vf.append("fade=in:0:9:color=white")
    if "in" in opts:
        vf.append("fade=in:0:70")
    src = ["-framerate", str(FPS), "-start_number", str(first), "-i", f"{folder}/%04d.jpg"]
    if "logo" in opts:
        g = ("[0:v]" + ",".join(vf) + ",split[s][q];[q]gblur=sigma=24,eq=brightness=-0.42:contrast=0.55:saturation=0.8,format=yuva420p,fade=in:20:34:alpha=1[bg];[s][bg]overlay[m];"
             "[1:v]scale=1080:-1,format=rgba,fade=in:26:16:alpha=1[lg];[m][lg]overlay=(W-w)/2:330," + f"fade=out:{n - 50}:50")
        run(["ffmpeg", "-v", "error", "-y"] + src + ["-loop", "1", "-framerate", str(FPS), "-i", LOGO, "-filter_complex", g] + enc)
    else:
        run(["ffmpeg", "-v", "error", "-y"] + src + ["-vf", ",".join(vf)] + enc)
    got = int(subprocess.run(["ffprobe", "-v", "error", "-count_packets", "-show_entries", "stream=nb_read_packets", "-of", "csv=p=0", out], capture_output=True, text=True).stdout.strip().strip(","))
    if got != n:
        raise SystemExit(f"{name} : {got} images au lieu de {n}")
    return out, n


def main():
    os.makedirs(os.path.dirname(os.path.abspath(OUT)), exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        t, jobs = 0, []
        for k, s in enumerate(SHOTS):
            a, t = round(t * BEAT), t + s[2]
            jobs.append((k, s, round(t * BEAT) - a, tmp))
        assert t == 34 * 4, f"{t} temps au lieu de 136"
        with ThreadPoolExecutor(3) as ex:
            files = list(ex.map(clip, jobs))
        with open(tmp + "/l.txt", "w") as f:
            f.writelines(f"file '{p}'\n" for p, _ in files)
        titles(tmp + "/t.ass")
        length = 34 * 4 * BEAT / FPS
        run(["ffmpeg", "-v", "error", "-y", "-f", "concat", "-safe", "0", "-i", tmp + "/l.txt", "-i", WAV, "-vf", f"ass={tmp}/t.ass:fontsdir={FONTS}",
             "-map", "0:v", "-map", "1:a", "-af", "volume=-3.2dB", "-c:v", "libx264", "-profile:v", "high", "-crf", "26" if DRAFT else "21", "-preset", "ultrafast" if DRAFT else "slow",
             "-pix_fmt", "yuv420p", "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", "-t", f"{length:.4f}", OUT])
        print(f"{OUT} : {length:.2f} s, {len(SHOTS)} plans")


main()
