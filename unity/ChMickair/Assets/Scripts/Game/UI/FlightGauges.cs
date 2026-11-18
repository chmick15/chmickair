using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Instruments complémentaires du vol (références client, 3.webp) :
//  - compas en perspective (disque incliné, N/E/S/W qui tournent avec le cap) : le cap seulement (v17, le vent est au GPS) ;
//  - indicateur de G (cadran, valeur et maximum) ;
//  - jauges de frein gauche et droite en arcs (pourcentage), accélérateur et sellette en barres ;
//  - ligne d'état (fermeture, oreilles, décrochage), sous l'aide.
// Valeurs à largeur fixe (chiffres complétés, signe toujours présent) et écrites 5 fois par seconde au plus.
namespace ChMickair.Game.UI
{
    public sealed class FlightGauges
    {
        static readonly Color Cyan = new Color(0.6f, 0.92f, 1f, 1f);
        static readonly Color Yellow = new Color(1f, 0.84f, 0.3f, 1f);
        static readonly Color Track = new Color(1f, 1f, 1f, 0.2f);
        static readonly Color Soft = new Color(1f, 1f, 1f, 0.92f);
        static readonly Color Muted = new Color(1f, 1f, 1f, 0.7f);
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        RectTransform _rose;
        TextMeshProUGUI _heading, _gValue, _gMax, _brakeLPct, _brakeRPct, _accelLabel, _shiftLabel, _status;
        Image _brakeL, _brakeR, _speed, _shiftMark, _gDot, _bars;
        // Ensembles masqués selon l'interface en vol (SetMode) : compas, cadran G, freins, accélérateur et sellette.
        GameObject _compassGo, _dialGo;
        readonly System.Collections.Generic.List<GameObject> _brakeGos = new System.Collections.Generic.List<GameObject>();
        readonly System.Collections.Generic.List<GameObject> _barGos = new System.Collections.Generic.List<GameObject>();
        float _maxG = 1f;
        string _lastHeading = "", _lastG = "", _lastGMax = "", _lastBL = "", _lastBR = "", _lastAccel = "", _lastShift = "", _lastStatus = "";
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
            // Bloc du compas (sans fond : le disque se dessine sur le ciel).
            var block = UiKit.Obj(parent, "Compas", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 436f), new Vector2(250f, 190f));
            _compassGo = block.gameObject;
            _heading = UiKit.Label(block, "Cap", "CAP 000°", 16f, Soft, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -2f), new Vector2(200f, 22f));

            // Disque : anneau aplati (perspective), la rose tourne dedans.
            var disk = UiKit.Obj(block, "Disque", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(206f, 206f));
            disk.localScale = new Vector3(1f, 0.5f, 1f);
            UiKit.Box(disk, "Anneau", new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(206f, 206f), UiKit.RingOf(0.018f)).raycastTarget = false;
            UiKit.Box(disk, "Fond", new Color(0.02f, 0.05f, 0.07f, 0.28f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(196f, 196f), UiKit.Circle).raycastTarget = false;
            _rose = UiKit.Obj(disk, "Rose", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(206f, 206f));
            for (int k = 0; k < 36; k++)
            {
                float a = k * 10f;
                bool major = k % 9 == 0;
                var tick = UiKit.Box(_rose, "Trait" + k, new Color(Cyan.r, Cyan.g, Cyan.b, major ? 0.95f : 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                     new Vector2(Mathf.Sin(a * Mathf.Deg2Rad) * 96f, Mathf.Cos(a * Mathf.Deg2Rad) * 96f), new Vector2(major ? 3f : 1.6f, major ? 12f : 7f));
                tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -a);
                tick.raycastTarget = false;
            }
            string[] names = { "N", "E", "S", "W" };
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f;
                var t = UiKit.Label(_rose, "Point" + names[k], names[k], 24f, UiKit.Cyan, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                    new Vector2(Mathf.Sin(a * Mathf.Deg2Rad) * 72f, Mathf.Cos(a * Mathf.Deg2Rad) * 72f), new Vector2(40f, 34f), false);
                t.fontStyle = FontStyles.Bold;
            }
            // Repère du pilote : triangle blanc fixe au centre (cap en haut).
            UiKit.Label(disk, "Repere", UiKit.Symbol("▲"), 26f, Soft, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(40f, 30f), true).rectTransform.localScale = new Vector3(1f, 2f, 1f);
        }

        void BuildGDial(Transform parent)
        {
            // v21 : décalé vers la gauche, pour ne pas toucher la rose du compas (« 1,0 G » et « G max » s'élargissent à 150 %).
            var dial = UiKit.Obj(parent, "Cadran G", new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-370f, 500f), new Vector2(96f, 96f));
            _dialGo = dial.gameObject;
            UiKit.Box(dial, "Anneau", new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f), UiKit.RingOf(0.05f)).raycastTarget = false;
            _gDot = UiKit.Box(dial, "Aiguille", Soft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f), UiKit.Circle);
            _gDot.raycastTarget = false;
            _gValue = UiKit.Label(dial, "Valeur", "1.0 G", 18f, Soft, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(92f, 24f));
            // v22 : sur fond sombre translucide (comme les freins) et plus clair, pour lire « G max » sur le ciel.
            _gMax = UiKit.Backed(dial, "Max", Loc.Get("FLIGHT_MAX_G") + " 1.0", 16f, new Color(1f, 0.85f, 0.6f, 1f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(150f, 20f));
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
            UiKit.Box(g, "FondFrein", new Color(0.02f, 0.03f, 0.04f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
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
            _bars = UiKit.Box(parent, "FondBarres", new Color(0.02f, 0.03f, 0.04f, 0.5f), new Vector2(0f, 0f), new Vector2(0f, 0f),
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
            _status = UiKit.Label(parent, "Etat", "", 20f, UiKit.Warm, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(760f, 28f));
        }

        // Accès aux cadres pour le contrôle des chevauchements (PlayHud) et la pile des zones réservées.
        public RectTransform CompassBlock => (RectTransform)_compassGo.transform;
        public RectTransform BrakeBox(bool left) => (RectTransform)(left ? _brakeL : _brakeR).transform.parent;
        public RectTransform Bars => _bars.rectTransform;
        public TMP_Text GValue => _gValue;
        public TMP_Text GMax => _gMax;
        public TMP_Text Status => _status;

        /// <summary>Met à jour les instruments (formes à chaque image, texte 5 fois par seconde au plus).</summary>
        public void Set(float dt, float headingDeg, float brakeL, float brakeR, float speedbar, float shift,
                        float gLoad, string status)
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
        }

        /// <summary>« +45 % » ou « −30 % » : signe et chiffres à largeur fixe.</summary>
        static string SignedPct(float v)
        {
            int p = Mathf.RoundToInt(v * 100f);
            return UiKit.Num((p < 0 ? "−" : "+") + Mathf.Abs(p).ToString(Inv), 4) + " %";
        }

        public void ResetMaxG() => _maxG = 1f;

        /// <summary>Interface en vol (v17) : complète = tout ; réduite = ni compas, ni cadran G, ni freins ni barres (vario
        /// et aide restent) ; immersion = ni compas, ni cadran, ni freins, ni barres. L'état (fermeture, décrochage) reste
        /// dans tous les modes : c'est une alerte.</summary>
        public void SetMode(int hud)
        {
            bool full = hud == GameSettings.HudFull;
            _compassGo.SetActive(full);
            _dialGo.SetActive(full);
            foreach (var g in _brakeGos) g.SetActive(full);
            foreach (var g in _barGos) g.SetActive(full);
        }

        static void SetIfChanged(TMP_Text t, ref string last, string now)
        {
            if (t == null || last == now) return;
            last = now;
            t.text = now;
        }
    }
}
