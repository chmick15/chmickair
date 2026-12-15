using System;
using System.Collections.Generic;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Instruments complémentaires du vol (références client, 3.webp), lot 1 (décision « essentiel + détails à la demande ») :
//  - compas en perspective (disque incliné, N/E/S/W qui tournent avec le cap) : le cap, et le VENT fusionné sur le même
//    disque (repère doré sur l'anneau, à la direction d'où il vient, et vitesse en bas du bloc) ;
//  - indicateur de G (cadran, valeur et maximum) : apparaît au-dessus de 1,5 G ;
//  - jauges de frein gauche et droite en arcs : apparaissent au-delà de 10 % de frein ;
//  - accélérateur et sellette en barres : apparaissent quand on les utilise ;
//  - ligne d'état (fermeture, oreilles, décrochage) : toujours là, c'est une alerte.
// Essentiel (mode 0) : les instruments « à la demande » apparaissent quand ils servent, puis s'éteignent en fondu 3 s après.
// Complet (mode 1) : tout reste affiché. Masqué (mode 2) : seul le compas se cache aussi, seule l'alerte reste.
// Valeurs à largeur fixe (chiffres complétés, signe toujours présent) et écrites 5 fois par seconde au plus.
namespace ChMickair.Game.UI
{
    public sealed class FlightGauges
    {
        // Charte (bloc 3, lot 3) : plus de couleur en dur ; la plaque derrière les jauges est le fond HUD 96 % (AA prouvé même sur la neige).
        static readonly Color Cyan = InstrumentTheme.GaugeLevel;
        static readonly Color Yellow = InstrumentTheme.GaugeAccent;
        static readonly Color Track = InstrumentTheme.GaugeTrack;
        static readonly Color Soft = UiTheme.TextPrimary;
        static readonly Color Muted = UiTheme.TextMuted;
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        const float DiskRadius = 96f;   // rayon des graduations du compas (px de référence)
        const float CompassW = 250f, CompassH = 204f;   // bloc du compas (px de référence), panneau du kit
        // Compas (v32) : couleurs du kit. Les calques translucides se composent en espace linéaire : un blanc à 30 % paraît
        // bien plus clair qu'à l'écran (d'où des valeurs basses). Liseré à 10 %, fond intérieur presque opaque.
        static readonly Color CompassRing = InstrumentTheme.CompassRing;
        static readonly Color CompassMajor = InstrumentTheme.CompassMajor;
        static readonly Color CompassMinor = InstrumentTheme.CompassMinor;
        static readonly Color CompassInner = InstrumentTheme.CompassInner;

        RectTransform _rose;
        Image _windMark;
        TextMeshProUGUI _heading, _windTxt, _gValue, _gMax, _brakeLPct, _brakeRPct, _accelLabel, _shiftLabel, _status;
        Image _brakeL, _brakeR, _speed, _shiftMark, _gDot, _bars;
        // Ensembles affichés ou fondus selon le mode et les seuils (ApplyDetail) : compas, cadran G, freins, barres.
        GameObject _compassGo;
        readonly List<GameObject> _dialGos = new List<GameObject>();
        readonly List<GameObject> _brakeGos = new List<GameObject>();
        readonly List<GameObject> _barGos = new List<GameObject>();
        readonly RevealTimer _brakeReveal = new RevealTimer(), _barReveal = new RevealTimer(), _gReveal = new RevealTimer();
        float _maxG = 1f;
        string _windSpeed = "";
        bool _windKnown;
        string _lastHeading = "", _lastG = "", _lastGMax = "", _lastBL = "", _lastBR = "", _lastAccel = "", _lastShift = "", _lastStatus = "", _lastWind = "";
        float _uiTimer;

        public void Build(Transform parent)
        {
            BuildCompass(parent);
            BuildGDial(parent);
            BuildBrakes(parent);
            BuildSpeedbar(parent);
        }

