using System;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Mini-carte à pied (v22) : un carré de 210 px dans le coin haut droit du HUD (sous la ligne d'état), sous le même rendu que
// la carte et le GPS (RegionMapView) : sentiers, lieux, bâtiments, PNJ, décollages, atterrissages, arrêts de navette, gares de
// téléphérique, repère GPS. Orientée selon le regard du joueur (la caméra), ou nord en haut (réglage). Centrée sur le joueur.
// Visible à pied, et au sol avant le décollage (voile étalée, gonflage) ; masquée en vol, pendant un menu ou une fenêtre.
// Zoom : PageUp / PageDown (quatre échelles). Masquage : J et le réglage « Mini-carte à pied ». Rafraîchie 10 fois par seconde.
// v25 : à pied, coin haut droit ; au sol (vol non commencé), coin haut gauche : la colonne de droite porte le vario et la boussole.
namespace ChMickair.Game.Play
{
    public sealed class MiniMap
    {
        /// <summary>Côté du carré (px, à 100 % de la taille de référence 1600 × 900).</summary>
        public const float Size = 210f;
        /// <summary>Mètres par pixel : 3 (rues et sentiers), 6, 12 (la vallée), 24 (le massif).</summary>
        static readonly float[] Scales = { 3f, 6f, 12f, 24f };
        const float Interval = 0.1f;
        const float Top = -84f, Right = -18f;

        readonly ValleyBootstrap _o;
        readonly Func<Poi, bool> _visible;
        readonly RectTransform _frame;
        readonly RegionMapView _map;
        int _zoom = 1;
        float _acc = Interval;
        bool _shown;

        public MiniMap(Transform canvas, ValleyBootstrap owner, Func<Poi, bool> visible)
        {
            _o = owner;
            _visible = visible;
            _frame = UiKit.Panel(canvas, "MiniCarte", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(Right, Top),
                                 new Vector2(Size, Size), 0.85f).rectTransform;
            _map = new RegionMapView(_frame, owner.Region, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                                     new Vector2(Size, Size), true);
            _frame.gameObject.SetActive(false);
        }

        /// <summary>Visible (sans menu, fenêtre ou vol) : la carte est tenue à jour ; sinon elle est masquée et ne coûte rien.</summary>
        public bool Shown => _shown;

        /// <summary>Échelle courante (0 à 3).</summary>
        public int Zoom => _zoom;

        public void ZoomBy(int step) => _zoom = Mathf.Clamp(_zoom + step, 0, Scales.Length - 1);

        /// <summary>Cadre (contrôle des chevauchements, PlayHud).</summary>
        public RectTransform Frame => _frame;

        /// <summary>Place le carré (v25) : coin haut droit à pied (sous la pièce), coin haut gauche au sol, où la colonne de droite
        /// porte le vario et la boussole. Le message du haut et la pile des zones réservées s'adaptent à ce choix.</summary>
        public void Place(bool topLeft)
        {
            if (topLeft)
            {
                UiKit.Place(_frame, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(Size, Size));
                return;
            }
            UiKit.Place(_frame, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(Right, Top), new Vector2(Size, Size));
        }

        /// <summary>Une image. `show` : à pied, ou au sol avant le décollage, et aucun menu ouvert. `lookForward` : direction du
        /// regard (Unity), pour la rotation de la carte quand elle n'est pas en nord en haut.</summary>
        public void Tick(float dt, bool show, Vector3 lookForward)
        {
            bool on = show && GameSettings.MiniMapOn;
            if (on != _shown)
            {
                _shown = on;
                _frame.gameObject.SetActive(on);
                _acc = Interval;
            }
            if (!_shown) return;
            _acc += dt;
            if (_acc < Interval) return;
            _acc = 0f;
            var w = _o.Walker;
            SN.Vector3 pos = _o.PlayerPosition;
            // Cap du regard : Unity (x, z) → cap de la simulation (0 = nord, π/2 = est), comme Conv.Heading.
            float heading = Mathf.Atan2(lookForward.x, lookForward.z);
            bool north = GameSettings.MiniMapNorth;
            _map.Frame(pos.X, pos.Z, Scales[_zoom], !north, heading, Vector2.zero);
            Vector2? wp = _o.Target.IsSet ? new Vector2(_o.Target.X, _o.Target.Z) : (Vector2?)null;
            _map.Thermals = _o.ThermalMarksForMap();   // chantier 5 (P1)
            _map.Draw(pos.X, pos.Z, heading, _o.Region.Trails, w.IsFollowing ? w.Route : null, w.IsFollowing ? w.RouteIndex : 0,
                      null, _o.Region.Pois, _visible, null, false, false, true, new Vector2(Size, Size), _o.AllMapMarkers(), wp);
        }
    }
}
