using System;
using System.Collections.Generic;
using System.Globalization;
using ChMickair.Game;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using SN = System.Numerics;

// GPS-vario de randonnée (game/src/ui/gps_device.gd) : carte orientée cap en haut qui guide le joueur
// (sentiers, lieux, itinéraire, trace colorée par le vario, repère) et six champs de données.
//  - à pied : altitude, vitesse, cap, puis, si un repère est posé, distance, dénivelé et temps jusqu'à lui ;
//  - en vol (v17) : finesse air et finesse sol (étiquetées), vent, vitesse sol ; le vario, l'altitude et la hauteur sol sont au
//    vario e-ink, le cap à la boussole.
// Bande du bas (v12) : une flèche qui pointe le repère par rapport au cap, sa distance et son dénivelé ; en vol, la
// finesse requise pour l'atteindre, comparée à la finesse actuelle (« atteignable » / « trop loin »).
// Visible avec la voile (sortie du sac : étalage, gonflage, vol, atterrissage, pliage), ou à pied quand un repère est posé
// (la marche sans repère n'a pas de GPS). N : grand → compact → masqué (en vol) ; + / − : zoom.
// Lot 1 (décision « essentiel + détails à la demande ») : en vol, la carte n'apparaît qu'à la demande (N, ou mode complet)
// ou à l'approche d'une balise (1,5 km) et du posé (120 m) ; elle s'éteint en fondu 3 s après. Elle ne répète plus le vent
// (au compas) ni l'heure (au vario) : la ligne d'état et les champs en vol ne gardent que la finesse et la vitesse sol.
namespace ChMickair.Game.UI
{
    public sealed class GpsDevice
    {
        public enum SizeMode { Full, Compact, Hidden }

        const float MapH = 230f;
        const float FrameH = 416f;      // 362 px de champs et de carte, plus la bande du repère (54 px) en bas
        static readonly float[] Zooms = { 4f, 8f, 16f, 32f, 64f };   // mètres par pixel
        // Charte (bloc 3, lot 3) : états et teintes du HUD viennent de UiTheme ; plaque 96 % (AA prouvé, neige comprise).
        static readonly Color GoodColor = UiTheme.StateSuccess, BadColor = UiTheme.StateDanger,
                              ClimbColor = UiTheme.Accent, HintColor = UiTheme.TextSecondary;

        readonly ValleyBootstrap _o;
        readonly Func<Poi, bool> _visible;
        readonly List<(float x, float z, float v)> _track = new List<(float x, float z, float v)>();
        readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[6];
        readonly TextMeshProUGUI[] _values = new TextMeshProUGUI[6];
        readonly string[] _lastLabel = new string[6];
        readonly string[] _lastValue = new string[6];
        RectTransform _frame;
        TextMeshProUGUI _status, _wpLine1, _wpLine2;
        OverlayGraphic _arrow;
        RegionMapView _map;
        float _trackT, _fieldAcc;
        int _zoom = 1;
        bool _flying;
        bool _hasGps;                     // GPS emporté (GearLoadout.HasGps) : sans lui, pas d'écran GPS en vol
        bool _wpWasSet;
        SizeMode _size = SizeMode.Hidden; // taille en vol (N) : masquée par défaut (lot 1), la carte vient à la demande
        readonly RevealTimer _reveal = new RevealTimer();   // apparition et fondu (lot 1)
        bool _revealNow;                  // la carte est dessinée à cette image
        readonly List<SN.Vector3> _pathBuf = new List<SN.Vector3>();

        /// <summary>Cadre du GPS (contrôle des chevauchements, PlayHud).</summary>
        public RectTransform Frame => _frame;

