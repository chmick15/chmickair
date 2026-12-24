using System.Globalization;
using ChMickair.Game.UI.Kit;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Bandeau « Radio : … » en vol (accessoire radio, en haut au centre). La décision (quel message, quand) est dans
// Sim/Radio/RadioFeed ; ici : le contenu lu dans la partie (vent au sol, risques, consigne de course) et le texte.
// Un message reste affiché 7 s, en fondu. Sans radio emportée, ou hors vol, le bandeau ne s'affiche pas.
namespace ChMickair.Game.UI
{
    public sealed class RadioBanner
    {
        public const float ShowS = 7f;
        const float FadeInS = 0.25f, FadeOutS = 0.8f;
        // Lot UI-2 : fond du panneau du kit (UiTheme.Panel), texte cyan (objectif, ton de la radio), taille « Texte ».
        static readonly Color Back = new Color(UiTheme.Panel.r, UiTheme.Panel.g, UiTheme.Panel.b, 1f);
        static readonly Color Ink = UiTheme.ToneObjective;

        readonly RadioFeed _feed = new RadioFeed();
        readonly Image _panel;

        /// <summary>Cadre du bandeau (v25) : la pile des zones réservées le place sous l'aide.</summary>
        public RectTransform Panel => _panel.rectTransform;
        readonly TextMeshProUGUI _text;
        float _left;

        public RadioBanner(Transform canvas)
        {
            _panel = UiKit.Panel(canvas, "Radio", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -164f), new Vector2(960f, 40f), 0.85f);   // v25 : sous la ligne d'aide, dans la colonne centrale (x 320 à 1280)
            _panel.color = Back;
            // Taille fixe, centrée dans le panneau (pas d'étirement : la largeur reste connue dès la création).
            _text = UiKit.Label(_panel.rectTransform, "Texte", "", UiTheme.Size(TextSize.Body), Ink, TextAlignmentOptions.Center,
                                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 30f), false);
            _text.textWrappingMode = TextWrappingModes.Normal;
            _text.overflowMode = TextOverflowModes.Ellipsis;
            // Masqué par les composants (pas par SetActive) : TextMesh Pro ne recalcule pas le texte d'un objet
            // créé désactivé (largeur nulle, rien ne s'affiche).
            _panel.enabled = false;
            _text.enabled = false;
        }

        /// <summary>Une image : la radio avance (en vol et radio emportée), affiche le message reçu, puis s'efface.
        /// inFlight : vrai seulement en vol et sans menu ouvert.</summary>
        public void Tick(float dt, ValleyBootstrap owner, bool inFlight)
        {
            _feed.Equipped = GearLoadout.HasRadio(PlayerInventory.Shared);
            bool live = inFlight && _feed.Equipped && owner.Weather != null;
            var snap = live ? Snapshot(owner) : default(RadioSnapshot);   // InFlight = false : la radio se remet à zéro
            if (_feed.Update(snap) is RadioLine line) Show(Compose(line));

            if (_left > 0f) _left -= dt;
            bool show = live && _left > 0f;
            _panel.enabled = show;
            _text.enabled = show;
            if (!show) return;
            float fade = Mathf.Clamp01(_left / FadeOutS) * Mathf.Clamp01((ShowS - _left) / FadeInS);
            _panel.color = new Color(Back.r, Back.g, Back.b, UiTheme.Panel.a * fade);
            _text.color = new Color(Ink.r, Ink.g, Ink.b, fade);
        }

        /// <summary>Largeur disponible (à côté du vario) : le texte passe à la ligne ; renvoie la hauteur du bandeau.</summary>
        public float FitTo(float width)
        {
            float inner = width - 24f;
            float h = string.IsNullOrEmpty(_text.text) ? 30f : Mathf.Clamp(_text.GetPreferredValues(_text.text, inner, 0f).y, 30f, 90f);
            _text.rectTransform.sizeDelta = new Vector2(inner, h);
            return h + 10f;
        }

        void Show(string text)
        {
            _text.text = text;
            _left = ShowS;
        }

        /// <summary>Ce que la radio sait de la partie : vent au sol au point du pilote (sans thermiques), risques du
        /// bulletin, consigne de la mission en cours (vide hors mission).</summary>
        static RadioSnapshot Snapshot(ValleyBootstrap owner)
        {
            var w = owner.Weather;
            var pg = owner.Parapente;
            var pilot = pg.PilotWorldPosition();
            float ground = owner.Region.GroundAt(pilot.X, pilot.Z);
            var flow = w.HorizontalFlow(new System.Numerics.Vector3(pilot.X, ground + 3f, pilot.Z));
            var p = w.Preset;
            string race = "";
            var m = owner.Missions;
            if (m != null && m.Task != null && m.Task.Status == TaskStatus.Running) race = m.Task.ObjectiveKey ?? "";
            return new RadioSnapshot
            {
                T = w.TimeS,
                InFlight = true,
                GroundKmh = flow.Length() * 3.6f,
                OverdevRisk = RadioFeed.OverdevRisk(p.Overdevelop),
                StormRisk = RadioFeed.StormRisk(p.Overdevelop, p.Humid, w.Hour()),
                RaceObjectiveKey = race,
            };
        }

        /// <summary>Texte du message, traduit : « Radio : … ».</summary>
        static string Compose(RadioLine l)
        {
            string trend = Loc.Get(l.Trend > 0 ? "RADIO_TREND_UP" : l.Trend < 0 ? "RADIO_TREND_DOWN" : "RADIO_TREND_STABLE");
            // Vent au sol dans l'unité des vitesses (v20) : « 12 km/h » ou « 3,4 m/s ».
            string kmh = GameSettings.SpeedText(l.Kmh / 3.6f);
            string body;
            switch (l.Kind)
            {
                case RadioKind.Bulletin: body = Loc.F("RADIO_BULLETIN", kmh, trend); break;
                case RadioKind.BulletinOverdev: body = Loc.F("RADIO_BULLETIN_OVERDEV", kmh, trend); break;
                case RadioKind.WindUp: body = Loc.F("RADIO_WIND_UP", kmh); break;
                case RadioKind.Storm: body = Loc.Get("RADIO_STORM"); break;
                default: body = Loc.F("RADIO_RACE", Loc.Get(l.ArgKey)); break;
            }
            return Loc.F("RADIO_LINE", body);
        }
    }
}
