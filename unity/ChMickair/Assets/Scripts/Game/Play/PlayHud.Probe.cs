using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChMickair.Game.Play
{
    // Sonde d'air (chantier 5, P3). Touche U, en vol : mesure l'air thermique (ThermalField.VerticalAt, la même lecture que l'IA de
    // compétition) en quatre points à 25 m (devant, derrière, gauche, droite) et le montre 3 s dans la zone « Sonde » de la
    // charte des messages (MessageZones.Probe : colonne de gauche, sans chevauchement). Une sonde toutes les 2 s au plus. Aucune
    // écriture dans la simulation ; pas de portée magique.
    public sealed partial class PlayHud
    {
        readonly AirProbeState _probe = new AirProbeState();
        RectTransform _probeBox;
        TextMeshProUGUI _probeTxt;
        ThermalAvail _probeAvail;

        void BuildProbe(Transform g)
        {
            var box = MessageZones.Probe();
            var tl = new Vector2(0f, 1f);
            var img = UiKit.Panel(g, "Sonde", tl, tl, new Vector2(box.X, -box.Y), new Vector2(box.W, box.H), 0.92f);
            _probeBox = img.rectTransform;
            _probeTxt = UiKit.Label(_probeBox, "Texte", "", UiTheme.Size(TextSize.Caption), UiTheme.TextPrimary, TextAlignmentOptions.TopLeft, tl, tl,
                                    new Vector2(UiTheme.Space.Default, -UiTheme.Space.Tight), new Vector2(box.W - 2f * UiTheme.Space.Default, box.H - 2f * UiTheme.Space.Tight), false);
            _probeTxt.textWrappingMode = TextWrappingModes.Normal;   // V34 : la ligne explicative (pas de thermique) passe à la ligne
            _probeBox.gameObject.SetActive(false);
        }

        /// <summary>U : sonde l'air autour du pilote (en vol seulement).</summary>
        void ProbeAir()
        {
            var pg = _owner.Parapente;
            if (pg == null || _owner.Weather == null) return;
            if (pg.CurrentState != ChMickair.Sim.Paraglider.State.Flying)
            {
                Message(Loc.Get("PROBE_NOT_FLYING"), 2.5f);   // V34 : jamais une touche muette
                return;
            }
            var p = pg.PilotWorldPosition();
            var here = new System.Numerics.Vector3(p.X, p.Y, p.Z);
            var avail = ThermalAvailability.Of(_owner.Weather, here);
            if (_probe.TryProbe(Time.unscaledTimeAsDouble, _owner.Weather.Thermals, new System.Numerics.Vector3(p.X, p.Y, p.Z),
                            pg.HeadingDeg * Mathf.Deg2Rad, _owner.Weather.Preset.Humid))
                _probeAvail = avail;   // l'explication suit la lecture affichée (une sonde refusée par la cadence ne la change pas)
        }

        static string HexOf(Color c) => ColorUtility.ToHtmlStringRGB(c);

        string ProbeLine(ProbeDir d, ProbeReading r)
        {
            string key = d == ProbeDir.Front ? "PROBE_FRONT" : d == ProbeDir.Back ? "PROBE_BACK" : d == ProbeDir.Left ? "PROBE_LEFT" : "PROBE_RIGHT";
            string val = Loc.F("PROBE_VAL", r.Value(d));
            bool best = r.Worth && r.Best == d;
            string line = Loc.Get(key) + "<pos=150>" + val;
            return best ? "<color=#" + HexOf(UiTheme.StateSuccess) + ">" + line + "</color>" : line;
        }

        /// <summary>Affiche ou masque le résultat (3 s) ; le texte n'est recomposé que quand la sonde change.</summary>
        void RefreshProbe(bool hike)
        {
            bool show = !hike && _probe.Visible(Time.unscaledTimeAsDouble) && !Modal;
            if (_probeBox.gameObject.activeSelf != show) _probeBox.gameObject.SetActive(show);
            if (!show) return;
            var r = _probe.Reading;
            // V34 : sans thermique, la dernière ligne dit POURQUOI l'air est à ±0 (matin, trop faible, rien à moins de 3 km).
            string whyNone = ThermalAvailability.KeyOf(_probeAvail);
            string verdict = whyNone.Length > 0 && !r.Worth ? Loc.Get(whyNone)
                           : r.Worth ? Loc.F("PROBE_BEST", Loc.Get(r.Best == ProbeDir.Front ? "PROBE_FRONT" : r.Best == ProbeDir.Back ? "PROBE_BACK" : r.Best == ProbeDir.Left ? "PROBE_LEFT" : "PROBE_RIGHT"))
                                         : Loc.Get("PROBE_NONE");
            string txt = "<color=#" + HexOf(UiTheme.Accent) + ">" + Loc.Get("PROBE_TITLE") + "</color>\n"
                       + ProbeLine(ProbeDir.Front, r) + "\n" + ProbeLine(ProbeDir.Back, r) + "\n" + ProbeLine(ProbeDir.Left, r) + "\n" + ProbeLine(ProbeDir.Right, r)
                       + "\n<color=#" + HexOf(UiTheme.TextSecondary) + ">" + verdict + "</color>";
            UiKit.SetText(_probeTxt, txt);
            // La boîte suit son texte : l'explication « aucun thermique… » dépassait en bas.
            float inner = _probeTxt.rectTransform.sizeDelta.x;
            float h = Mathf.Max(MessageZones.ProbeHeight, _probeTxt.GetPreferredValues(txt, inner, 0f).y + 2f * UiTheme.Space.Tight + 4f);
            if (Mathf.Abs(_probeBox.sizeDelta.y - h) > 1f)
            {
                _probeBox.sizeDelta = new Vector2(_probeBox.sizeDelta.x, h);
                _probeTxt.rectTransform.sizeDelta = new Vector2(inner, h - 2f * UiTheme.Space.Tight);
            }
        }
    }
}