        void BuildCompass(Transform parent)
        {
            // v32 (lot V32-UI) : compas au style du kit. Panneau sombre translucide, cap en or dans une bande titrée (filet
            // dessous, pas de libellé qui flotte), anneau et graduations en blanc sourd, N en or. Vent en bas du bloc.
            var block = UiKit.Obj(parent, "Compas", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 436f), new Vector2(CompassW, CompassH));
            _compassGo = block.gameObject;
            Widgets.Panel(block, "Panneau", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CompassW, CompassH)).raycastTarget = false;
            _heading = UiKit.Label(block, "Cap", "CAP 000°", UiTheme.Size(TextSize.Body), UiTheme.Accent, TextAlignmentOptions.Center,
                                   new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(CompassW - 32f, 24f));
            _heading.raycastTarget = false;
            UiKit.Box(block, "Filet du cap", UiTheme.Rule, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f),
                      new Vector2(CompassW - 40f, 1f), UiKit.Pixel).raycastTarget = false;

            // Disque : anneau aplati (perspective), la rose tourne dedans.
            var disk = UiKit.Obj(block, "Disque", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(206f, 206f));
            disk.localScale = new Vector3(1f, 0.5f, 1f);
            // Liseré : un disque clair (206 px) sous le fond sombre (196 px). Pas de RingOf ici : le sprite d'anneau du kit
            // remplit son intérieur (bornes du sprite), ce qui faisait un disque gris.
            UiKit.Box(disk, "Anneau", CompassRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(206f, 206f), UiKit.Circle).raycastTarget = false;
            UiKit.Box(disk, "Fond", CompassInner, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(196f, 196f), UiKit.Circle).raycastTarget = false;
            _rose = UiKit.Obj(disk, "Rose", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(206f, 206f));
            for (int k = 0; k < 36; k++)
            {
                float a = k * 10f;
                bool major = k % 9 == 0;
                var tick = UiKit.Box(_rose, "Trait" + k, major ? CompassMajor : CompassMinor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                     new Vector2(Mathf.Sin(a * Mathf.Deg2Rad) * DiskRadius, Mathf.Cos(a * Mathf.Deg2Rad) * DiskRadius), new Vector2(major ? 3f : 1.6f, major ? 12f : 7f));
                tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -a);
                tick.raycastTarget = false;
            }
            string[] names = { "N", "E", "S", "W" };
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f;
                // Le nord en or (accent du kit), les autres points en blanc.
                var t = UiKit.Label(_rose, "Point" + names[k], names[k], UiTheme.Size(TextSize.Heading), k == 0 ? UiTheme.Accent : UiTheme.TextPrimary,
                                    TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                    new Vector2(Mathf.Sin(a * Mathf.Deg2Rad) * 72f, Mathf.Cos(a * Mathf.Deg2Rad) * 72f), new Vector2(40f, 34f), false);
                t.fontStyle = FontStyles.Bold;
            }
            // Vent (lot 1) : repère doré sur l'anneau, dans la rose (il tourne avec le cap, comme les graduations).
            _windMark = UiKit.Box(_rose, "Vent", UiTheme.Accent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(13f, 13f), UiKit.Circle);
            _windMark.raycastTarget = false;
            _windMark.gameObject.SetActive(false);
            // Repère du pilote : triangle doré fixe au centre (cap en haut).
            UiKit.Label(disk, "Repere", UiKit.Symbol("▲"), 26f, UiTheme.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(40f, 30f), true).rectTransform.localScale = new Vector3(1f, 2f, 1f);
            // Vitesse du vent, sous le disque (le disque occupe la hauteur 50 à 154 px du bas du bloc).
            _windTxt = UiKit.Label(block, "VentTexte", "", UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(CompassW - 32f, 22f), true);
        }

        void BuildGDial(Transform parent)
        {
            // v21 : décalé vers la gauche, pour ne pas toucher la rose du compas (« 1,0 G » et « G max » s'élargissent à 150 %).
            var dial = UiKit.Obj(parent, "Cadran G", new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-370f, 500f), new Vector2(96f, 96f));
            _dialGos.Add(dial.gameObject);
            UiKit.Box(dial, "Anneau", InstrumentTheme.GaugeRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f), UiKit.RingOf(0.05f)).raycastTarget = false;
            _gDot = UiKit.Box(dial, "Aiguille", Soft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f), UiKit.Circle);
            _gDot.raycastTarget = false;
            _gValue = UiKit.Label(dial, "Valeur", "1.0 G", 18f, Soft, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(92f, 24f));
            // v22 : sur fond sombre translucide (comme les freins) et plus clair, pour lire « G max » sur le ciel.
            _gMax = UiKit.Backed(dial, "Max", Loc.Get("FLIGHT_MAX_G") + " 1.0", 16f, UiTheme.StateWarning, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(150f, 20f));
        }

        void BuildBrakes(Transform parent)
        {
            _brakeL = BrakeArc(parent, "Frein gauche", -150f, out _brakeLPct, Loc.Get("FH_BRAKE_L").ToUpperInvariant(), true);
            _brakeR = BrakeArc(parent, "Frein droit", 150f, out _brakeRPct, Loc.Get("FH_BRAKE_R").ToUpperInvariant(), false);
        }

        Image BrakeArc(Transform parent, string name, float x, out TextMeshProUGUI pct, string label, bool left)
        {
            // v25 : au-dessus des barres (zones réservées) : le centre à 140 px du bas, le fond (124 px) ne touche plus les barres.
            var g = UiKit.Obj(parent, name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(x, 140f), new Vector2(104f, 104f));
            _brakeGos.Add(g.gameObject);
            // Fond translucide (v21) : un disque sombre derrière l'arc, pour lire le libellé sur le ciel comme sur le pilote.
            UiKit.Box(g, "FondFrein", InstrumentTheme.GaugePlate, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                      new Vector2(124f, 124f), UiKit.Circle).raycastTarget = false;
            UiKit.Box(g, "Piste", Track, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f), UiKit.RingOf(0.11f)).raycastTarget = false;
            var fill = UiKit.Box(g, "Niveau", Cyan, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f), UiKit.RingOf(0.11f));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Bottom;
            fill.fillClockwise = !left;
            fill.fillAmount = 0f;
            fill.raycastTarget = false;
            pct = UiKit.Label(g, "Pourcentage", "  0 %", 18f, Soft, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(90f, 24f));
            UiKit.Label(g, "Libelle", label, 14f, Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(104f, 18f));
            return fill;
        }

        void BuildSpeedbar(Transform parent)
        {
            // v25 : bandeau des barres en zone réservée sous les freins (x 584 à 1016, de 4 à 72 px du bas) : libellés à gauche
            // des barres, rien ne déborde sur les freins. Fond translucide créé avant les libellés (il reste dessous).
            _bars = UiKit.Box(parent, "FondBarres", InstrumentTheme.GaugePlate, new Vector2(0f, 0f), new Vector2(0f, 0f),
                              new Vector2(584f, 4f), new Vector2(432f, 68f), UiKit.Rounded);
            _bars.raycastTarget = false;
            _barGos.Add(_bars.gameObject);
            _accelLabel = UiKit.Label(parent, "Accel", "", 16f, Soft, TextAlignmentOptions.MidlineRight, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(590f, 40f), new Vector2(190f, 22f));
            UiKit.SetFloor(_accelLabel, 0.7f);
            var track = UiKit.Box(parent, "Accelerateur", Track, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(792f, 49f), new Vector2(200f, 8f));
            _barGos.Add(_accelLabel.gameObject); _barGos.Add(track.gameObject);
            _speed = UiKit.Box(track.transform, "Niveau", Yellow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
            _speed.rectTransform.pivot = new Vector2(0f, 0.5f);
            _speed.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _speed.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _shiftLabel = UiKit.Label(parent, "Sellette", "", 16f, Soft, TextAlignmentOptions.MidlineRight, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(590f, 12f), new Vector2(190f, 22f));
            UiKit.SetFloor(_shiftLabel, 0.7f);
            var shift = UiKit.Box(parent, "SellettePiste", Track, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(792f, 20f), new Vector2(200f, 4f));
            _barGos.Add(_shiftLabel.gameObject); _barGos.Add(shift.gameObject);
            _shiftMark = UiKit.Box(shift.transform, "Repere", Soft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 12f));
            _shiftMark.raycastTarget = false;
            // État (fermeture, oreilles, décrochage) : sa place en haut est fixée par PlayHud (pile des zones réservées).
            _status = UiKit.Label(parent, "Etat", "", 20f, UiTheme.StateWarning, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(760f, 28f));
        }

        // Accès aux cadres pour le contrôle des chevauchements (PlayHud) et la pile des zones réservées.
        public RectTransform CompassBlock => (RectTransform)_compassGo.transform;
        public RectTransform BrakeBox(bool left) => (RectTransform)(left ? _brakeL : _brakeR).transform.parent;
        public RectTransform Bars => _bars.rectTransform;
        public TMP_Text GValue => _gValue;
        public TMP_Text GMax => _gMax;
        public TMP_Text Status => _status;

        /// <summary>Vent fusionné au compas (lot 1) : direction d'où il vient (degrés vrais), vitesse déjà formatée.
        /// `known` faux (pas d'anémomètre, pas de vent lisible) : ni repère ni texte.</summary>
        public void SetWind(float fromDeg, bool known, string speedText)
        {
            _windKnown = known;
            _windSpeed = known ? speedText : "";
            if (!known) { _windMark.gameObject.SetActive(false); return; }
            // Repère sur l'anneau, dans le repère de la rose (qui tourne avec le cap) : même convention que les graduations.
            float r = fromDeg * Mathf.Deg2Rad;
            _windMark.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(r) * DiskRadius, Mathf.Cos(r) * DiskRadius);
            _windMark.gameObject.SetActive(true);
        }

        /// <summary>Met à jour les instruments. `hud` : mode (HudModes). Formes et fondus à chaque image, texte 5 fois par seconde au plus.</summary>
        public void Set(float dt, float headingDeg, float brakeL, float brakeR, float speedbar, float shift,
                        float gLoad, string status, int hud)
        {
            _maxG = Mathf.Max(_maxG, gLoad);
            // Cap : le disque tourne (N en haut quand le cap est au nord).
            _rose.localRotation = Quaternion.Euler(0f, 0f, headingDeg);
            _brakeL.fillAmount = 0.5f * Mathf.Clamp01(brakeL);
            _brakeR.fillAmount = 0.5f * Mathf.Clamp01(brakeR);
            _speed.rectTransform.sizeDelta = new Vector2(200f * Mathf.Clamp01(speedbar), 8f);
            _shiftMark.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(shift, -1f, 1f) * 96f, 0f);

            // G : aiguille sur un arc de 270° (0 G en bas à gauche, 3 G en bas à droite).
            float g = Mathf.Clamp(gLoad, 0f, 3f);
            float ang = (225f - g / 3f * 270f) * Mathf.Deg2Rad;
            _gDot.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 42f;

            ApplyDetail(dt, hud, brakeL, brakeR, speedbar, shift, gLoad);

            _uiTimer += dt;
            if (_uiTimer < 0.2f) return;
            _uiTimer = 0f;
            SetIfChanged(_heading, ref _lastHeading, Loc.Get("FH_HEADING").ToUpperInvariant() + " " + UiKit.Num(Mathf.RoundToInt(Mathf.Repeat(headingDeg, 360f)).ToString("0"), 3) + "°");
            SetIfChanged(_gValue, ref _lastG, UiKit.Num(UiKit.Dec(g, 1), 2) + " G");
            SetIfChanged(_gMax, ref _lastGMax, Loc.Get("FLIGHT_MAX_G") + " " + UiKit.Num(UiKit.Dec(_maxG, 1), 2));
            SetIfChanged(_brakeLPct, ref _lastBL, UiKit.Num(Mathf.RoundToInt(brakeL * 100f).ToString(), 3) + " %");
            SetIfChanged(_brakeRPct, ref _lastBR, UiKit.Num(Mathf.RoundToInt(brakeR * 100f).ToString(), 3) + " %");
            SetIfChanged(_accelLabel, ref _lastAccel, Loc.Get("FH_BAR").ToUpperInvariant() + " " + UiKit.Num(Mathf.RoundToInt(speedbar * 100f).ToString(), 3) + " %");
            SetIfChanged(_shiftLabel, ref _lastShift, Loc.Get("FH_SHIFT").ToUpperInvariant() + " " + SignedPct(shift));
            SetIfChanged(_status, ref _lastStatus, status);
            SetIfChanged(_windTxt, ref _lastWind, _windKnown ? Loc.Get("GPS_WIND").ToUpperInvariant() + (_windSpeed == "" ? "" : " " + _windSpeed) : "");
        }

        /// <summary>Quels instruments à la demande sont visibles (lot 1). Complet : tout. Essentiel : chacun quand son seuil est
        /// franchi (FlightReveal), avec 3 s de maintien puis fondu. Masqué : rien (le compas aussi), seule l'alerte reste.</summary>
        void ApplyDetail(float dt, int hud, float brakeL, float brakeR, float speedbar, float shift, float gLoad)
        {
            bool masked = hud == HudModes.Masked;
            bool complete = hud == HudModes.Complete;
            _compassGo.SetActive(!masked);
            if (masked)
            {
                _brakeReveal.Hide();
                _barReveal.Hide();
                _gReveal.Hide();
            }
            else
            {
                _brakeReveal.Update(dt, complete || FlightReveal.Brakes(brakeL, brakeR));
                _barReveal.Update(dt, complete || FlightReveal.Bars(speedbar, shift));
                _gReveal.Update(dt, complete || FlightReveal.GLoad(gLoad));
            }
            Fade(_brakeGos, _brakeReveal.Alpha);
            Fade(_barGos, _barReveal.Alpha);
            Fade(_dialGos, _gReveal.Alpha);
        }

        /// <summary>Opacité d'un ensemble (CanvasGroup) ; éteint (désactivé) quand l'opacité est nulle, pour qu'il ne compte plus
        /// dans le contrôle des chevauchements.</summary>
        static void Fade(List<GameObject> gos, float alpha)
        {
            foreach (var go in gos)
            {
                var cg = go.GetComponent<CanvasGroup>();
                if (cg == null) cg = go.AddComponent<CanvasGroup>();
                cg.alpha = alpha;
                bool on = alpha > 0.001f;
                if (go.activeSelf != on) go.SetActive(on);
            }
        }

        /// <summary>« +45 % » ou « −30 % » : signe et chiffres à largeur fixe.</summary>
        static string SignedPct(float v)
        {
            int p = Mathf.RoundToInt(v * 100f);
            return UiKit.Num((p < 0 ? "−" : "+") + Mathf.Abs(p).ToString(Inv), 4) + " %";
        }

        public void ResetMaxG() => _maxG = 1f;

        static void SetIfChanged(TMP_Text t, ref string last, string now)
        {
            if (t == null || last == now) return;
            last = now;
            t.text = ChMickair.Sim.Hud.TabularDigits.Wrap(now);   // chiffres tabulaires (charte) : la valeur ne danse pas
        }
    }
}
