using System;
using ChMickair.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Vario « e-ink » (esprit de l'écran de Ridge & Thermal, références client) : boîtier sombre arrondi,
// écran gris clair ; en-tête (heure · batterie ; lot 1 : le libellé « GPS 3D » a été retiré, il doublait la carte GPS), gros chiffre de vario avec flèche et unité,
// histogramme des 30 dernières secondes, puis ALT / AGL / AIR (vitesse air, v17 : la vitesse sol est au GPS).
// Chaque valeur a une largeur fixe (chiffres complétés, signe toujours présent, flèche dans une chasse fixe) :
// rien ne se décale quand la valeur change. Les valeurs sont écrites 5 fois par seconde au plus.
namespace ChMickair.Game.UI
{
    public sealed class VarioInstrument
    {
        public const int HistN = 60;          // 30 s à raison d'un échantillon toutes les 0,5 s
        const float HistSample = 0.5f;
        // Écran LCD : garde son look de verre gris-vert (exception documentée, charte § 11) ; encre, descente, coque et liseré
        // viennent de la palette (Sim/Hud/InstrumentPalette, paires « Vario LCD » prouvées AA/AAA).
        static readonly Color Screen = InstrumentTheme.LcdScreen;
        static readonly Color ScreenInk = InstrumentTheme.LcdInk;
        static readonly Color Faint = InstrumentTheme.LcdFaint;
        static readonly Color Sink = InstrumentTheme.LcdSink;

        readonly Image[] _bars = new Image[HistN];
        readonly float[] _hist = new float[HistN];
        int _histPos;
        float _histTimer, _textTimer, _shown;
        TextMeshProUGUI _time, _arrow, _value, _unit, _altV, _aglV, _gsV, _airLabel;
        Image _batteryFill;
        string _lastValue = "", _lastArrow = "", _lastAlt = "", _lastAgl = "", _lastGs = "", _lastTime = "", _lastAirLabel = "";
        Color _lastColor;

        public RectTransform Root { get; private set; }

        /// <summary>Vario de poignet emporté (GearLoadout.HasVario). Sans lui : le chiffre affiche « -- », l'histogramme ne
        /// bouge plus ; l'altitude, le sol et la vitesse restent affichés.</summary>
        public bool Connected = true;

        /// <summary>Vario de poignet (v19) : le chiffre est une moyenne sur 20 s ; l'unité le dit (« m/s 20s », 64 px).</summary>
        public bool Averaged
        {
            set
            {
                if (_unit != null) _unit.text = value ? "m/s\n20 s" : "m/s";
            }
        }

        public void Build(Transform parent)
        {
            Root = UiKit.Obj(parent, "VarioEInk", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(300f, 236f));
            // Boîtier : coque, liseré sombre, écran.
            UiKit.Box(Root, "Coque", InstrumentTheme.LcdCase, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(300f, 236f));
            UiKit.Box(Root, "Liseré", InstrumentTheme.LcdRim, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 4f), new Vector2(292f, 228f));
            var screen = UiKit.Box(Root, "Ecran", Screen, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), new Vector2(276f, 212f));
            var s = screen.rectTransform;

            // En-tête (hauteur 26 : le texte de 14 px ne déborde pas sur le filet). Lot 1 : l'heure seule, au centre.
            _time = UiKit.Label(s, "Heure", "--:--", 14f, ScreenInk, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(80f, 20f), false);
            _time.text = "--:--";
            var bat = UiKit.Box(s, "Batterie", ScreenInk, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -11f), new Vector2(22f, 11f));
            var batIn = UiKit.Box(bat.transform, "Fond", Screen, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(2f, 2f), new Vector2(18f, 7f));
            _batteryFill = UiKit.Box(batIn.transform, "Charge", ScreenInk, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(16f, 5f));
            UiKit.Box(s, "Bouton", ScreenInk, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -13f), new Vector2(3f, 5f));
            UiKit.Box(s, "Filet", ScreenInk, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -31f), new Vector2(252f, 1.5f));

            // Chiffre du vario : flèche (chasse fixe), valeur (chasse fixe, alignée à droite), unité.
            _arrow = UiKit.Label(s, "Fleche", "–", 26f, ScreenInk, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -38f), new Vector2(34f, 40f), false);
            // v20 : colonnes fixes, sans recouvrement : la valeur s'arrête à x = 194, l'unité (m/s, puis 20 s dessous) commence à 200.
            _value = UiKit.Label(s, "Vario", "+0.0", 62f, ScreenInk, TextAlignmentOptions.MidlineRight, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -36f), new Vector2(150f, 80f), false);
            _unit = UiKit.Label(s, "Unite", "m/s", 16f, ScreenInk, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(200f, -46f), new Vector2(68f, 42f), false);

            // Histogramme 30 s : une barre par échantillon, centrée sur zéro (amplitude ±28 px).
            float slot = 252f / HistN;
            const float baseY = -134f;
            UiKit.Box(s, "Zero", ScreenInk, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(12f, baseY), new Vector2(252f, 1f));
            for (int i = 0; i < HistN; i++)
                _bars[i] = UiKit.Box(s, "Barre" + i, Faint, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(12f + slot * i + slot * 0.5f, baseY), new Vector2(Mathf.Max(1f, slot - 1.2f), 1f), null);
            UiKit.Label(s, "Titre30s", "30 s", 14f, ScreenInk, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -108f), new Vector2(60f, 18f), false);

            // Ligne du bas : ALT / AGL / GS (libellé 16 px, valeur 20 px).
            float[] cols = { 12f, 104f, 196f };
            string[] labels = { "ALT", Loc.Get("VARIO_AGL"), Loc.Get("VARIO_AIR") };   // AGL traduit (SOL / AGL / SUELO), v17 lot 7
            var values = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                var lab = UiKit.Label(s, "Libelle" + labels[i], labels[i], 16f, ScreenInk, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(cols[i], -166f), new Vector2(84f, 20f), false);
                if (i == 2) _airLabel = lab;   // v21 : « AIR km/h » ou « AIR m/s », comme la vitesse affichée
                values[i] = UiKit.Label(s, "Valeur" + labels[i], "0 m", 20f, ScreenInk, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(cols[i], -184f), new Vector2(92f, 26f), false);
            }
            _altV = values[0];
            _aglV = values[1];
            _gsV = values[2];
        }

        /// <summary>Met à jour le vario (lissé), l'histogramme et les valeurs (texte 5 fois par seconde au plus).</summary>
        public void Set(float dt, float vario, float altM, float aglM, float airKmh, string clock)
        {
            _textTimer += dt;
            if (Connected)
            {
                _shown = Mathf.Lerp(_shown, vario, Mathf.Clamp01(dt / 0.4f));
                _histTimer += dt;
                if (_histTimer >= HistSample)
                {
                    _histTimer = 0f;
                    _hist[_histPos] = _shown;
                    _histPos = (_histPos + 1) % HistN;
                    DrawHistogram();
                }
            }
            if (_textTimer < 0.2f) return;
            _textTimer = 0f;

            // Arrondi au dixième avant tout : « −0.0 » n'existe pas, le signe est toujours présent.
            float r = Mathf.Clamp(Mathf.Round(_shown * 10f) / 10f, -9.9f, 9.9f);
            string v = UiKit.Sign(r, UiKit.Dec(Math.Abs(r), 1));
            string arrow = r > 0.1f ? "▲" : r < -0.1f ? "▼" : "–";
            Color col = r < -2.5f ? Sink : ScreenInk;
            if (!Connected) { v = "--"; arrow = "–"; col = ScreenInk; }
            SetIfChanged(_value, ref _lastValue, v);
            SetIfChanged(_arrow, ref _lastArrow, UiKit.Symbol(arrow));
            if (_lastColor != col) { _value.color = col; _arrow.color = col; _lastColor = col; }
            SetIfChanged(_altV, ref _lastAlt, UiKit.Num(Math.Round(altM).ToString("0", System.Globalization.CultureInfo.InvariantCulture), 4) + " m");
            SetIfChanged(_aglV, ref _lastAgl, UiKit.Num(Math.Round(aglM).ToString("0", System.Globalization.CultureInfo.InvariantCulture), 4) + " m");
            // Vitesse air dans l'unité du réglage (v21) : km/h entiers, ou m/s à 0,1 près (la valeur d'entrée est en km/h).
            bool kmh = GameSettings.WindKmh;
            string air = kmh ? UiKit.Num(Math.Round(airKmh).ToString("0", System.Globalization.CultureInfo.InvariantCulture), 3) : UiKit.Num(UiKit.Dec(airKmh / 3.6f, 1), 3);
            SetIfChanged(_gsV, ref _lastGs, air);
            SetIfChanged(_airLabel, ref _lastAirLabel, Loc.Get("VARIO_AIR") + " " + GameSettings.SpeedUnit);
            SetIfChanged(_time, ref _lastTime, clock);
        }

        void DrawHistogram()
        {
            float slot = 252f / HistN;
            for (int i = 0; i < HistN; i++)
            {
                float val = _hist[(_histPos + i) % HistN];
                float h = Mathf.Clamp(Mathf.Abs(val) / 4f, 0f, 1f) * 28f;
                var rt = _bars[i].rectTransform;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Max(h, 1f));
                float sign = val >= 0f ? 1f : -1f;
                rt.anchoredPosition = new Vector2(12f + slot * i + slot * 0.5f, -134f + sign * h * 0.5f);
                _bars[i].color = val > 0.2f ? ScreenInk : val < -1.5f ? Sink : InstrumentTheme.LcdOff;
            }
        }

        /// <summary>Niveau de batterie affiché (0..1).</summary>
        public void SetBattery(float level)
        {
            if (_batteryFill != null) _batteryFill.rectTransform.sizeDelta = new Vector2(16f * Mathf.Clamp01(level), 5f);
        }

        static void SetIfChanged(TMP_Text t, ref string last, string now)
        {
            if (t == null || last == now) return;
            last = now;
            t.text = ChMickair.Sim.Hud.TabularDigits.Wrap(now);   // chiffres tabulaires (charte) : la valeur ne danse pas
        }
    }
}
