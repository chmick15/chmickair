using System;
using System.Collections.Generic;
using System.Linq;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Plans de la bande-annonce (tools/bande_annonce.sh) : 60 images par seconde, caméras mobiles, un plan par idée.
namespace ChMickair.EditorTools
{
    public static partial class PromoCaptures
    {
        /// <summary>Milieu entre le pilote et sa voile (repère Unity) : en voltige, les deux tournent autour de ce point.</summary>
        static Vector3 Mid(float toWing = 0.5f)
        {
            var pg = _boot.Parapente;
            return Vector3.Lerp(Conv.ToUnity(pg.PilotWorldPosition()), Conv.ToUnity(pg.CanopyWorldPosition()), toWing);
        }

        /// <summary>Tremblé léger de caméra portée (degrés), régulier et reproductible.</summary>
        static Quaternion Hand(float t, float amp) => Quaternion.Euler(amp * (Mathf.PerlinNoise(t * 1.3f, 3f) - 0.5f), amp * (Mathf.PerlinNoise(7f, t * 1.1f) - 0.5f), amp * 0.6f * (Mathf.PerlinNoise(t * 0.9f, 11f) - 0.5f));

        /// <summary>Caméra qui tourne autour de `c` : azimut et élévation du point de vue, distance, roulis.</summary>
        static void Orbit(Vector3 c, float az, float el, float dist, float fov, float t = 0f, float shake = 0f, float roll = 0f, float minAgl = 1.5f)
        {
            Cam(c + Quaternion.Euler(-el, az, 0f) * Vector3.forward * dist, c, fov, minAgl);
            _cam.transform.rotation *= Hand(t, shake) * Quaternion.Euler(0f, 0f, roll);
            // Retour client du 24/12 : plus de tremblé ; les caméras tournent de 3° par seconde au plus en voltige.
        }

        static Vector3 _fix;

        /// <summary>Cache les grands cercles orange des décollages (repères de jeu) le temps d'un plan.</summary>
        static void HideRings()
        {
            foreach (var m in UnityEngine.Object.FindObjectsByType<MeshRenderer>()) if (m.name.StartsWith("Repere deco_", StringComparison.Ordinal)) m.enabled = false;
        }