        public GpsDevice(Transform canvas, ValleyBootstrap owner, Func<Poi, bool> visible)
        {
            _o = owner;
            _visible = visible;
            _frame = UiKit.Panel(canvas, "GPS", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector2(372f, FrameH), (float)BrandPalette.HudAlpha).rectTransform;
            _frame.gameObject.AddComponent<CanvasGroup>();   // opacité du fondu (lot 1)
            _status = UiKit.Label(_frame, "Etat", "", 14f, UiTheme.ToneNeutral, TextAlignmentOptions.MidlineLeft,
                                  new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -10f), new Vector2(348f, 20f), false);
            _status.overflowMode = TextOverflowModes.Ellipsis;
            // v22 (150 %) : la ligne d'état, les libellés des champs (VITESSE SOL, FINESSE SOL, PLANEO SUELO…) et la bande du
            // repère se réduisent un peu pour tenir dans leur cadre, au lieu de se couper avec « … ».
            UiKit.SetFloor(_status, 0.75f);
            _map = new RegionMapView(_frame, owner.Region, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(186f, -147f), new Vector2(320f, MapH), true);
            for (int i = 0; i < 6; i++)
            {
                float x = 12f + (i % 3) * 122f;
                float y = i < 3 ? -270f : -314f;
                _labels[i] = UiKit.Label(_frame, "Champ" + i, "", 16f, UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft,
                                         new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y + 4f), new Vector2(116f, 24f), false);   // 24 : la grille de 8 ramenait 20 à 16, trop bas pour la ligne de Sora (libellés disparus)
                _values[i] = UiKit.Label(_frame, "Valeur" + i, "", 20f, UiTheme.TextPrimary, TextAlignmentOptions.MidlineLeft,
                                         new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y - 20f), new Vector2(116f, 28f), false);
                _values[i].overflowMode = TextOverflowModes.Ellipsis;
                _labels[i].overflowMode = TextOverflowModes.Ellipsis;
                UiKit.SetFloor(_labels[i], 0.9f);
                UiKit.SetFloor(_values[i], 0.9f);
            }
            // Bande du repère (bas du cadre) : flèche, ligne de distance et de dénivelé, ligne de finesse ou d'aide.
            _arrow = NewArrow(_frame);
            _wpLine1 = UiKit.Label(_frame, "RepereLigne1", "", 17f, UiTheme.TextPrimary, TextAlignmentOptions.MidlineLeft,
                                   new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 27f), new Vector2(300f, 22f), false);
            _wpLine2 = UiKit.Label(_frame, "RepereLigne2", "", 14f, HintColor, TextAlignmentOptions.MidlineLeft,
                                   new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 5f), new Vector2(300f, 20f), false);
            _wpLine1.overflowMode = TextOverflowModes.Ellipsis;
            _wpLine2.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.SetFloor(_wpLine1, 0.85f);
            UiKit.SetFloor(_wpLine2, 0.85f);
            _frame.gameObject.SetActive(false);
        }

        static OverlayGraphic NewArrow(Transform parent)
        {
            var go = new GameObject("Fleche", typeof(RectTransform), typeof(CanvasRenderer), typeof(OverlayGraphic));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            var g = go.GetComponent<OverlayGraphic>();
            g.raycastTarget = false;
            return g;
        }

        /// <summary>N : grand → compact (plus petit, 3 champs) → masqué → grand. Sans effet à pied (tablette absente).</summary>
        public void CycleSize()
        {
            if (!_flying || !_hasGps) return;
            _size = (SizeMode)(((int)_size + 1) % 3);
        }

        /// <summary>Mode courant : à pied (false) ou en vol (true). La taille en vol est gardée.</summary>
        public void SetFlying(bool flying)
        {
            _flying = flying;
        }

        public void ZoomBy(int step) => _zoom = Mathf.Clamp(_zoom + step, 0, Zooms.Length - 1);

        /// <summary>Ancienne demande de masquage (menu, mode), gardée pour l'appelant. Sans effet depuis le lot 1 : la carte se
        /// règle ici, d'après l'état réel du HUD (PlayHud.Modal) et le mode essentiel, complet ou masqué.</summary>
        public void Suspend(bool on) { }

        void ApplyVisibility()
        {
            bool compact = _flying && _size == SizeMode.Compact;
            _frame.localScale = Vector3.one * (compact ? 0.72f : 1f);
            // En vol, seule la rangée du haut (finesse air, finesse sol, vitesse sol) : la rangée du bas est coupée.
            for (int i = 3; i < 6; i++)
            {
                bool on = !compact && !_flying;
                _labels[i].gameObject.SetActive(on);
                _values[i].gameObject.SetActive(on);
            }
        }

        /// <summary>Carte visible à cette image (lot 1) : à pied, avec un repère posé ; en vol, à la demande (N, mode complet)
        /// ou à l'approche d'une balise ou du posé ; masquée en mode masqué. Fondu de 3 s après la fin de la demande.</summary>
        bool WantedNow(bool flying)
        {
            if (!_hasGps && flying) return false;
            if (!flying) return _o.Target.IsSet;
            int hud = GameSettings.HudMode;
            if (hud == HudModes.Masked) return false;
            if (hud == HudModes.Complete) return true;
            var pg = _o.Parapente;
            bool approach;
            if (_o.Target.IsSet)
            {
                SN.Vector3 p = pg.PilotWorldPosition();
                approach = FlightReveal.GpsNeeded(true, ChMickair.Sim.Waypoint.Horizontal(p.X, p.Z, _o.Target.X, _o.Target.Z), true, pg.HeightAboveGround());
            }
            else approach = FlightReveal.GpsNeeded(false, 0f, true, pg.HeightAboveGround());
            return _size != SizeMode.Hidden || approach;
        }

        public void Tick(float dt, bool flying)
        {
            // Équipement emporté (sac et menu) : relu à chaque image, car il peut changer entre deux vols.
            bool gps = GearLoadout.HasGps(PlayerInventory.Shared);
            if (gps != _hasGps) _hasGps = gps;
            SetFlying(flying);
            if (_o.Target.IsSet != _wpWasSet) _wpWasSet = _o.Target.IsSet;
            if (_frame == null) return;
            // Menu, carte ou fenêtre ouverts : la carte se tait (le HUD entier se cache). Sinon : apparition ou fondu.
            bool modal = _o.Hud != null && _o.Hud.Modal;
            bool want = !modal && WantedNow(flying);
            if (want) _reveal.Update(dt, true);
            else if (flying) _reveal.Update(dt, false);
            else _reveal.Hide();
            if (modal) _reveal.Hide();
            var cg = _frame.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = _reveal.Alpha;
            bool shown = _reveal.Shown;
            if (_frame.gameObject.activeSelf != shown) _frame.gameObject.SetActive(shown);
            ApplyVisibility();
            if (!shown) return;
            var w = _o.Walker;
            var pg = _o.Parapente;
            SN.Vector3 pos = flying ? pg.PilotWorldPosition() : w.Position;
            float heading = flying ? pg.HeadingDeg * Mathf.Deg2Rad : w.Heading;
            float vario = flying ? pg.Vario : 0f;

            _trackT += dt;
            if (_trackT > 0.5f)
            {
                _trackT = 0f;
                _track.Add((pos.X, pos.Z, vario));
                if (_track.Count > 240) _track.RemoveAt(0);
            }

            float hr = _o.Weather.Hour();
            string zoomTxt = "1:" + ((int)(Zooms[_zoom] * 100f)).ToString(CultureInfo.InvariantCulture);
            // v24 : séparateurs simples : « échelle 1:300 » tient dans la ligne (il était coupé en « échell… »).
            // Lot 1 : en vol, l'heure reste au vario (pas de doublon) ; la ligne donne le lieu et l'échelle.
            string place = Loc.PlaceName(_o.Region.Id, _o.Region.Name) + " · " + Loc.Get("GPS_ZOOM") + " " + zoomTxt;
            UiKit.SetText(_status, flying ? place : "GPS ● " + ((int)hr).ToString("00") + ":" + ((int)((hr % 1f) * 60f)).ToString("00") + " · " + place);

            _fieldAcc += dt;
            if (_fieldAcc >= 0.25f)   // champs : 4 fois par seconde, pour que les chiffres ne clignotent pas
            {
                _fieldAcc = 0f;
                if (flying) FlyingFields(pg, pos);
                else HikingFields(w, pos);
            }
            WaypointStrip(flying, pos, heading);

            // Carte : orientée cap, centrée sur le joueur (un peu plus bas que le centre).
            _map.Frame(pos.X, pos.Z, Zooms[_zoom], true, heading, new Vector2(0f, -MapH * 0.15f));
            bool following = !flying && w.IsFollowing;
            Vector2? wp = _o.Target.IsSet ? new Vector2(_o.Target.X, _o.Target.Z) : (Vector2?)null;
            _map.Thermals = _o.ThermalMarksForMap();   // chantier 5 (P1)
            _map.Draw(pos.X, pos.Z, heading, _o.Region.Trails, following ? w.Route : null, following ? w.RouteIndex : 0,
                      _track, _o.Region.Pois, _visible, null, true, true, true, new Vector2(320f, MapH), _o.AllMapMarkers(), wp);
        }

        /// <summary>En vol (v17, lot 1) : le GPS donne la finesse air, la finesse sol et la vitesse sol. Le vent est au compas
        /// (fusionné), le vario, l'altitude et la hauteur sol sont au vario e-ink, le cap à la boussole : rien n'est affiché deux fois.</summary>
        void FlyingFields(Paraglider pg, SN.Vector3 pos)
        {
            // v29 : finesse « — » quand elle n'a pas de sens (vitesse trop faible, ascendance ou plat, valeur absurde).
            float glideGround = ChMickair.Sim.Waypoint.CurrentGlide(pg.GroundSpeed, pg.Vario);
            float glideAir = ChMickair.Sim.Waypoint.CurrentGlide(pg.Airspeed, pg.Vario);
            Field(0, "GPS_GLIDE_AIR", GlideText(glideAir));
            Field(1, "GPS_GLIDE_GROUND", GlideText(glideGround));
            Field(2, "GPS_GROUND", UiKit.Num(GameSettings.SpeedNumber(pg.GroundSpeed), 3) + " " + GameSettings.SpeedUnit);
        }

        /// <summary>À pied, avec un repère : altitude, vitesse, cap, puis distance, dénivelé et temps jusqu'au repère.
        /// (Sans repère, le GPS est masqué à pied : le guidage est dans le bandeau du haut.)</summary>
        void HikingFields(Walker w, SN.Vector3 pos)
        {
            Field(0, "GPS_ALT", UiKit.Num(Math.Round(w.Position.Y).ToString("0", CultureInfo.InvariantCulture), 4) + " m");
            // Vitesse affichée = vitesse de la navette en km/h réels (en véhicule, le temps est accéléré : voir PlayHud).
            Field(1, "GPS_SPEED", UiKit.Num(GameSettings.SpeedNumber(w.Speed, 1), 3) + " " + GameSettings.SpeedUnit);
            int deg = Mathf.RoundToInt(Mathf.Repeat(w.Heading * Mathf.Rad2Deg, 360f)) % 360;
            Field(2, "GPS_HEADING", UiKit.Num(deg.ToString("000", CultureInfo.InvariantCulture), 3) + "°");
            if (!_o.Target.IsSet) return;
            float horiz = ChMickair.Sim.Waypoint.Horizontal(pos.X, pos.Z, _o.Target.X, _o.Target.Z);
            float dh = TargetHeight() - pos.Y;
            Field(3, "GPS_DIST", UiKit.Km(horiz));
            Field(4, "GPS_UP", Signed(dh));
            float hours = TrailNetwork.HikingTimeHours(horiz, Mathf.Max(dh, 0f), Mathf.Max(-dh, 0f));
            // Hors sentier, le marcheur avance au facteur hors sentier (×0,75) : le temps annoncé est allongé d'autant (v20).
            if (!w.OnTrail) hours /= Walker.OffTrailFactorDefault;
            Field(5, "GPS_TIME", UiKit.Num(TrailNetwork.FormatDuration(hours), 3));
        }

        /// <summary>Bande du repère : flèche relative au cap, distance et dénivelé ; en vol, la finesse requise et l'état.</summary>
        void WaypointStrip(bool flying, SN.Vector3 pos, float headingRad)
        {
            var wp = _o.Target;
            if (!wp.IsSet)
            {
                _arrow.Begin();
                _arrow.End();
                UiKit.SetText(_wpLine1, "");
                UiKit.SetText(_wpLine2, Loc.Get("GPS_WP_HINT"));
                _wpLine2.color = HintColor;
                return;
            }
            float horiz = ChMickair.Sim.Waypoint.Horizontal(pos.X, pos.Z, wp.X, wp.Z);
            var pg = _o.Parapente;
            float alt = flying ? (float)pg.Altitude() : pos.Y;
            float dh = TargetHeight() - alt;   // > 0 : le repère est plus haut (à monter)
            float bearing = ChMickair.Sim.Waypoint.BearingDeg(wp.X - pos.X, wp.Z - pos.Z);
            float rel = ChMickair.Sim.Waypoint.RelativeDeg(bearing, headingRad * Mathf.Rad2Deg) * Mathf.Deg2Rad;

            // Flèche : pointe le repère (haut = droit devant).
            var c = new Vector2(34f, 19f);
            var d = new Vector2(Mathf.Sin(rel), Mathf.Cos(rel));
            var side = new Vector2(-d.y, d.x);
            _arrow.Begin();
            _arrow.Triangle(c + d * 12f, c - d * 7f + side * 7f, c - d * 7f - side * 7f, ChMickair.Game.World.WaypointBeacon.Tint);
            _arrow.End();

            UiKit.SetText(_wpLine1, Loc.Get("GPS_WAYPOINT") + "  ·  " + UiKit.Km(horiz) + "  ·  " + Signed(dh, true) + " m");
            if (!flying)
            {
                UiKit.SetText(_wpLine2, Loc.Get("GPS_WP_NEAR"));
                _wpLine2.color = HintColor;
                return;
            }
            // En vol : finesse requise (distance / hauteur à perdre) comparée à la finesse actuelle (vitesse sol / taux de chute).
            // v29 : « — » quand l'une des deux n'est pas lisible (moins de 10 m à perdre, vitesse sol nulle) : pas de verdict.
            float required = ChMickair.Sim.Waypoint.RequiredGlide(horiz, -dh);
            if (float.IsPositiveInfinity(required))
            {
                UiKit.SetText(_wpLine2, Loc.Get("GPS_WP_CLIMB"));
                _wpLine2.color = ClimbColor;
                return;
            }
            float requiredShown = ChMickair.Sim.Waypoint.RequiredGlideShown(horiz, -dh);
            float current = ChMickair.Sim.Waypoint.CurrentGlide(pg.GroundSpeed, pg.Vario);
            if (float.IsNaN(requiredShown) || float.IsNaN(current))
            {
                UiKit.SetText(_wpLine2, Loc.F("GPS_WP_GLIDE", "—", "—", "—"));
                _wpLine2.color = HintColor;
                return;
            }
            bool ok = ChMickair.Sim.Waypoint.Reachable(requiredShown, current);
            string now = float.IsInfinity(current) ? "—" : UiKit.Dec(current, 1);
            UiKit.SetText(_wpLine2, Loc.F("GPS_WP_GLIDE", UiKit.Dec(requiredShown, 1), now,
                                          Loc.Get(ok ? "GPS_WP_REACHABLE" : "GPS_WP_TOO_FAR")));
            _wpLine2.color = ok ? GoodColor : BadColor;
        }

        /// <summary>Une finesse au GPS (v29) : un nombre à une décimale, ou « — » si elle n'est pas lisible (NaN) ou infinie
        /// (planer sans fin en ascendance).</summary>
        static string GlideText(float glide) =>
            float.IsNaN(glide) || float.IsInfinity(glide) ? "—" : UiKit.Num(UiKit.Dec(glide, 1), 3);

        /// <summary>Altitude du repère (sol de la simulation).</summary>
        float TargetHeight() => _o.Region.Hf.HeightAt(_o.Target.X, _o.Target.Z);

        /// <summary>Dénivelé signé : « +40 m » (à monter) ou « −120 m » (à descendre) ; avec `withLabel`, « D+ 40 » / « D− 120 ».</summary>
        static string Signed(float dh, bool withLabel = false)
        {
            float r = Mathf.Round(Mathf.Abs(dh));
            if (withLabel) return (dh >= 0f ? Loc.Get("ELEV_UP") : Loc.Get("ELEV_DOWN")) + " " + r.ToString("0", CultureInfo.InvariantCulture);
            return (dh >= 0f ? "+" : "−") + r.ToString("0", CultureInfo.InvariantCulture) + " m";
        }

        void Field(int i, string labelKey, string value, Color? color = null, float size = 20f)
        {
            if (!_labels[i].gameObject.activeSelf) return;
            string lab = Loc.Get(labelKey);
            if (_lastLabel[i] != lab) { _lastLabel[i] = lab; _labels[i].text = lab; }
            var t = _values[i];
            if (_lastValue[i] != value) { _lastValue[i] = value; t.text = ChMickair.Sim.Hud.TabularDigits.Wrap(value); }   // chiffres tabulaires (charte)
            t.color = color ?? UiTheme.TextPrimary;
            t.fontSize = size;
        }
    }
}
