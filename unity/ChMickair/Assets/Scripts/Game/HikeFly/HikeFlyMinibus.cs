using System;
using System.Collections.Generic;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using SN = System.Numerics;

// Le minibus de la navette des pilotes (remplace le randonneur pendant le trajet). Construit en code (aucun asset) :
// caisse arrondie (vitres teintées ouvertes sur un intérieur sombre, sièges, chauffeur), bandes bleue et jaune
// « NAVETTE », phares, feux, rétroviseurs, essuie-glaces, plaque, galerie avec sacs de parapente, quatre roues.
//
// Suspension : la caisse suit le plan des quatre contacts des roues (hauteur moyenne, tangage et roulis, lissés).
// Chaque roue est liée à sa caisse par un moyeu dont le débattement est limité à ±15 cm (MinibusBody.Travel) :
// la roue reste toujours attachée à la caisse, et n'est jamais relevée hors de la caisse. Le minibus ralentit
// (simulation, MinibusBody.RoughnessFactor) quand le relief ne peut pas être suivi. Repère : l'avant est +z.
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlyMinibus
    {
        // Gabarit (m). Origine = niveau du sol nominal sous les essieux ; +x droite, +y haut, +z avant.
        const float Half = 2.42f;                       // demi-longueur de la caisse
        const float Hw = 0.95f;                         // demi-largeur de la caisse
        const float Bottom = 0.55f, Roof = 2.50f;       // dessous et toit de la caisse
        const float WheelR = MinibusBody.WheelR, WheelW = 0.26f;     // roue
        const float AxleX = 0.82f, AxleZ = 1.55f;       // voie (±0,82) et empattement (±1,55)
        const float Track = 2f * AxleX, Wheelbase = 2f * AxleZ;
        const float WinY0 = 1.25f, WinY1 = 1.95f, WinZ0 = -1.9f, WinZ1 = 1.5f;   // vitres latérales
        const float BlueY0 = 0.9f, BlueY1 = 1.05f, BandY0 = 2.02f, BandY1 = 2.24f; // bandes peintes
        const float CabY = 1.525f;                      // centre vertical de la caisse (approché)
        const int Seg = 64;                             // points de chaque section (espacés régulièrement sur le pourtour)
        const float TauYaw = 0.3f, TauAttitude = 0.2f, TauHeight = 0.12f;   // s : lissage (cap, inclinaison, hauteur)
        const float Travel = MinibusBody.Travel;        // m : débattement de suspension (±15 cm)

        // Profil de la caisse : (z, demi-largeur, bas, haut), interpolé linéairement, pas de 0,1 m.
        static readonly float[,] Profile =
        {
            { -2.40f, 0.80f, 0.68f, 2.30f },
            { -2.30f, 0.92f, 0.58f, 2.44f },
            { -2.20f, Hw,    Bottom, Roof },
            {  1.90f, Hw,    Bottom, Roof },
            {  2.10f, 0.93f, 0.56f, 2.32f },
            {  2.30f, 0.84f, 0.62f, 1.98f },
            {  2.40f, 0.66f, 0.74f, 1.62f },
        };

        static readonly float[] WheelX = { -AxleX, AxleX, -AxleX, AxleX };    // avant gauche, avant droite, arrière gauche, arrière droite
        static readonly float[] WheelZ = { AxleZ, AxleZ, -AxleZ, -AxleZ };

        readonly Transform _root;
        readonly Func<float, float, float> _ground;   // relief (monde Unity, x et z)
        readonly Transform[] _wheels = new Transform[4];
        readonly bool _magic;                         // v30 : bus magique (violet et or, bande « MAGIQUE »)
        Transform _door;                              // v33 : porte avant droite, pivotant sur son charnière
        bool _ready;
        float _yaw, _pitch, _roll, _height, _spin;

        /// <param name="ground">Hauteur du relief au point (x, z) du monde Unity.</param>
        /// <param name="magic">v30 : coloris du bus magique (code « bus_magique ») au lieu de la navette des pilotes.</param>
        public HikeFlyMinibus(Func<float, float, float> ground, bool magic = false)
        {
            _ground = ground;
            _magic = magic;
            _root = new GameObject(magic ? "BusMagique" : "Minibus").transform;
            BuildBody();
            BuildWheels();
            _root.gameObject.SetActive(false);
        }

        /// <summary>v33 : ouverture de la porte avant droite (0 fermée, 1 ouverte, au quai).</summary>
        public float DoorOpen { get; set; }

        /// <summary>Place le minibus sur le relief (position interpolée entre deux pas) et fait rouler les roues à `speed` m/s.
        /// Caché hors trajet.</summary>
        public void Render(bool visible, SN.Vector3 prev, SN.Vector3 cur, float heading, float alpha, float speed, float dt)
        {
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
            if (!visible)
            {
                _ready = false;
                return;
            }
            var c = Conv.ToUnity(SN.Vector3.Lerp(prev, cur, alpha));
            float yawTarget = Conv.Heading(heading).eulerAngles.y;
            bool first = !_ready;
            _ready = true;
            if (first) _yaw = yawTarget;
            else _yaw = Mathf.LerpAngle(_yaw, yawTarget, 1f - Mathf.Exp(-Mathf.Max(dt, 0f) / TauYaw));

            // Le relief sous chaque roue (cap lissé, centre interpolé).
            var yawQ = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 fwd = yawQ * Vector3.forward, right = yawQ * Vector3.right;
            var g = new float[4];
            for (int i = 0; i < 4; i++)
            {
                var p = c + fwd * WheelZ[i] + right * WheelX[i];
                g[i] = _ground(p.x, p.z);
            }
            float pitchT = Mathf.Atan2((g[0] + g[1]) * 0.5f - (g[2] + g[3]) * 0.5f, Wheelbase) * Mathf.Rad2Deg;
            float rollT = Mathf.Atan2((g[1] + g[3]) * 0.5f - (g[0] + g[2]) * 0.5f, Track) * Mathf.Rad2Deg;
            float heightT = (g[0] + g[1] + g[2] + g[3]) * 0.25f;
            if (first)
            {
                _pitch = pitchT;
                _roll = rollT;
                _height = heightT;
            }
            else
            {
                float kA = 1f - Mathf.Exp(-Mathf.Max(dt, 0f) / TauAttitude);
                float kH = 1f - Mathf.Exp(-Mathf.Max(dt, 0f) / TauHeight);
                _pitch = Mathf.Lerp(_pitch, pitchT, kA);
                _roll = Mathf.Lerp(_roll, rollT, kA);
                _height = Mathf.Lerp(_height, heightT, kH);
            }

            if (_door != null) _door.localRotation = Quaternion.Euler(0f, -75f * Mathf.Clamp01(DoorOpen), 0f);
            var q = Quaternion.Euler(0f, _yaw, 0f) * Quaternion.Euler(-_pitch, 0f, _roll);
            var o = new Vector3(c.x, _height, c.z);
            _root.SetPositionAndRotation(o, q);

            // Chaque roue : moyeu posé sur le relief, rayon compris ; la suspension prend l'écart. Le moyeu n'est pas
            // exactement là où on a lu le relief (tangage, hauteur) : on relit le sol à sa position réelle, en itérant.
            var m = Matrix4x4.Rotate(q);
            var yh = new float[4];
            // Débattement limité : le moyeu reste dans ±Travel de sa position de repos (roue sous la caisse).
            for (int i = 0; i < 4; i++) yh[i] = Limit(HubHeight(g[i], o.y, m, WheelX[i], WheelZ[i]));
            for (int it = 0; it < 5; it++)
                for (int i = 0; i < 4; i++)
                {
                    var hub = o + q * new Vector3(WheelX[i], yh[i], WheelZ[i]);
                    yh[i] = Limit(HubHeight(_ground(hub.x, hub.z), o.y, m, WheelX[i], WheelZ[i]));
                }
            float spin = Mathf.Repeat(_spin + speed * dt / WheelR, Mathf.PI * 2f);
            _spin = spin;
            for (int i = 0; i < 4; i++)
            {
                _wheels[i].localPosition = new Vector3(WheelX[i], yh[i], WheelZ[i]);
                _wheels[i].localRotation = Quaternion.Euler(spin * Mathf.Rad2Deg, 0f, 0f);
            }
        }

        /// <summary>Moyeu dans le débattement de la suspension (autour de la position de repos : roue contre la caisse).</summary>
        static float Limit(float hub) => Mathf.Clamp(hub, WheelR - Travel, WheelR + Travel);

        /// <summary>Hauteur locale du moyeu (x, z) pour qu'il touche le sol `ground` : rayon de roue compris.</summary>
        static float HubHeight(float ground, float originY, Matrix4x4 m, float x, float z) =>
            (ground + WheelR - originY - m[1, 0] * x - m[1, 2] * z) / m[1, 1];

        // ------------------------------------------------------------------
        // Carrosserie
        // ------------------------------------------------------------------

        void BuildBody()
        {
            var parts = new Dictionary<string, MeshKit>();
            MeshKit K(string key)
            {
                if (!parts.TryGetValue(key, out var k)) parts[key] = k = new MeshKit();
                return k;
            }

            // Caisse : une seule maille, trois sous-maillages (blanc, bande bleue, bande jaune « NAVETTE »).
            Add(BuildShell().ToMesh(), new[] { Mat("body", _magic), Mat("blue", _magic), Mat("band", _magic) }, "Caisse");

            // Vitres teintées (transparentes) : côtés, pare-brise, lunette arrière.
            var glass = K("glass");
            foreach (float sx in new[] { -1f, 1f })
                Quad(glass, new Vector3(sx * 0.92f, WinY0, WinZ0), new Vector3(sx * 0.92f, WinY0, WinZ1),
                     new Vector3(sx * 0.92f, WinY1, WinZ1), new Vector3(sx * 0.92f, WinY1, WinZ0), new Vector3(sx, 0f, 0f));
            Quad(glass, new Vector3(-0.62f, 2.29f, 2.13f), new Vector3(0.62f, 2.29f, 2.13f),
                 new Vector3(0.62f, 1.78f, 2.37f), new Vector3(-0.62f, 1.78f, 2.37f), new Vector3(0f, 0.37f, 0.93f));
            Quad(glass, new Vector3(-0.5f, 1.35f, -2.41f), new Vector3(0.5f, 1.35f, -2.41f),
                 new Vector3(0.5f, 2.0f, -2.41f), new Vector3(-0.5f, 2.0f, -2.41f), new Vector3(0f, 0f, -1f));

            // Intérieur sombre (visible par les vitres) et sièges.
            var inside = K("inside");
            // Sol, toit et cloisons seulement : sans parois latérales, les sièges se voient par les deux côtés.
            inside.Box(new Vector3(0f, 0.6f, -0.1f), new Vector3(0.8f, 0.03f, 2.05f), Quaternion.identity);
            inside.Box(new Vector3(0f, 2.2f, -0.1f), new Vector3(0.8f, 0.03f, 2.05f), Quaternion.identity);
            inside.Box(new Vector3(0f, 1.4f, -2.1f), new Vector3(0.8f, 0.8f, 0.03f), Quaternion.identity);
            inside.Box(new Vector3(0f, 1.4f, 1.95f), new Vector3(0.8f, 0.8f, 0.03f), Quaternion.identity);
            var seat = K("seat");
            foreach (float sx in new[] { -0.5f, 0.5f })
                foreach (float z in new[] { -1.5f, -0.5f, 0.5f })
                {
                    seat.Box(new Vector3(sx, 0.98f, z), new Vector3(0.22f, 0.07f, 0.28f), Quaternion.identity);
                    seat.Box(new Vector3(sx, 1.3f, z - 0.25f), new Vector3(0.22f, 0.3f, 0.05f), Quaternion.identity);
                }
            // Chauffeur, place avant gauche (visible par la vitre latérale).
            seat.Box(new Vector3(-0.5f, 0.98f, 1.2f), new Vector3(0.22f, 0.07f, 0.28f), Quaternion.identity);
            seat.Box(new Vector3(-0.5f, 1.3f, 0.95f), new Vector3(0.22f, 0.3f, 0.05f), Quaternion.identity);
            K("shirt").RoundBox(new Vector3(-0.5f, 1.42f, 1.12f), new Vector3(0.19f, 0.28f, 0.13f), Quaternion.identity);
            K("skin").Sphere(new Vector3(-0.5f, 1.9f, 1.12f), 0.13f, 16, 10);
            K("cap").Box(new Vector3(-0.5f, 2.03f, 1.12f), new Vector3(0.14f, 0.035f, 0.14f), Quaternion.identity);

            // Carrosserie : parties opaques (bas, bandes, toit), phares, feux, rétroviseurs, essuie-glaces, plaques, pare-chocs.
            var trim = K("trim");
            foreach (float sx in new[] { -1f, 1f })
            {
                trim.Box(new Vector3(sx * 1.02f, 1.95f, 1.75f), new Vector3(0.08f, 0.03f, 0.03f), Quaternion.identity);
                trim.Box(new Vector3(sx * 1.13f, 2.0f, 1.75f), new Vector3(0.05f, 0.12f, 0.04f), Quaternion.identity);
                trim.Box(new Vector3(sx * 0.72f, 2.56f, -0.5f), new Vector3(0.04f, 0.03f, 2.0f), Quaternion.identity);   // galerie
            }
            trim.Box(new Vector3(-0.25f, 1.85f, 2.2f), new Vector3(0.02f, 0.2f, 0.01f), Quaternion.Euler(120f, 0f, 0f));  // essuie-glaces
            trim.Box(new Vector3(0.1f, 1.85f, 2.2f), new Vector3(0.02f, 0.2f, 0.01f), Quaternion.Euler(120f, 0f, 0f));
            trim.Box(new Vector3(0f, 0.6f, 2.47f), new Vector3(0.7f, 0.06f, 0.05f), Quaternion.identity);
            trim.Box(new Vector3(0f, 0.62f, -2.46f), new Vector3(0.75f, 0.06f, 0.05f), Quaternion.identity);
            K("light").Box(new Vector3(-0.6f, 0.95f, 2.34f), new Vector3(0.15f, 0.07f, 0.04f), Quaternion.identity);
            K("light").Box(new Vector3(0.6f, 0.95f, 2.34f), new Vector3(0.15f, 0.07f, 0.04f), Quaternion.identity);
            K("tail").Box(new Vector3(-0.75f, 1.55f, -2.36f), new Vector3(0.12f, 0.14f, 0.04f), Quaternion.identity);
            K("tail").Box(new Vector3(0.75f, 1.55f, -2.36f), new Vector3(0.12f, 0.14f, 0.04f), Quaternion.identity);
            K("plate").Box(new Vector3(0f, 0.92f, 2.44f), new Vector3(0.22f, 0.08f, 0.01f), Quaternion.identity);
            K("plate").Box(new Vector3(0f, 0.92f, -2.44f), new Vector3(0.22f, 0.08f, 0.01f), Quaternion.identity);

            // Enseigne orange sur le toit, sacs de parapente sur la galerie.
            K("sign").Box(new Vector3(0f, 2.6f, 1.85f), new Vector3(0.45f, 0.07f, 0.1f), Quaternion.identity);
            K("bag_orange").RoundBox(new Vector3(-0.45f, 2.78f, -1.1f), new Vector3(0.3f, 0.2f, 0.6f), Quaternion.identity);
            K("bag_green").RoundBox(new Vector3(0.42f, 2.76f, -0.1f), new Vector3(0.3f, 0.2f, 0.7f), Quaternion.identity);
            K("bag_red").RoundBox(new Vector3(-0.4f, 2.74f, 0.9f), new Vector3(0.3f, 0.18f, 0.5f), Quaternion.identity);
            K("bag_dark").RoundBox(new Vector3(0.4f, 2.8f, -1.85f), new Vector3(0.28f, 0.22f, 0.4f), Quaternion.identity);

            foreach (var kv in parts)
                Add(kv.Value.ToMesh(), new[] { Mat(kv.Key, _magic) }, kv.Key);

            // Porte avant droite (V33-BUS) : panneau sur charnière à l'avant (z = 1,75), qui pivote vers l'extérieur à l'arrêt.
            // Le panneau suit la courbure de la caisse (ShellHalfWidth) : il ne flotte ni ne traverse, et reste sous le toit.
            // Ancien code : MeshKit.Box prend des demi-dimensions, la porte était donc deux fois trop grande (3,6 m de haut,
            // au-dessus du toit). Vitre dans le haut de la porte.
            var tole = new MeshKit();
            var vitre = new MeshKit();
            for (int i = 0; i < DoorCols; i++)
                for (int j = 0; j < DoorRows; j++)
                {
                    float z0 = DoorRearZ + i * DoorStep, z1 = z0 + DoorStep;
                    float y0 = DoorLoY + j * DoorStep, y1 = y0 + DoorStep;
                    bool inWindow = i >= 1 && i <= DoorCols - 3 && j >= 7 && j <= 12;   // vitre : z 1,05 à 1,65, y 1,32 à 1,92
                    var k = inWindow ? vitre : tole;
                    float lift = inWindow ? DoorLift * 1.5f : DoorLift;
                    Quad(k, DoorPoint(z0, y0, lift), DoorPoint(z1, y0, lift), DoorPoint(z1, y1, lift), DoorPoint(z0, y1, lift), Vector3.right);
                }
            var doorGo = new GameObject("PorteAvant");
            doorGo.transform.SetParent(_root, false);
            doorGo.transform.localPosition = new Vector3(DoorPivotX, 0f, DoorPivotZ);
            AddTo(doorGo.transform, tole.ToMesh(), Mat("door", _magic));
            AddTo(doorGo.transform, vitre.ToMesh(), Mat("glass", _magic));
            _door = doorGo.transform;
        }

        // Porte (V33-BUS) : charnière à l'avant de la porte (x = droite de la caisse, z = 1,75), panneau de z 0,95 à 1,75,
        // de y 0,62 à 2,32 ; 8 × 17 cases, vitre sur 5 × 6 cases.
        const float DoorPivotX = 0.975f, DoorPivotZ = 1.75f, DoorRearZ = 0.95f, DoorLoY = 0.62f, DoorStep = 0.1f, DoorLift = 0.012f;
        const int DoorCols = 8, DoorRows = 17;

        /// <summary>Demi-largeur de la caisse à la hauteur `y` et à l'avant `z` (la super-ellipse de BuildShell, exposant 6).</summary>
        static float ShellHalfWidth(float z, float y)
        {
            ProfileAt(z, out float hw, out float yb, out float yt);
            float hh = (yt - yb) * 0.5f, cy = (yb + yt) * 0.5f;
            float t = Mathf.Abs(y - cy) / hh;
            return t >= 1f ? 0f : hw * Mathf.Pow(1f - Mathf.Pow(t, 6f), 1f / 6f);
        }

        /// <summary>Point de la porte (z, y) sur la face extérieure de la caisse, décalé de `lift` ; coordonnées locales au pivot.</summary>
        static Vector3 DoorPoint(float z, float y, float lift)
            => new Vector3(ShellHalfWidth(z, y) + lift - DoorPivotX, y, z - DoorPivotZ);

        /// <summary>Caisse arrondie (super-ellipses le long de z, exposant 6) : fenêtres latérales laissées ouvertes
        /// (la vitre et l'intérieur sombre se voient), bandes peintes en sous-maillages.</summary>
        static MeshKit BuildShell()
        {
            var stations = new List<(float z, float hw, float yb, float yt)>();
            for (int k = 0; k <= 48; k++)
            {
                float z = (k - 24) / 10f;
                ProfileAt(z, out float hw, out float yb, out float yt);
                stations.Add((z, hw, yb, yt));
            }
            int nz = stations.Count;
            var m = new MeshKit(3);
            var idx = new int[nz, Seg];
            for (int i = 0; i < nz; i++)
            {
                var (z, hw, yb, yt) = stations[i];
                var ring = Ring(hw, (yt - yb) * 0.5f, (yb + yt) * 0.5f);
                for (int s = 0; s < Seg; s++)
                {
                    var p = new Vector3(ring[s].x, ring[s].y, z);
                    idx[i, s] = m.Add(p, TextUv(p));
                }
            }
            var rear = m.Add(new Vector3(0f, (stations[0].yb + stations[0].yt) * 0.5f, stations[0].z), Vector2.zero);
            var front = m.Add(new Vector3(0f, (stations[nz - 1].yb + stations[nz - 1].yt) * 0.5f, stations[nz - 1].z), Vector2.zero);
            m.Sub = 0;
            for (int s = 0; s < Seg; s++)
            {
                Oriented(m, rear, idx[0, s], idx[0, (s + 1) % Seg], new Vector3(0f, 0f, -1f));
                Oriented(m, front, idx[nz - 1, s], idx[nz - 1, (s + 1) % Seg], new Vector3(0f, 0f, 1f));
            }
            for (int i = 0; i < nz - 1; i++)
                for (int s = 0; s < Seg; s++)
                {
                    float zc = (stations[i].z + stations[i + 1].z) * 0.5f;
                    int a = idx[i, s], b = idx[i, (s + 1) % Seg], c = idx[i + 1, (s + 1) % Seg], d = idx[i + 1, s];
                    var ctr = (m.V[a] + m.V[b] + m.V[c] + m.V[d]) * 0.25f;
                    // Fenêtre latérale : ouverture (aucune face), la vitre et l'intérieur la remplacent.
                    if (Mathf.Abs(ctr.x) > 0.76f && ctr.y > WinY0 && ctr.y < WinY1 && zc > WinZ0 && zc < WinZ1) continue;
                    m.Sub = ctr.y > BlueY0 && ctr.y < BlueY1 ? 1 : ctr.y > BandY0 && ctr.y < BandY1 ? 2 : 0;
                    var hint = new Vector3(ctr.x, ctr.y - CabY, 0.5f * zc);
                    Oriented(m, a, b, c, hint);
                    Oriented(m, a, c, d, hint);
                }
            return m;
        }

        /// <summary>Section de la caisse (super-ellipse d'exposant 6), points espacés régulièrement sur le pourtour :
        /// les côtés plats restent échantillonnés finement (les bandes peintes y tiennent).</summary>
        static Vector2[] Ring(float hw, float hh, float cy)
        {
            const int fine = 2048;
            var pts = new Vector2[fine + 1];
            var len = new float[fine + 1];
            for (int j = 0; j <= fine; j++)
            {
                float t = j * Mathf.PI * 2f / fine;
                pts[j] = new Vector2(hw * Pow(Mathf.Cos(t), 1f / 3f), cy + hh * Pow(Mathf.Sin(t), 1f / 3f));
                if (j > 0) len[j] = len[j - 1] + Vector2.Distance(pts[j], pts[j - 1]);
            }
            float total = len[fine];
            var ring = new Vector2[Seg];
            int k = 0;
            for (int s = 0; s < Seg; s++)
            {
                float target = total * s / Seg;
                while (k < fine && len[k + 1] < target) k++;
                float span = len[k + 1] - len[k];
                float f = span > 1e-6f ? (target - len[k]) / span : 0f;
                ring[s] = Vector2.Lerp(pts[k], pts[k + 1], f);
            }
            return ring;
        }

        /// <summary>Coordonnées de la bande « NAVETTE » : la lettre se lit de l'extérieur, sur les deux côtés
        /// (Unity est en main gauche : vu de la droite, le sens de lecture va vers l'arrière).</summary>
        static Vector2 TextUv(Vector3 p)
        {
            float u = p.x > 0f ? (p.z + Half) / (2f * Half) : (Half - p.z) / (2f * Half);
            return new Vector2(u, (p.y - BandY0) / (BandY1 - BandY0));
        }

        /// <summary>Profil interpolé de la caisse à la position z.</summary>
        static void ProfileAt(float z, out float hw, out float yb, out float yt)
        {
            int last = Profile.GetLength(0) - 1;
            for (int i = 0; i < last; i++)
            {
                float z0 = Profile[i, 0], z1 = Profile[i + 1, 0];
                if (z <= z1 + 1e-4f)
                {
                    float t = Mathf.Clamp01((z - z0) / (z1 - z0));
                    hw = Mathf.Lerp(Profile[i, 1], Profile[i + 1, 1], t);
                    yb = Mathf.Lerp(Profile[i, 2], Profile[i + 1, 2], t);
                    yt = Mathf.Lerp(Profile[i, 3], Profile[i + 1, 3], t);
                    return;
                }
            }
            hw = Profile[last, 1];
            yb = Profile[last, 2];
            yt = Profile[last, 3];
        }

        static float Pow(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);

        /// <summary>Triangle orienté : sa face regarde dans le sens `hint` (sens sortant de la caisse).</summary>
        static void Oriented(MeshKit k, int a, int b, int c, Vector3 hint)
        {
            var n = Vector3.Cross(k.V[b] - k.V[a], k.V[c] - k.V[a]);
            if (Vector3.Dot(n, hint) < 0f) (b, c) = (c, b);
            k.Tri(a, b, c);
        }

        static void Quad(MeshKit k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 hint)
        {
            int i0 = k.Add(a, Vector2.zero), i1 = k.Add(b, Vector2.right), i2 = k.Add(c, Vector2.one), i3 = k.Add(d, Vector2.up);
            Oriented(k, i0, i1, i2, hint);
            Oriented(k, i0, i2, i3, hint);
        }

        // ------------------------------------------------------------------
        // Roues
        // ------------------------------------------------------------------

        void BuildWheels()
        {
            var tyre = new MeshKit();
            tyre.Cylinder(new Vector3(-WheelW * 0.5f, 0f, 0f), new Vector3(WheelW * 0.5f, 0f, 0f), WheelR, WheelR, 18, true);
            var rim = new MeshKit();
            rim.Cylinder(new Vector3(-WheelW * 0.5f - 0.01f, 0f, 0f), new Vector3(WheelW * 0.5f + 0.01f, 0f, 0f), 0.2f, 0.2f, 14, true);
            var tyreMesh = tyre.ToMesh();
            var rimMesh = rim.ToMesh();
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject("Roue").transform;
                pivot.SetParent(_root, false);
                _wheels[i] = pivot;
                AddTo(pivot, tyreMesh, Mat("tyre"));
                AddTo(pivot, rimMesh, Mat("rim"));
            }
        }

        // ------------------------------------------------------------------
        // Matériaux et objets
        // ------------------------------------------------------------------

        void Add(Mesh mesh, Material[] mats, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        static void AddTo(Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject("Pièce");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Material Mat(string key, bool magic = false)
        {
            if (magic)
            {
                var mg = MagicMat(key);
                if (mg != null) return mg;
            }
            switch (key)
            {
                case "body": return GliderMaterials.Lit("hf_bus_body", new Color(0.93f, 0.94f, 0.96f), 0.5f);
                case "blue": return GliderMaterials.Lit("hf_bus_stripe", new Color(0.12f, 0.4f, 0.75f), 0.4f);
                case "band":
                {
                    var m = GliderMaterials.Lit("hf_bus_band", Color.white, 0.35f);
                    m.mainTexture = BandTexture(false);
                    return m;
                }
                case "glass": return Glass("hf_bus_glass", new Color(0.12f, 0.16f, 0.2f, 0.35f));
                case "inside": return GliderMaterials.Lit("hf_bus_inside", new Color(0.32f, 0.33f, 0.35f), 0.2f);
                case "seat": return GliderMaterials.Lit("hf_bus_seat", new Color(0.2f, 0.42f, 0.62f), 0.2f);
                case "shirt": return GliderMaterials.Lit("hf_bus_shirt", new Color(0.12f, 0.22f, 0.42f), 0.3f);
                case "skin": return GliderMaterials.Lit("hf_bus_skin", new Color(0.85f, 0.66f, 0.52f), 0.35f);
                case "cap": return GliderMaterials.Lit("hf_bus_cap", new Color(0.08f, 0.1f, 0.22f), 0.3f);
                case "trim": return GliderMaterials.Lit("hf_bus_trim", new Color(0.1f, 0.1f, 0.11f), 0.25f);
                case "light": return Emissive("hf_bus_light", new Color(1f, 0.97f, 0.85f), new Color(1f, 0.92f, 0.7f) * 1.2f);
                case "tail": return Emissive("hf_bus_tail", new Color(0.8f, 0.08f, 0.06f), new Color(1f, 0.1f, 0.05f) * 0.8f);
                case "sign": return Emissive("hf_bus_sign", new Color(1f, 0.6f, 0.1f), new Color(1f, 0.45f, 0.05f) * 0.8f);
                case "plate": return GliderMaterials.Lit("hf_bus_plate", new Color(0.95f, 0.95f, 0.92f), 0.4f);
                case "tyre": return GliderMaterials.Lit("hf_bus_tyre", new Color(0.07f, 0.07f, 0.08f), 0.15f);
                case "door": return GliderMaterials.Lit("hf_bus_door", new Color(0.9f, 0.91f, 0.93f), 0.5f);
                case "rim": return GliderMaterials.Lit("hf_bus_rim", new Color(0.72f, 0.74f, 0.78f), 0.7f, 0.8f);
                case "bag_orange": return GliderMaterials.Lit("hf_bus_bag_o", new Color(0.95f, 0.4f, 0.1f), 0.3f);
                case "bag_green": return GliderMaterials.Lit("hf_bus_bag_g", new Color(0.15f, 0.5f, 0.25f), 0.3f);
                case "bag_red": return GliderMaterials.Lit("hf_bus_bag_r", new Color(0.8f, 0.15f, 0.15f), 0.3f);
                case "bag_dark": return GliderMaterials.Lit("hf_bus_bag_d", new Color(0.2f, 0.25f, 0.3f), 0.3f);
                default: return GliderMaterials.Lit("hf_bus_" + key, Color.magenta, 0.3f);
            }
        }

        /// <summary>Coloris du bus magique (v30) : carrosserie lilas, bande or, bande violette « MAGIQUE », enseigne dorée.
        /// null : pièce inchangée (vitres, roues, phares, bagages).</summary>
        static Material MagicMat(string key)
        {
            switch (key)
            {
                case "body": return GliderMaterials.Lit("hf_magic_body", new Color(0.78f, 0.62f, 0.96f), 0.55f);
                case "blue": return GliderMaterials.Lit("hf_magic_stripe", new Color(1f, 0.8f, 0.3f), 0.45f);
                case "band":
                {
                    var m = GliderMaterials.Lit("hf_magic_band", Color.white, 0.35f);
                    m.mainTexture = BandTexture(true);
                    return m;
                }
                case "sign": return Emissive("hf_magic_sign", new Color(1f, 0.85f, 0.4f), new Color(1f, 0.75f, 0.3f) * 0.9f);
                case "door": return GliderMaterials.Lit("hf_magic_door", new Color(0.78f, 0.62f, 0.96f), 0.55f);
                default: return null;
            }
        }

        static Material Emissive(string key, Color c, Color emission)
        {
            var m = GliderMaterials.Lit(key, c, 0.5f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            return m;
        }

        /// <summary>Vitre : matériau transparent teinté, vu des deux côtés.</summary>
        static Material Glass(string key, Color c)
        {
            var m = GliderMaterials.Lit(key, c, 0.9f, 0f, 0, 20f, 1f, true);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        static Texture2D _band, _magicBand;

        /// <summary>Bande peinte (police de 5 × 7 points, procédurale) : « NAVETTE », noir sur jaune ; v30 : « MAGIQUE »,
        /// or sur violet (le bus magique).</summary>
        static Texture2D BandTexture(bool magic)
        {
            if (magic)
            {
                if (_magicBand == null) _magicBand = MakeBand("MAGIQUE", new Color32(110, 60, 190, 255), new Color32(255, 205, 70, 255));
                return _magicBand;
            }
            if (_band == null) _band = MakeBand("NAVETTE", new Color32(255, 200, 25, 255), new Color32(25, 25, 25, 255));
            return _band;
        }

        static Texture2D MakeBand(string word, Color32 bg, Color32 fg)
        {
            const int W = 1024, H = 128, s = 10;
            var px = new Color32[W * H];
            var yellow = bg;
            var black = fg;
            for (int i = 0; i < px.Length; i++) px[i] = yellow;
            int width = (word.Length * 6 - 1) * s;
            int x0 = (W - width) / 2, y0 = (H - 7 * s) / 2;
            for (int li = 0; li < word.Length; li++)
            {
                var rows = Glyph(word[li]);
                for (int r = 0; r < 7; r++)
                    for (int c = 0; c < 5; c++)
                    {
                        if (rows[r][c] != '1') continue;
                        int px0 = x0 + (li * 6 + c) * s, py0 = y0 + (6 - r) * s;
                        for (int y = 0; y < s; y++)
                            for (int x = 0; x < s; x++)
                                px[(py0 + y) * W + px0 + x] = black;
                    }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "hf_band_" + word,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static string[] Glyph(char ch)
        {
            switch (ch)
            {
                case 'N': return new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" };
                case 'A': return new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" };
                case 'V': return new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" };
                case 'E': return new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" };
                case 'T': return new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" };
                case 'M': return new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" };
                case 'G': return new[] { "01110", "10001", "10000", "10111", "10001", "10001", "01110" };
                case 'I': return new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" };
                case 'Q': return new[] { "01110", "10001", "10001", "10001", "10101", "10010", "01101" };
                case 'U': return new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" };
                default: return new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" };
            }
        }
    }
}