        static void Trailer(List<Shot> list)
        {
            var r = _boot.Region;
            Vector3 U(string id) { var p = r.Poi(id); return new Vector3(p.X, p.Y, -p.Z); }
            Func<float, PlayInput> launch = t =>
            {
                var pg = _boot.Parapente;
                bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.9f;
                return new PlayInput { Move = new Vector2(0f, 1f), Flight = new FlightInput { MoveForward = 1f, BrakesBothKey = temper } };
            };
            void Add(string name, float pre, float dur, Action setup, Func<float, PlayInput> keys, Action<float> view, float speed = 1f, bool ui = false, Action<float> each = null, bool smooth = false)
                => list.Add(new Shot { Name = name, PreS = pre, DurS = dur, Setup = () => { EndRide(); NpcsHome(); GameSettings.SetThermalViz(0); GameSettings.SetViewMode(true, view == null ? 0 : 1); setup(); }, Keys = keys ?? (_ => default), View = view, Speed = speed, Ui = ui, Each = each, Smooth = smooth });

            // ---- ouverture : debout dans l'herbe du sommet, quelques mètres en retrait du bord ; caméra basse, les pieds se voient
            Add("t_sommet", 0.5f, 6f, () => { Wear(Gear("")); _boot.SetWeatherOverride("calm", 8f, 5); var d = r.Poi("deco_mont_venturi"); _boot.TeleportTo(d); var at = U("deco_mont_venturi"); Stand(at, at + Dir(d.HeadingDeg) * 100f); HideRings(); }, null,
                t => { var p = Target(); float h = r.Poi("deco_mont_venturi").HeadingDeg; Orbit(p + Vector3.up * 1.25f, h + 180f + 24f - 2.5f * t, 3f, 7f - 0.35f * t, 50f, 0f, 0f, 0f, 0.7f); });
            Add("t_gonfle", 0f, 5f, () => { Wear(Gear("")); _boot.SetWeatherOverride("calm", 8.5f, 5); _boot.PlaceForLesson(r.Poi("deco_mont_venturi"), WingStart.Spread); _fix = Target(); HideRings(); }, launch,
                t => { float h = r.Poi("deco_mont_venturi").HeadingDeg; Cam(_fix + Dir(h + 28f) * 7.5f + Vector3.up * 0.7f, Vector3.Lerp(Target() + Vector3.up * 1.2f, Mid(1f), 0.35f), 72f, 0.45f); });
            Add("t_course", 1.6f, 7f, () => { Wear(Gear("")); _boot.SetWeatherOverride("calm", 8.5f, 5); _boot.PlaceForLesson(r.Poi("deco_mont_venturi"), WingStart.Spread); HideRings(); }, launch,
                t => { float h = r.Poi("deco_mont_venturi").HeadingDeg; Cam(_p + Dir(h + 155f) * 5.2f + Vector3.up * 0.2f, _p + Vector3.up * 1.9f, 78f, 0.35f); });
            // La voile passe au ras de la caméra.
            Add("t_passage", 0f, 7f, () => { Wear(Gear("")); var c = U("mont_venturi"); var from = c + Dir(20f) * 58f; Air("calm", 8.6f, from.x, -from.z, 2806f + 10f, 200f); _fix = OnGround(c.x, c.z) + Dir(110f) * 1.5f + Vector3.up * 1.4f; }, null,
                t => { Cam(_fix, Mid(0.4f), 80f, 0.4f); });
            Add("t_hero", 5.2f, 6f, () => { Wear(Gear("")); Air("calm", 9f, -4300f, -8350f, 2700f, 240f); }, WingOver, t => Orbit(Mid(0.55f), 250f - 9f * t, 1f, 8.5f, 78f));

            // ---- la vallée
            Add("t_marche", 1.5f, 5f, () =>
                {
                    _boot.TeleportTo(r.Poi("pic_cumulus")); Wear(Gear("", PilotSex.Woman)); _boot.SetWeatherOverride("calm", 9f, 5);
                    var route = _boot.Trails.RouteToPoi(r.PoiPosition("deco_cumulus"), "pic_cumulus");
                    int i = route.Count * 6 / 10; Stand(Conv.ToUnity(route[i]), Conv.ToUnity(route[Mathf.Min(route.Count - 1, i + 2)]));
                }, t => new PlayInput { Move = new Vector2(0f, 1f), Run = true },
                t => { float h = _boot.Walker.Heading * Mathf.Rad2Deg; Orbit(Target() + Vector3.up * 1.1f, h + 168f - 6f * t, 3f, 3.4f, 72f, 0f, 0f, 0f, 0.35f); });
            Add("t_velo", 1.5f, 5f, () =>
                {
                    Wear(Gear("", PilotSex.Woman)); _boot.SetWeatherOverride("calm", 9f, 5); _boot.PlaceForLesson(r.Poi("deco_ecole"), WingStart.Packed); Run(0.7f);
                    Game.EnterSecretCode("bicicleta"); Run(0.5f);
                    for (int j = 0; j < 3 && !_boot.Walker.Riding; j++) { _boot.Frame(1f / 60f, new PlayInput { BikePressed = true }); Run(0.4f); }
                }, t => new PlayInput { Move = new Vector2(0f, 1f), Run = true },
                t => { float h = _boot.Walker.Heading * Mathf.Rad2Deg; Orbit(Target() + Vector3.up * 1f, h + 48f - 5f * t, 4f, 3.6f, 70f, 0f, 0f, 0f, 0.35f); });
            Add("t_siege", 0f, 4f, () =>
                {
                    var inv = Gear(""); inv.Add("cable_pass"); inv.Coins = 500; Wear(inv); _boot.SetWeatherOverride("calm", 9f, 5);
                    var l = _boot.Lifts.Lines.First(x => x.Spec.Id == ChairliftCatalog.VenturiId);
                    Stand(Conv.ToUnity(l.Bottom), Conv.ToUnity(l.Top)); _boot.Lifts.Board(l, true);
                    for (int k = 0; k < 60 * 300 && !_boot.Lifts.Riding; k++) _boot.Frame(1f / 60f, default);
                    Run(60f);
                }, null, t => { Game.VehicleView(out var c, out float h, out _); Orbit(c + Vector3.up * 1.6f, h + 38f + 4f * t, 1f, 7.5f, 62f); });
            Add("t_cable", 0f, 4f, () =>
                {
                    _boot.TeleportTo(r.Poi("saint_aile")); var inv = Gear(""); inv.Add("cable_pass"); Wear(inv); _boot.SetWeatherOverride("calm", 9f, 5);
                    var l = _boot.Lifts.Cable; Stand(Conv.ToUnity(l.BoardPoint(true)), Conv.ToUnity(l.Top)); _boot.Lifts.Board(l, true);
                    for (int k = 0; k < 60 * 300 && !_boot.Lifts.Riding; k++) _boot.Frame(1f / 60f, default);
                    for (int k = 0; k < 60 * 600 && _boot.Lifts.Progress < l.Length * 0.62f; k++) _boot.Frame(1f / 60f, default);
                }, null, t => { Game.VehicleView(out var c, out float h, out _); Orbit(c + Vector3.up * 0.8f, h - 40f + 4f * t, 8f, 10f, 62f); });
            Add("t_village", 0f, 5f, () => { _boot.TeleportTo(r.Poi("saint_aile")); Wear(Gear("")); Air("calm", 9f, 6500f - 150f, 920f + 10f, 653f + 42f, 90f); }, t => Fly(new FlightInput { SpeedbarKey = true }),
                t => Orbit(Mid(0.5f), 270f + 12f - 2.5f * t, 14f, 14f, 64f));

            // ---- boutique et vraies images du jeu, dans la langue de la vidéo
            foreach (var (lang, code) in new[] { ("fr", 0), ("es", 2) })
            {
                Add("t_boutique_" + lang, 0.6f, 4f, () =>
                    {
                        GameSettings.SetLanguage(code); _shopAt = -1;
                        _boot.TeleportTo(r.Poi("saint_aile"));
                        var inv = Gear(""); inv.Coins = 900; Wear(inv); _boot.SetWeatherOverride("calm", 10f, 5);
                        var n = Npc("vendeur"); Stand(n.position + n.forward * 2.4f, n.position);
                        Game.OpenShop(); SetPriv(Priv<ChMickair.Game.Shop.ShopWindow>(Game, "_shop"), "_inv", inv);
                    }, null, null, 1f, true, t =>
                    {
                        var shop = Priv<ChMickair.Game.Shop.ShopWindow>(Game, "_shop");
                        string[] show = { "chmick_acro", "piej_cross", "chmick_vortex", "chmick_pivot", "chmick_cometa", "nanard_soar", "chmick_acro", "piej_cross" };
                        int i = Mathf.Min(show.Length - 1, (int)(t / (28f / 60f)));
                        if (i == _shopAt) return;
                        _shopAt = i; shop.SelectSlot(ShopSlot.Wing);
                        shop.Select(ShopCatalog.WingId(show[i], "M", WingRange.Models.First(m => m.Key == show[i]).Colours[0].Key));
                    });
                Add("t_mission_" + lang, 2f, 7f, () =>
                    {
                        Game.CloseWindow(); GameSettings.SetLanguage(code);
                        Wear(Gear("piej_cross")); Run(0.3f);
                        var m = MissionCatalog.Find("precision_saint_aile"); _boot.Missions.StartMission(m); Run(0.5f);
                        var p = r.Poi("atterro_saint_aile"); float x = p.X, z = p.Z + 95f;
                        _boot.StartFlightAt(new SN.Vector3(x, r.GroundAt(x, z) + 17f, z), 0f);
                    }, null, t => { float h = _boot.Parapente.HeadingDeg; Orbit(Mid(0.5f), h + 180f - 16f + 2f * t, 10f, 13f, 64f); }, 1f, true);
            }
            Add("t_ecole", 0.2f, 6f, () =>
                {
                    Game.CloseWindow(); GameSettings.SetLanguage(0); Wear(Gear("")); _boot.SetWeatherOverride("calm", 9f, 5); _boot.PlaceForLesson(r.Poi("deco_ecole"), WingStart.Spread); HideRings();
                    float h = r.Poi("deco_ecole").HeadingDeg; var p = Target(); var at = p + Dir(h + 70f) * 3.2f; MoveNpc("moniteur", OnGround(at.x, at.z), p); _fix = p;
                }, launch, t => { float h = r.Poi("deco_ecole").HeadingDeg; Cam(_fix + Dir(h + 48f) * 8f + Vector3.up * 0.9f, Vector3.Lerp(_fix, Target(), 0.6f) + Vector3.up * 2f, 74f, 0.5f); });
            Add("t_thermique", 1f, 6f, () =>
                {
                    Wear(Gear("piej_cross", PilotSex.Woman)); _boot.TeleportTo(r.Poi("deco_cumulus")); _boot.SetWeatherOverride("cross_day", 13f, 5); Run(1f); GameSettings.SetThermalViz(2);
                    var at = _boot.Walker.Position;
                    var th = _boot.Weather.Thermals.Active.Where(m => m.EndAge <= 0f && m.Strength > 1.5f && m.Top - m.Bottom > 250f).OrderBy(m => SN.Vector2.Distance(new SN.Vector2(m.X, m.Z), new SN.Vector2(at.X, at.Z))).First();
                    float y = th.Bottom + (th.Top - th.Bottom) * 0.7f; var c = ThermalField.CenterAt(th, y);
                    _boot.StartFlightAt(new SN.Vector3(c.X - 35f, y, c.Y), 0f); _fix = new Vector3(c.X, y, -c.Y);
                }, Thermal, t => Orbit(Vector3.Lerp(Mid(0.5f), _fix, 0.15f), 200f + 5f * t, -8f, 17f, 66f));

            // Contrôles des défauts corrigés le 24/12 : hélicoptère, pieds du randonneur et du pilote sur une pente.
            Add("t_heli", 0.5f, 8f, () => { Wear(Gear("chmick_pivot", PilotSex.Woman)); Air("calm", 9f, -4950f, 7400f, 2900f, 200f); }, t => Heli(t + 0.5f), t => Orbit(Calm(), 30f + 2f * t, 12f, 13f, 50f), 1f, false, null, true);
            Add("t_pieds", 0.5f, 4f, () =>
                {
                    Wear(Gear("")); _boot.SetWeatherOverride("calm", 9f, 5); _boot.TeleportTo(r.Poi("pic_cumulus"));
                    var route = _boot.Trails.RouteToPoi(r.PoiPosition("deco_cumulus"), "pic_cumulus"); int i = route.Count * 6 / 10; Stand(Conv.ToUnity(route[i]), Conv.ToUnity(route[Mathf.Min(route.Count - 1, i + 2)]));
                }, t => t < 2f ? default : new PlayInput { Move = new Vector2(0f, 1f) },
                t => { float h = _boot.Walker.Heading * Mathf.Rad2Deg; Orbit(Target() + Vector3.up * 0.25f, h + (t % 1f < 0.5f ? 95f : 20f), 14f, 1.9f, 45f, 0f, 0f, 0f, 0.2f); });
            Add("t_piedspilote", 0f, 2f, () => { Wear(Gear("")); _boot.SetWeatherOverride("calm", 9f, 5); _boot.PlaceForLesson(r.Poi("deco_couloir_speedfly"), WingStart.Spread); HideRings(); }, launch,
                t => { float h = r.Poi("deco_couloir_speedfly").HeadingDeg; Orbit(Target() + Vector3.up * -0.7f, h + (t % 1f < 0.5f ? 95f : 20f), 14f, 1.9f, 45f, 0f, 0f, 0f, 0.2f); });
            // Contrôle des sensations de la vue pilote (lot 2) : thermique, puis approche et posé.
            Add("t_thermfpv", 1f, 12f, () =>
                {
                    Wear(Gear("piej_cross")); _boot.TeleportTo(r.Poi("deco_cumulus")); _boot.SetWeatherOverride("cross_day", 13f, 5); Run(1f);
                    var at = _boot.Walker.Position;
                    var th = _boot.Weather.Thermals.Active.Where(m => m.EndAge <= 0f && m.Strength > 1.5f && m.Top - m.Bottom > 250f).OrderBy(m => SN.Vector2.Distance(new SN.Vector2(m.X, m.Z), new SN.Vector2(at.X, at.Z))).First();
                    float y = th.Bottom + (th.Top - th.Bottom) * 0.7f; var c = ThermalField.CenterAt(th, y);
                    _boot.StartFlightAt(new SN.Vector3(c.X - 35f, y, c.Y), 0f);
                }, t => t < 6f ? default : Thermal(t), null);
            Add("t_posefpv", 0.5f, 22f, () =>
                {
                    Wear(Gear("")); var p = r.Poi("atterro_saint_aile"); float x = p.X, z = p.Z + 95f;
                    _boot.StartFlightAt(new SN.Vector3(x, r.GroundAt(x, z) + 14f, z), 0f);
                }, t => _boot.Parapente.HeightAboveGround() < 1.3f ? Fly(new FlightInput { BrakesBothKey = true, BrakeFullKey = true }) : default, null);

            // ---- montée : speedfly au ras de la pente
            float couloir = r.Poi("deco_couloir_speedfly").HeadingDeg;
            void Speed(string name, float agl, Action<float> view, float dur) => Add(name, 0.8f, dur, () =>
                {
                    Wear(Gear("chmick_cometa")); var d = r.Poi("deco_couloir_speedfly"); float a = couloir * Mathf.Deg2Rad, x = d.X + Mathf.Sin(a) * 120f, z = d.Z - Mathf.Cos(a) * 120f;
                    Air("calm", 9f, x, z, r.GroundAt(x, z) + agl, couloir);
                }, t => Fly(new FlightInput { SpeedbarKey = true }), view);
            Speed("t_speed", 14f, t => Orbit(Mid(0.35f), couloir + 180f - 22f + 3f * t, 8f, 11f, 66f), 7f);
            Speed("t_speedfpv", 14f, null, 7f);
            Speed("t_speedface", 14f, t => Orbit(Mid(0.4f), couloir + 30f - 3f * t, 2f, 13f, 56f), 7f);

            // ---- voltige : au-dessus des crêtes de la Dent de la Brise ; caméra au nord-est, les sommets derrière
            void Acro(string name, string wing, PilotSex sex, float heading, float pre, float dur, Func<float, PlayInput> keys, Action<float> view, float speed, float y = 2850f, float hour = 9f, bool smooth = true)
                => Add(name, pre, dur, () => { Wear(Gear(wing, sex)); Air("calm", hour, -4950f, 7400f, y, heading); }, keys, view, speed, false, null, smooth && view != null);
            Acro("t_wingover", "", PilotSex.Man, 200f, 6.4f, 7f, WingOver, t => Orbit(Calm(), 24f - 2f * t, 3f, 15.5f, 46f), 0.8f);
            Acro("t_wingover2", "chmick_pivot", PilotSex.Woman, 20f, 6.4f, 7f, WingOver, t => Orbit(Calm(), 10f + 2f * t, 8f, 15.5f, 46f), 0.8f);
            Acro("t_spirale", "chmick_vortex", PilotSex.Woman, 200f, 6f, 6f, Spiral, t => Orbit(Calm(), 0f + 3f * t, 22f, 17f, 46f), 0.8f);
            Acro("t_spirale2", "chmick_acro", PilotSex.Man, 200f, 7f, 5f, Spiral, t => Orbit(Mid(), 30f - 12f * t, 50f, 10f, 62f, t), 1f);
            Acro("t_sat", "chmick_acro", PilotSex.Man, 200f, 5.6f, 7f, Sat(6f), t => Orbit(Calm(), 20f + 2f * t, 6f, 17f, 46f), 0.7f);
            Acro("t_sat2", "chmick_acro", PilotSex.Man, 130f, 5.6f, 5.5f, Sat(4f), t => Orbit(Mid(), 40f + 6f * t, 10f, 10.5f, 60f, t), 0.85f);
            Acro("t_loop", "chmick_vortex", PilotSex.Woman, 130f, 5.6f, 8f, Loop(), t => Orbit(Calm(), 40f - 2f * t, 3f, 17f, 48f), 0.6f);
            Acro("t_loop2", "chmick_acro", PilotSex.Man, 170f, 5.6f, 8f, Loop(), t => Orbit(Calm(), 25f + 2f * t, -2f, 17f, 48f), 0.6f);
            Acro("t_loopfpv", "chmick_vortex", PilotSex.Woman, 200f, 5.6f, 8f, Loop(), null, 0.6f);
            Acro("t_infinity", "chmick_acro", PilotSex.Man, 200f, 5.8f, 9f, Sat(9f), t => Orbit(Calm(), 15f + 2f * t, 5f, 17f, 46f), 0.7f);
            Acro("t_infinity2", "chmick_pivot", PilotSex.Woman, 130f, 5.8f, 8f, Sat(9f), t => Orbit(Mid(), 30f + 5f * t, 12f, 10.5f, 62f, t), 0.9f);
            Acro("t_infinityfpv", "chmick_acro", PilotSex.Man, 200f, 5.8f, 7f, Sat(9f), null, 0.9f);

            // ---- multijoueur : six pilotes, chaque voile calculée à chaque image
            void Multi(string name, string discipline, float wait, float dur, Func<float, PlayInput> keys, Action<float> view, bool ui = false, int lang = 0) => Add(name, 0f, dur, () =>
                {
                    if (_boot.Online.Active) _boot.Online.Leave();
                    GameSettings.SetLanguage(lang);
                    ChMickair.Game.Competition.CompetitorViews.FullRate = true;
                    _boot.TeleportTo(r.Poi("saint_aile"));
                    Wear(Gear(""));
                    _boot.Online.CreateLocalRoom("Ch'Mick", new NetSessionConfig { Discipline = discipline, DurationS = 300, Rounds = 1, Laps = 1, AiCount = 0 }, 5);
                    var pump = Priv<Action<double>>(_boot.Online, "_pump");
                    var session = (FakeLocalSession)pump.Target.GetType().GetFields().First(f => f.FieldType == typeof(FakeLocalSession)).GetValue(pump.Target);
                    var names = Priv<string[]>(session, "_ghostNames"); var wings = Priv<string[]>(session, "_ghostWings");
                    var who = new[] { ("Camila", "chmick_vortex"), ("Lucas", "chmick_acro"), ("Inés", "chmick_pivot"), ("Nico", "piej_cross"), ("Léa", "nanard_soar") };
                    for (int i = 0; i < 5; i++) { names[i] = who[i].Item1; wings[i] = who[i].Item2; }
                    Run(4f);
                    Debug.Log("[Ch'Mickair] promo multi : lancement " + _boot.Online.Client.Launch());
                    Run(wait);
                    Debug.Log("[Ch'Mickair] promo multi : " + string.Join(" | ", _boot.Online.Client.Round.Pilots.Select(p => p.Entry.Name + " " + p.Entry.WingModel + " " + p.Glider?.CurrentState + " " + (p.Glider == null ? "" : Conv.ToUnity(p.Glider.PilotWorldPosition()).ToString("0")))));
                }, keys, t =>
                {
                    view(t);
                    if (Arg("-promoTrace") != null) foreach (var p in _boot.Online.Client.Round.Pilots) if (p.Glider != null) { var q = Conv.ToUnity(p.Glider.PilotWorldPosition()); Debug.Log($"[Ch'Mickair] promo piste {p.Entry.Name} {q.x:0.000} {q.y:0.000} {q.z:0.000}"); }
                    // Les pseudos se tournent vers la caméra du jeu : ici, vers celle du tournage (sinon ils se lisent à l'envers).
                    foreach (var l in UnityEngine.Object.FindObjectsByType<TMPro.TextMeshPro>()) if (l.name.StartsWith("Pseudo ", StringComparison.Ordinal)) l.transform.rotation = _cam.transform.rotation;
                }, 1f, ui);
            // Les six voiles se présentent de front : longue focale dans l'axe de la ligne, la paroi du Cumulus derrière.
            Func<float, PlayInput> trim = t => default;
            Multi("t_multi", "altitude", 5.5f, 6f, trim, t => { var c = Pack() + Vector3.up * 3f; Orbit(c, 150f - 3f * t, 2f, 78f, 40f); });
            Multi("t_multi2", "altitude", 5.5f, 6f, trim, t => { var c = Pack() + Vector3.up * 3f; Orbit(c, 186f + 2f * t, 5f, 120f, 21f); });
            Multi("t_multi3", "altitude", 5.5f, 6f, trim, t => { float h = _boot.Parapente.HeadingDeg; Orbit(Vector3.Lerp(Mid(0.5f), Pack(), 0.55f), h - 38f - 1.5f * t, 4f, 24f, 72f); });
            Multi("t_multi4", "speedfly", 5.5f, 7f, t => Fly(new FlightInput { SpeedbarKey = true }), t => { var c = Pack() + Vector3.up * 3f; float h = _boot.Parapente.HeadingDeg; Orbit(c, h + 28f, 6f, 60f, 46f); });
            Multi("t_multi5", "altitude", 12.6f, 4f, trim, t => { var to = Pack() - Mid(0.5f); float az = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; Orbit(Vector3.Lerp(Mid(0.5f), Pack(), 0.5f), az + 180f - 24f + 2f * t, 3f, 19f, 64f); });
            foreach (var (lang, code) in new[] { ("fr", 0), ("es", 2) })
                Multi("t_multihud_" + lang, "altitude", 11f, 4f, trim, t => { var to = Pack() - Mid(0.5f); float az = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; Orbit(Mid(0.5f) + Dir(az + 90f) * 2.5f, az + 180f + 12f - 3f * t, 6f, 12.5f, 72f); }, true, code);

            // ---- fin : seul, dans le soir
            Add("t_soir", 4f, 11f, () => { if (_boot.Online.Active) _boot.Online.Leave(); GameSettings.SetLanguage(0); Wear(Gear("")); Air("calm", 18.9f, -4950f, 7400f, 2620f, 250f); }, null, t => Orbit(Mid(0.6f), 48f + 2f * t, 3f, 11f + 1.6f * t, 64f));
        }

        /// <summary>Centre des pilotes de la manche en ligne.</summary>
        static Vector3 Pack()
        {
            var c = Vector3.zero; int n = 0;
            foreach (var p in _boot.Online.Client.Round.Pilots) if (p.Glider != null) { c += Conv.ToUnity(p.Glider.PilotWorldPosition()); n++; }
            return n == 0 ? Target() : c / n;
        }
    }
}
