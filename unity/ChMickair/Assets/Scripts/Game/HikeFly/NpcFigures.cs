using System.Collections.Generic;
using System.Threading.Tasks;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;

// Les personnages de la vallée : le même corps 3D que le joueur (PilotBodyFbx), avec une autre tête et d'autres vêtements.
//
// Explication
// -----------
// La scène ne porte qu'une ancre par personnage (NpcAnchor, à la position de la simulation, avec le collider de la simulation). À l'exécution,
// NpcFigures.Build habille l'ancre : corps du modèle avec ses mains, tête REMODELÉE (largeur, mâchoire, menton, nez, volume des cheveux et de la barbe :
// Shape), texture REPEINTE (barbe, sourcils, motifs du haut, gilet ouvert : Paint), puis chapeau, lunettes, tablier, foulard, bâton. Les traits de chacun
// sont dans NpcLooks.
// Attente (Animate) : respiration, poids d'une jambe à l'autre, tête puis corps tournés vers le joueur qui approche, geste de la main quand il est tout près,
// regard qui balaie les environs sinon.
// v33 : repère « quête à faire » — un petit losange doré au-dessus de la tête, visible à 150 m au plus (Quest).
namespace ChMickair.Game.HikeFly
{
    public sealed class NpcFigure
    {
        public readonly string Id;
        readonly NpcLook _look;
        readonly Transform _corps, _buste, _tete, _repere;
        readonly PilotBodyFbx _body;
        readonly float _phase;
        readonly Vector3[,] _arm = new Vector3[2, 3], _leg = new Vector3[2, 3];
        readonly Quaternion[] _foot = new Quaternion[2];
        float _headYaw, _headPitch, _bodyYaw, _talk;
        bool _markerShown, _posed;
        PilotBodyFbx.NpcPaintJob _paint;
        Task _painting;

        const float LookRadius = 14f, TurnRadius = 9f, TalkRadius = 4.5f;
        /// <summary>Au-delà (m), la pose n'est plus animée (elle ne se voit pas).</summary>
        const float AnimRadius = 90f;
        const float HipY = 0.95f, Ankle = PilotBodyRig.BootAnkle;
        /// <summary>Distance (m) à laquelle le repère « quête à faire » reste visible.</summary>
        public const float QuestMarkerRangeM = 150f;
        /// <summary>Hauteur du repère au-dessus du sol (m), au-dessus de la tête.</summary>
        const float QuestMarkerY = 2.35f;

        /// <summary>Une mission ou un défi reste à faire avec ce personnage (HikeFlyGame, par Sim Npcs.HasOpenQuest).</summary>
        public bool Quest;

        NpcFigure(string id, NpcLook look, Transform corps, Transform buste, Transform tete, Transform repere, PilotBodyFbx body)
        {
            Id = id; _look = look; _corps = corps; _buste = buste; _tete = tete; _repere = repere; _body = body;
            int h = 0;
            foreach (char c in id) h = h * 31 + c;
            _phase = (h & 1023) / 1023f * 7f;
        }

        public static NpcFigure Build(NpcAnchor anchor)
        {
            var look = NpcLooks.For(anchor.Id);
            var root = anchor.transform;
            var corps = New("Corps", root);
            corps.localScale = Vector3.one * look.Scale;
            var body = PilotBodyFbx.Create(corps, look.Woman ? PilotSex.Woman : PilotSex.Man, 1f, root.gameObject.layer, new List<GameObject>());
            PilotBodyFbx.NpcPaintJob paint = null;
            var buste = New("Buste", corps);
            var tete = New("TeteAcc", corps);
            if (body != null)
            {
                body.UseNpc(q => Shape(look, q));
                paint = body.PaintNpc(AtlasOf(look), new Painter(look, body).Paint);
                BuildHeadwear(tete, look);
                BuildClothes(buste, look, body);
                BuildFeet(corps, look, body);
                if (look.Arm == NpcArm.Staff) BuildStaff(corps, look);
            }
            var f = new NpcFigure(anchor.Id, look, corps, buste, tete, BuildQuestMarker(root), body);
            f.Pose(0f);
            f.StartPainting(paint);
            return f;
        }

        /// <summary>La texture se calcule sur un autre fil (rien à attendre au chargement) ; sur le Web, sans fils, elle est faite tout de suite.</summary>
        void StartPainting(PilotBodyFbx.NpcPaintJob job)
        {
            if (job == null) return;
            _paint = job;
#if UNITY_WEBGL && !UNITY_EDITOR
            job.Run();
            FinishPainting(true);
#else
            _painting = Task.Run(job.Run);
#endif
        }

        /// <summary>Pose la texture dès qu'elle est prête ; `wait` : l'attend (captures).</summary>
        public void FinishPainting(bool wait = false)
        {
            if (_paint == null) return;
            if (_painting != null)
            {
                if (!wait && !_painting.IsCompleted) return;
                if (wait) _painting.Wait();
                if (_painting.IsFaulted) { Debug.LogWarning("[Ch'Mickair] Peinture de " + Id + " : " + _painting.Exception?.InnerException); _paint = null; return; }
            }
            _paint.Apply();
            _paint = null; _painting = null;
        }

        static Transform New(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.gameObject.layer = parent.gameObject.layer;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>Repère « quête à faire » (v33) : un losange doré, procédural, masqué tant qu'il n'y a rien à faire.</summary>
        static Transform BuildQuestMarker(Transform root)
        {
            var go = New("RepereQuete", root).gameObject;
            go.transform.localPosition = new Vector3(0f, QuestMarkerY, 0f);
            var k = new MeshKit();
            k.Ellipsoid(new Vector3(0f, 0.12f, 0f), new Vector3(0.11f, 0.15f, 0.11f), Quaternion.identity, 6, 4);
            k.Ellipsoid(new Vector3(0f, -0.12f, 0f), new Vector3(0.11f, 0.15f, 0.11f), Quaternion.Euler(180f, 0f, 0f), 6, 4);
            go.AddComponent<MeshFilter>().sharedMesh = k.ToMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat("repere_quete", new Color(1f, 0.8f, 0.22f), 0.7f);
            go.SetActive(false);
            return go.transform;
        }

        // ------------------------------------------------------------ attente

        /// <summary>Animation d'attente. `player` : position du joueur (Unity), `t` : temps (s), `dt` : pas de l'image.</summary>
        public void Animate(Vector3 player, float t, float dt)
        {
            AnimateQuestMarker(player, t, dt);
            FinishPainting();
            Vector3 d = player - _corps.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > AnimRadius && _posed) return;
            _posed = true;
            float targetHead, targetPitch = Mathf.Sin((t + _phase) * 0.31f) * 4f;
            float targetBody = 0f;   // sans personne à proximité, le corps reprend sa place
            if (dist < LookRadius && dist > 0.01f)
            {
                // Angle du joueur dans le repère de la figure.
                Vector3 local = _corps.InverseTransformDirection(d / dist);
                float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                float proximity = Mathf.InverseLerp(LookRadius, TurnRadius, dist);   // 0 loin … 1 près
                targetHead = Mathf.Clamp(yaw, -60f, 60f) * Mathf.Clamp01(proximity + 0.3f);
                targetPitch = -2f;
                if (dist < TurnRadius) targetBody = _bodyYaw + yaw;
            }
            else
                targetHead = Mathf.Sin((t + _phase) * 0.23f) * 18f;   // regard qui balaie les environs
            float k = 1f - Mathf.Exp(-4f * dt);
            _headYaw = Mathf.Lerp(_headYaw, targetHead, k);
            _headPitch = Mathf.Lerp(_headPitch, targetPitch, k);
            _bodyYaw = Mathf.LerpAngle(_bodyYaw, targetBody, 1f - Mathf.Exp(-1.5f * dt));
            _talk = Mathf.MoveTowards(_talk, dist < TalkRadius && _look.Arm != NpcArm.Staff ? 1f : 0f, dt * 1.2f);
            _corps.localRotation = Quaternion.Euler(0f, _bodyYaw, 0f);
            Pose(t);
        }

        void Pose(float t)
        {
            if (_body == null) return;
            float s = t + _phase;
            float breath = Mathf.Sin(s * Mathf.PI * 2f * 0.22f), sway = Mathf.Sin(s * 0.45f);
            var hip = new Vector3(0.012f * sway, HipY - 0.004f, 0f);
            var qH = Quaternion.Euler(0f, 0f, 0.9f * sway);
            var qT = Quaternion.Euler(-0.8f + 0.7f * breath, 0f, -0.9f * sway);
            var qHead = Quaternion.Euler(_headPitch, _headYaw, 0f);
            _body.PoseUpper(hip, qH, qT, qHead);
            _buste.localPosition = hip;
            _buste.localRotation = Quaternion.Slerp(qH, qT, 0.7f);
            _tete.localPosition = _body.HeadBone + qHead * _body.HeadAttach;
            _tete.localRotation = qHead;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var h = _body.Joint(PilotBodyRig.Leg(i, 0));
                var ank = new Vector3(side * 0.115f, Ankle, i == 0 ? 0.03f : -0.02f);
                _leg[i, 0] = h; _leg[i, 2] = ank;
                _leg[i, 1] = Joint2(h, ank, _body.Thigh, _body.Shin, new Vector3(side * 0.15f, 0f, 1f));
                _foot[i] = FootYaw(i);
                var sh = _body.Joint(PilotBodyRig.Arm(i, 0));
                Vector3 wrist = sh + new Vector3(side * 0.055f, -0.545f, 0.045f + 0.01f * Mathf.Sin(s * 0.6f + i));
                Vector3 hint = new Vector3(side * 0.35f, 0f, -1f);
                if (_look.Arm == NpcArm.Staff && i == 1) { wrist = StaffGrip + new Vector3(0f, 0f, -0.05f); hint = new Vector3(1f, -0.6f, -0.4f); }
                else if (_look.Arm == NpcArm.Hip && i == 0) { wrist = h + new Vector3(-0.105f, 0.12f, 0.035f); hint = new Vector3(-1f, 0.1f, -0.5f); }
                if (i == 1 && _talk > 0f)
                {
                    // Il parle : l'avant-bras droit se lève et la main accompagne.
                    var w = sh + new Vector3(0.05f + 0.05f * Mathf.Sin(s * 2.1f), -0.27f + 0.035f * Mathf.Sin(s * 3.3f), 0.30f);
                    float e = Mathf.SmoothStep(0f, 1f, _talk);
                    wrist = Vector3.Lerp(wrist, w, e);
                    hint = Vector3.Lerp(hint, new Vector3(0.5f, -1f, -0.4f), e);
                }
                _arm[i, 0] = sh;
                _arm[i, 1] = Joint2(sh, wrist, _body.UpperArm, _body.Forearm, hint);
                _arm[i, 2] = wrist;
            }
            _body.PoseLimbs(_arm, _leg, _foot);
        }

        static Quaternion FootYaw(int i) => Quaternion.Euler(0f, i == 0 ? -9f : 11f, 0f);

        /// <summary>Articulation du milieu (coude, genou) d'un membre à deux segments ; `hint` : côté où elle sort.</summary>
        static Vector3 Joint2(Vector3 a, Vector3 c, float l1, float l2, Vector3 hint)
        {
            var d = c - a;
            float len = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.0005f);
            var u = d.normalized;
            var v = Vector3.ProjectOnPlane(hint, u).normalized;
            float x = (l1 * l1 - l2 * l2 + len * len) / (2f * len);
            return a + u * x + v * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
        }

        /// <summary>Repère doré : visible seulement s'il reste une quête et que le joueur est à 150 m au plus ; il tourne et ondule.</summary>
        void AnimateQuestMarker(Vector3 player, float t, float dt)
        {
            bool shown = Quest && Vector3.Distance(new Vector3(player.x, 0f, player.z), new Vector3(_corps.position.x, 0f, _corps.position.z)) <= QuestMarkerRangeM;
            if (shown != _markerShown)
            {
                _markerShown = shown;
                _repere.gameObject.SetActive(shown);
            }
            if (!shown) return;
            _repere.localPosition = new Vector3(0f, QuestMarkerY + 0.06f * Mathf.Sin((t + _phase) * 2.2f), 0f);
            _repere.localRotation = Quaternion.Euler(0f, (t * 90f + _phase * 40f) % 360f, 0f);
        }

        // ------------------------------------------------------------ tête : forme

        // Repère de la tête du jeu (m, z vers l'avant). Repères du modèle — homme : yeux y = 0,012, bas du nez −0,035, bouche −0,062, menton −0,092 ;
        // femme (visage plus haut) : yeux 0,054, bas du nez 0,012, bouche −0,020, menton −0,060.
        static float FaceUp(bool woman) => woman ? 0.042f : 0f;
        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

        /// <summary>Hauteur du bord du couvre-chef et sa coque : les cheveux qui en sortent rentrent dessous.</summary>
        static HeadShell HatShell(NpcLook l)
        {
            if (l.HatStyle == NpcHat.None) return null;
            float up = l.Woman ? 0.040f : 0.006f;
            float r = l.Woman ? 1.06f : 1f;
            bool beanie = l.HatStyle == NpcHat.Beanie, cap = l.HatStyle == NpcHat.Cap;
            return new HeadShell
            {
                Cx = 0f, Cy = 0.022f + up, Cz = -0.008f, Rx = 0.097f * r, Ry = (cap ? 0.106f : 0.118f) * r, Rz = 0.118f * r,
                RimLon = new[] { 0f, 45f, 90f, 135f, 180f },
                RimLat = beanie ? new[] { 17f, 12f, -4f, -16f, -20f } : cap ? new[] { 17f, 13f, 4f, -4f, -8f } : new[] { 17f, 15f, 10f, 6f, 4f },
            };
        }

        static Vector3 Shape(NpcLook l, Vector3 q)
        {
            float up = FaceUp(l.Woman);
            bool front = q.z > 0.035f;
            var p = q;
            // Cheveux.
            if (l.Woman)
            {
                bool tail = q.z < -0.118f || (q.z < -0.095f && q.y < -0.055f);
                bool lockFront = !tail && Mathf.Abs(q.x) > 0.055f && q.y < 0.02f && q.z > -0.06f;   // mèches du visage
                if (tail)
                {
                    var c = new Vector3(0f, 0.062f, -0.128f);
                    var d = q - new Vector3(0f, -0.03f, -0.15f);
                    if (l.HairStyle == NpcHair.Bun) p = c + new Vector3(Mathf.Clamp(q.x * 2.1f, -0.045f, 0.045f), Mathf.Clamp(d.y * 0.50f, -0.045f, 0.045f), Mathf.Clamp(d.z * 0.8f, -0.045f, 0.030f));
                    else if (l.HairStyle == NpcHair.Bob) p = new Vector3(q.x * 1.6f, Mathf.Max(q.y, -0.035f) * 0.8f, Mathf.Max(q.z, -0.105f));
                    else if (l.HairStyle == NpcHair.Long) p = new Vector3(q.x * 3.4f, q.y - (q.y < 0f ? 0.03f : 0f), Mathf.Max(q.z, -0.125f));
                }
                else if (lockFront)
                {
                    if (l.HairStyle == NpcHair.Bun) { p.y = Mathf.Max(q.y, 0.02f); p.x *= 0.93f; p.z -= 0.012f; }
                    else if (l.HairStyle == NpcHair.Long) { p.y -= q.y < -0.02f ? 0.05f : 0f; }
                    else if (l.HairStyle == NpcHair.Bob) p.x *= 1.05f;
                }
            }
            else
            {
                bool hair = q.y > 0.075f || (q.z < 0.0f && q.y > -0.05f && Mathf.Abs(q.x) < 0.0845f) || (q.z < -0.03f && q.y > -0.05f);
                if (hair)
                {
                    var c = new Vector3(0f, 0.022f, -0.004f);
                    var d = q - c;
                    float top = Smooth(-0.02f, 0.07f, q.y);
                    switch (l.HairStyle)
                    {
                        case NpcHair.Buzz: p = c + d * Mathf.Lerp(0.985f, 0.925f, top); break;
                        case NpcHair.Bald: p = c + d * Mathf.Lerp(0.98f, 0.905f, top); break;
                        case NpcHair.Volume:
                        {
                            float n = Mathf.Sin(q.x * 160f + q.z * 90f) * Mathf.Cos(q.y * 140f - q.z * 120f);
                            p = c + d * (1f + top * (0.13f + 0.05f * n));
                            break;
                        }
                        case NpcHair.Swept:
                            p = c + d * Mathf.Lerp(1f, 0.99f, top);
                            if (q.z < -0.04f) { p.z -= 0.012f; p.y -= q.y < 0.02f ? 0.035f : 0f; }   // plus longs sur la nuque
                            break;
                    }
                }
            }
            // Visage : largeur, mâchoire, menton, nez.
            p.x *= 1f + l.Width * Smooth(-0.13f + up, -0.05f + up, q.y);
            float jaw = Smooth(-0.02f + up, -0.055f + up, q.y) * Smooth(-0.13f + up, -0.10f + up, q.y);
            p.x *= 1f + l.Jaw * jaw;
            if (front)
            {
                float chin = Smooth(-0.068f + up, -0.088f + up, q.y);
                p.y -= l.Chin * chin; p.z += 0.5f * l.Chin * chin;
                if (Mathf.Abs(q.x) < 0.02f && q.y - up > -0.045f && q.y - up < 0.002f && q.z > 0.105f) { p.z += l.Nose; p.y -= 0.35f * l.Nose; }
            }
            // Barbe : volume (la couleur est peinte par Painter).
            if (l.BeardStyle == NpcBeard.Full || l.BeardStyle == NpcBeard.Long)
            {
                float m = Smooth(-0.045f, -0.075f, q.y) * Smooth(0.0f, 0.045f, q.z) * Smooth(-0.13f, -0.105f, q.y);
                bool lng = l.BeardStyle == NpcBeard.Long;
                p += new Vector3(Mathf.Sign(q.x) * Mathf.Min(1f, Mathf.Abs(q.x) * 40f) * 0.008f, lng ? -0.055f : -0.016f, lng ? 0.020f : 0.012f) * m;
            }
            var shell = HatShell(l);
            if (shell != null) shell.Tuck(ref p.x, ref p.y, ref p.z, 0.94f);
            return p;
        }

        // ------------------------------------------------------------ peinture

        static PilotAtlasLook AtlasOf(NpcLook l)
        {
            var def = new Color(0.86f, 0.66f, 0.53f);   // peau du modèle (PilotRig.Skin)
            var hair = l.Hair;
            if (l.Woman) def = new Color(0.94f, 0.74f, 0.62f);   // le visage de la femme du modèle est plus clair
            return new PilotAtlasLook
            {
                TopR = l.Sleeve.r, TopG = l.Sleeve.g, TopB = l.Sleeve.b,
                BottomR = l.Trousers.r, BottomG = l.Trousers.g, BottomB = l.Trousers.b,
                SkinGainR = l.Skin.r / def.r, SkinGainG = l.Skin.g / def.g, SkinGainB = l.Skin.b / def.b,
                SkinR = l.Skin.r, SkinG = l.Skin.g, SkinB = l.Skin.b, Bare = l.Bare ? PilotBare.Forearms : 0,
                HairOn = true, HairR = hair.r, HairG = hair.g, HairB = hair.b,
            };
        }

        /// <summary>Repeint l'atlas d'un personnage : efface le bouc du modèle, pose barbe et sourcils, motif du haut, gilet ouvert, fermeture.</summary>
        sealed class Painter
        {
            readonly NpcLook _l;
            readonly Color _skin;
            readonly Vector3 _sh, _dir;
            readonly float _armLen;
            public Painter(NpcLook l, PilotBodyFbx b)
            {
                _l = l; _skin = l.Skin * 1.02f; _skin.a = 1f;
                b.RestArm(out _sh, out var el);
                _armLen = (el - _sh).magnitude; _dir = (el - _sh) / _armLen;
            }

            static float Lum(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            /// <summary>Bruit de valeur lissé, 0..1 (calcul pur : utilisable hors du fil principal).</summary>
            static float Noise(Vector3 q, float f)
            {
                float x = q.x * f + 31.7f, y = q.y * f + q.z * f * 0.6f + 12.3f;
                int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
                float u = x - xi, v = y - yi;
                u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
                return Mathf.Lerp(Mathf.Lerp(H(xi, yi), H(xi + 1, yi), u), Mathf.Lerp(H(xi, yi + 1), H(xi + 1, yi + 1), u), v);
            }
            static float H(int x, int y)
            {
                unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 1023u) / 1023f; }
            }

            public Color Paint(bool head, Vector3 q, float nz, PilotZone zone, Color orig, Color baked)
                => head ? Head(q, zone, orig, baked) : Body(q, nz, zone, orig, baked);

            Color Head(Vector3 q, PilotZone zone, Color orig, Color baked)
            {
                var l = _l;
                if (zone == PilotZone.Top) return Body(new Vector3(q.x, 0.6f, q.z), 1f, zone, orig, baked);
                float y = q.y - FaceUp(l.Woman), ax = Mathf.Abs(q.x);
                float lum = Lum(orig);
                var c = baked;
                if (l.Woman)
                {
                    // Cheveux : zone de l'atlas, mèches des tempes, et le blond peint sur les triangles du visage.
                    float yellow = Smooth(0.33f, 0.41f, (orig.r - orig.b) / Mathf.Max(0.05f, orig.r)) * Smooth(0.022f, 0.036f, y + 0.4f * Mathf.Max(0f, ax - 0.03f));
                    float side = Mathf.Max(Smooth(0.058f, 0.066f, ax), Smooth(-0.045f, -0.058f, q.z)) * Smooth(-0.155f, -0.145f, y);
                    float h = zone == PilotZone.Hair ? 1f : Mathf.Max(yellow, side);
                    c = Color.Lerp(new Color(orig.r * l.Skin.r / 0.94f, orig.g * l.Skin.g / 0.74f, orig.b * l.Skin.b / 0.62f), l.Hair * Mathf.Clamp(lum / 0.60f, 0.45f, 1.45f), h);
                    if (y < -0.10f) c = Color.Lerp(c, l.Fleece ? l.Top * 0.62f : l.Top, (1f - h) * Smooth(1.55f, 1.95f, orig.r / Mathf.Max(0.02f, orig.g)));   // col peint sur le cou
                    // Sourcils et iris.
                    if (y > 0.014f && y < 0.045f && q.z > 0.05f && ax < 0.055f && lum < 0.45f) c = Color.Lerp(l.Hair * 0.5f, c, Smooth(0.25f, 0.45f, lum));
                    if (y > -0.012f && y < 0.016f && q.z > 0.05f && orig.g > orig.r + 0.015f && lum > 0.12f) c = Color.Lerp(c, l.Eyes * Mathf.Clamp(lum * 2.2f, 0.4f, 1.5f), 0.85f);
                    c.a = 1f;
                    return c;
                }
                bool lips = q.z > 0.05f && (ax * ax) / (0.0235f * 0.0235f) + (y + 0.062f) * (y + 0.062f) / (0.0085f * 0.0085f) < 1f;
                bool eyes = y > -0.006f && y < 0.022f && ax > 0.010f && ax < 0.056f && q.z > 0.05f;
                // Bas du visage : le bouc et l'ombre de barbe du modèle disparaissent sous la peau.
                if (y < -0.030f && y > -0.125f && q.z > -0.03f && q.z < 0.102f && !lips)
                {
                    float shade = Mathf.Lerp(0.80f, 1f, Smooth(-0.10f, -0.06f, y)) * Mathf.Lerp(0.86f, 1f, Smooth(-0.03f, 0.06f, q.z));
                    c = Color.Lerp(baked, _skin * shade, Smooth(-0.030f, -0.037f, y) * Mathf.Max(Smooth(0.075f, 0.060f, ax), Smooth(0.86f, 0.66f, lum)));
                }
                if (lips)
                {
                    float dy = Mathf.Abs(y + 0.0615f);
                    c = new Color(_skin.r * 0.90f, _skin.g * 0.66f, _skin.b * 0.64f) * Mathf.Lerp(0.62f, 1f, Smooth(0.0004f, 0.0022f, dy));
                }
                // Cheveux dégarnis : le dessus devient de la peau, une couronne reste.
                if (l.HairStyle == NpcHair.Bald)
                {
                    float line0 = Mathf.Lerp(0.046f, 0.034f, Smooth(-0.01f, 0.05f, q.z)) + 0.008f * (Noise(q, 90f) - 0.5f);
                    float crown = Smooth(line0 - 0.003f, line0 + 0.003f, y);
                    c = Color.Lerp(c, _skin * Mathf.Lerp(0.90f, 1.03f, Smooth(0.04f, 0.12f, y)), zone == PilotZone.Hair || lum < 0.62f ? crown : 0f);
                }
                else if (l.HairStyle == NpcHair.Buzz && zone == PilotZone.Hair)
                    c = Color.Lerp(l.Hair * 0.85f, _skin, 0.18f) * (0.92f + 0.16f * Noise(q, 260f));
                else if (l.HairStyle == NpcHair.Volume && zone == PilotZone.Hair)
                    c = l.Hair * (0.62f + 0.85f * Noise(q, 75f) * Noise(q + Vector3.one, 130f) * 1.6f);
                // Cheveux peints sur les triangles de peau (tempes, frange, sourcils) : même teinte que la coiffure.
                if (zone == PilotZone.Skin && lum < 0.42f && !eyes && !lips && y > -0.030f && !(l.HairStyle == NpcHair.Bald && y > 0.036f))
                    c = Color.Lerp(l.Hair * Mathf.Clamp(lum * 3.2f, 0.45f, 1f), c, Smooth(0.30f, 0.42f, lum));
                // Barbe.
                float n = Noise(q, 240f), edge = 0.006f * (Noise(q, 70f) - 0.5f);
                float line = Mathf.Lerp(-0.006f, -0.042f, Smooth(0.0f, 0.062f, q.z)) + edge;   // de la patte à la commissure
                float full = Smooth(line + 0.003f, line - 0.004f, y) * Smooth(-0.020f, -0.004f, q.z) * Smooth(-0.128f, -0.112f, y);
                float stache = Smooth(0.0325f, 0.028f, ax) * Smooth(-0.036f, -0.040f, y + edge) * Smooth(-0.0580f, -0.0535f, y) * Smooth(0.05f, 0.06f, q.z);
                float goat = Smooth(0.030f, 0.024f, ax) * Smooth(-0.068f, -0.073f, y) * Smooth(0.03f, 0.05f, q.z) * Smooth(-0.120f, -0.108f, y);
                float b = 0f, strength = 1f;
                switch (l.BeardStyle)
                {
                    case NpcBeard.Stubble: b = Mathf.Max(full, stache); strength = 0.42f; break;
                    case NpcBeard.Goatee: b = Mathf.Max(goat, stache); break;
                    case NpcBeard.Moustache: b = Smooth(0.040f, 0.034f, ax) * Smooth(-0.034f, -0.039f, y + edge) * Smooth(-0.0620f, -0.0550f, y + 0.25f * Mathf.Max(0f, 0.02f - ax)) * Smooth(0.045f, 0.055f, q.z); break;
                    case NpcBeard.Full: case NpcBeard.Long: b = Mathf.Max(full, stache); break;
                }
                if (lips) b = 0f;
                c = Color.Lerp(c, l.Hair * (0.72f + 0.42f * n), b * strength);
                c.a = 1f;
                return c;
            }

            /// <summary>Haut et pantalon. Repère du buste : origine aux hanches, y vers le haut ; les bras du modèle sont écartés (|x| &gt; 0,2).</summary>
            Color Body(Vector3 q, float nz, PilotZone zone, Color orig, Color baked)
            {
                var l = _l;
                bool top = zone == PilotZone.Top, sleeve = zone == PilotZone.Sleeve || zone == PilotZone.Forearm;
                if (!top && !sleeve)
                {
                    // Femme : le pan du tablier est peint sur le devant du bassin et des cuisses (la hanche du modèle déborde d'un pan rapporté).
                    if (!l.Apron || !l.Woman || q.z < -0.01f) return baked;
                    float pan = Smooth(0.150f, 0.143f, Mathf.Abs(q.x)) * Smooth(-0.345f, -0.338f, q.y);
                    var a = Color.Lerp(baked, l.Accent * (0.94f + 0.12f * Noise(q, 22f)), pan);
                    a.a = 1f;
                    return a;
                }
                if (top && !l.Woman && PilotAtlas.IsSkinTexel((byte)(orig.r * 255f), (byte)(orig.g * 255f), (byte)(orig.b * 255f))) return baked;   // échancrure
                float ax = Mathf.Abs(q.x);
                // Manches courtes : coupe nette au-dessus du coude (la zone de l'atlas suit les triangles).
                float along = Vector3.Dot(new Vector3(ax, q.y, q.z) - _sh, _dir) / _armLen;
                float bare = l.Bare && sleeve ? Smooth(0.70f, 0.73f, along) : 0f;
                if (l.Woman) top = ax < 0.158f;   // emmanchure droite
                var body = top ? l.Top : l.Sleeve;
                float fold = sleeve ? 0.94f + 0.12f * Noise(q, 22f) : Mathf.Clamp(Lum(baked) / Mathf.Max(0.02f, Lum(l.Sleeve)), 0.55f, 1.35f);
                var c = Pattern(q, body);
                bool front = q.z > 0.02f;
                const float e = 0.004f;
                float Edge(float a, float v) => Smooth(a - e, a + e, v);                 // 0 avant a, 1 après
                float Bar(float a, float b, float v) => Edge(a, v) * (1f - Edge(b, v));
                if (top && l.Vest)
                {
                    // Gilet sans manches, ouvert devant ; bord et poches plus sombres.
                    float open = front ? Mathf.Lerp(0.030f, 0.062f, Smooth(0.10f, 0.50f, q.y)) : -1f;
                    var v = l.Accent;
                    if (l.Pattern == NpcPattern.Band) v = Color.Lerp(v, new Color(0.86f, 0.88f, 0.88f), Mathf.Max(Bar(0.20f, 0.245f, q.y), Bar(0.088f, 0.116f, ax) * Edge(0.245f, q.y)));
                    float seam = front ? Bar(open - 0.002f, open + 0.009f, ax) : 0f;
                    if (front) seam = Mathf.Max(seam, Bar(0.075f, 0.145f, ax) * Bar(0.075f, 0.165f, q.y) * (1f - Bar(0.083f, 0.137f, ax) * Bar(0.083f, 0.153f, q.y)));
                    v = Color.Lerp(v, v * 0.6f, seam);
                    c = Color.Lerp(c, v, front ? Edge(open, ax) : 1f);
                }
                else if (top && l.Fleece)
                {
                    c = Color.Lerp(c, l.Top * 0.62f, Edge(0.37f, q.y));                  // empiècement d'épaule
                    if (front) c = Color.Lerp(c, l.Accent, 1f - Edge(0.007f, ax));       // fermeture
                }
                else if (top && front && l.Pattern != NpcPattern.Stripes) c = Color.Lerp(c, c * 0.7f, 1f - Edge(0.004f, ax));   // boutonnage
                if (top && l.Apron && front)
                {
                    // Bavette et bretelles du tablier (le pan du bas est une pièce à part).
                    float half = Mathf.Lerp(0.15f, 0.090f, Smooth(0.10f, 0.24f, q.y));
                    float bib = (1f - Edge(half, ax)) * (1f - Edge(0.355f, q.y)), strap = Bar(0.066f, 0.088f, ax) * Edge(0.34f, q.y);
                    c = Color.Lerp(c, l.Accent, Mathf.Max(bib, strap));
                }
                c = Color.Lerp(c * fold, _skin * 0.96f, bare);
                c.a = 1f;
                return c;
            }

            Color Pattern(Vector3 q, Color c)
            {
                switch (_l.Pattern)
                {
                    case NpcPattern.Plaid:
                    {
                        const float s = 0.055f;
                        float u = Mathf.Repeat(q.x + q.z * 0.6f, s) / s, v = Mathf.Repeat(q.y, s) / s;
                        if (u < 0.38f) c *= 0.66f;
                        if (v < 0.38f) c *= 0.66f;
                        if ((u > 0.66f && u < 0.74f) || (v > 0.66f && v < 0.74f)) c = Color.Lerp(c, Color.white, 0.45f);
                        return c;
                    }
                    case NpcPattern.Stripes: return Mathf.Repeat(q.y, 0.052f) < 0.018f ? Color.Lerp(_l.Accent, c, 0.1f) : c;
                    case NpcPattern.Dots:
                    {
                        const float s = 0.036f;
                        float row = Mathf.Floor(q.y / s);
                        float u = Mathf.Repeat(q.x + (row % 2f) * s * 0.5f, s) - s * 0.5f, v = Mathf.Repeat(q.y, s) - s * 0.5f;
                        return u * u + v * v < 0.00005f ? Color.white : c;
                    }
                    default: return c;
                }
            }
        }

        // ------------------------------------------------------------ accessoires

        static Transform Part(Transform parent, string name, MeshKit k, params Material[] m)
        {
            var t = New(name, parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = k.ToMesh();
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = m;
            return t;
        }

        static Material Mat(string key, Color c, float smooth = 0.2f, bool two = false) => GliderMaterials.Lit("Npc_" + key, c, smooth, 0f, 0, 20f, 1f, two);

        static void BuildHeadwear(Transform tete, NpcLook l)
        {
            var sh = HatShell(l);
            var dark = Mat("sombre", new Color(0.07f, 0.07f, 0.08f), 0.4f);
            if (sh != null)
            {
                var c = new Vector3(sh.Cx, sh.Cy, sh.Cz);
                var r = new Vector3(sh.Rx, sh.Ry, sh.Rz);
                float Rim(float lon) => sh.Rim(Mathf.Abs(Mathf.DeltaAngle(0f, lon * Mathf.Rad2Deg)));
                var k = new MeshKit(2);
                float brim = c.y + r.y * Mathf.Sin(12f * Mathf.Deg2Rad);
                switch (l.HatStyle)
                {
                    case NpcHat.Cap:
                        k.Ellipsoid(c, r, Quaternion.identity, 28, 10, 0f, 90f, Rim);
                        k.RoundBox(new Vector3(0f, c.y + r.y * 0.27f, 0.122f), new Vector3(0.070f, 0.005f, 0.062f), Quaternion.Euler(10f, 0f, 0f), 3f, 18, 6);
                        k.Sub = 1;
                        k.Sphere(c + new Vector3(0f, r.y, 0f), 0.008f, 8, 5);
                        Part(tete, "Casquette", k, Mat(l.Id + "_coiffe", l.Accent), dark);
                        break;
                    case NpcHat.Beanie:
                        k.Ellipsoid(c, r, Quaternion.identity, 28, 12, 0f, 90f, Rim);
                        k.Sub = 1;
                        // revers
                        k.Ellipsoid(c, r * 1.045f, Quaternion.identity, 28, 3, 0f, 26f, lon => Rim(lon) - 2f);
                        k.Sphere(c + new Vector3(0f, r.y + 0.018f, 0f), 0.028f, 12, 8);
                        Part(tete, "Bonnet", k, Mat(l.Id + "_coiffe", l.Accent, 0.1f), Mat(l.Id + "_revers", Color.Lerp(l.Accent, Color.white, 0.35f), 0.1f));
                        break;
                    default:
                    {
                        bool straw = l.HatStyle == NpcHat.Straw;
                        float w = straw ? 0.205f : 0.170f;
                        k.Ellipsoid(c, new Vector3(r.x, r.y * (straw ? 0.86f : 1.02f), r.z), Quaternion.identity, 28, 9, 6f, 90f, null, straw ? 2.6f : 2.3f);
                        k.Ellipsoid(new Vector3(0f, brim, c.z), new Vector3(w, straw ? 0.010f : 0.007f, w * 1.05f), Quaternion.Euler(straw ? 3f : 6f, 0f, 0f), 32, 6);
                        k.Sub = 1;
                        k.Ellipsoid(c, new Vector3(r.x * 1.03f, r.y * (straw ? 0.90f : 1.04f), r.z * 1.03f), Quaternion.identity, 28, 2, 8f, 24f, null, straw ? 2.6f : 2.3f);
                        var col = straw ? new Color(0.86f, 0.72f, 0.42f) : l.Accent;
                        Part(tete, "Chapeau", k, Mat(l.Id + "_coiffe", col, 0.12f), Mat(l.Id + "_ruban", straw ? l.Accent : new Color(0.12f, 0.09f, 0.07f)));
                        break;
                    }
                }
            }
            if (l.Glasses)
            {
                var k = new MeshKit(2);
                float y = l.Woman ? 0.053f : 0.012f, z = l.Woman ? 0.101f : 0.103f, half = (l.Woman ? 0.078f : 0.081f) * (1f + l.Width);
                foreach (int s in new[] { -1, 1 })
                {
                    k.Sub = 0;
                    k.Torus(new Vector3(s * 0.032f, y, z), Quaternion.Euler(0f, s * 14f, 0f), 0.020f, 0.0022f, 18, 6);
                    k.Cylinder(new Vector3(s * 0.051f, y + 0.004f, z - 0.004f), new Vector3(s * half, y + 0.006f, 0.0f), 0.0018f, 0.0018f, 6);
                    if (l.Shades) { k.Sub = 1; k.Ellipsoid(new Vector3(s * 0.032f, y, z), new Vector3(0.020f, 0.020f, 0.003f), Quaternion.Euler(0f, s * 14f, 0f), 14, 6); }
                }
                k.Sub = 0;
                k.Cylinder(new Vector3(-0.012f, y + 0.004f, z + 0.003f), new Vector3(0.012f, y + 0.004f, z + 0.003f), 0.002f, 0.002f, 6);
                Part(tete, "Lunettes", k, dark, Mat("verres", new Color(0.10f, 0.12f, 0.16f), 0.85f));
            }
        }

        static void BuildClothes(Transform buste, NpcLook l, PilotBodyFbx b)
        {
            var accent = Mat(l.Id + "_accent", l.Accent, 0.15f, true);
            b.NeckAt(out float ny, out float nz, out float nr);
            if (l.Apron && !l.Woman)
            {
                // Pan du tablier : de la taille à mi-cuisse, devant le bassin (la bavette est peinte sur le buste).
                var k = new MeshKit(1);
                const int rows = 9, cols = 13;
                int start = k.V.Count;
                for (int r = 0; r < rows; r++)
                {
                    float y = Mathf.Lerp(-0.36f, 0.10f, r / (rows - 1f));
                    for (int c = 0; c < cols; c++)
                    {
                        float x = Mathf.Lerp(-0.155f, 0.155f, c / (cols - 1f));
                        b.TorsoAt(Mathf.Max(y, -0.04f), out float fr, out _, out _);
                        float z = fr + 0.028f * Smooth(0.10f, 0.02f, y) + 0.006f - 1.6f * x * x + 0.13f * Mathf.Max(0f, 0.02f - y);
                        k.Add(new Vector3(x, y, z), new Vector2(c / (cols - 1f), r / (rows - 1f)));
                    }
                }
                k.GridFaces(start, rows, cols, false);
                Part(buste, "Tablier", k, accent);
            }
            if (l.Scarf)
            {
                var k = new MeshKit();
                k.Torus(new Vector3(0f, ny + 0.004f, nz + 0.004f), Quaternion.Euler(74f, 0f, 0f), nr + 0.012f, 0.027f, 22, 8, 0.95f);
                k.Torus(new Vector3(0f, ny + 0.030f, nz + 0.002f), Quaternion.Euler(84f, 6f, 0f), nr + 0.006f, 0.022f, 22, 8, 0.95f);
                k.RoundBox(new Vector3(0.035f, ny - 0.085f, b.TorsoZ(ny - 0.09f, 0.035f, true) + 0.018f), new Vector3(0.030f, 0.085f, 0.012f), Quaternion.Euler(-14f, 0f, 7f), 4f, 12, 8);
                Part(buste, "Foulard", k, Mat(l.Id + "_foulard", Color.Lerp(l.Accent, new Color(0.9f, 0.85f, 0.75f), 0.15f), 0.08f));
            }
            if (l.Camera)
            {
                var k = new MeshKit(2);
                float z = b.TorsoZ(0.27f, 0f, true) + 0.035f;
                k.RoundBox(new Vector3(0f, 0.27f, z), new Vector3(0.062f, 0.040f, 0.024f), Quaternion.identity, 6f, 14, 8);
                k.Cylinder(new Vector3(0f, 0.267f, z), new Vector3(0f, 0.267f, z + 0.062f), 0.030f, 0.027f, 16);
                foreach (int side in new[] { -1, 1 })
                {
                    var mid = new Vector3(side * 0.075f, 0.42f, b.TorsoZ(0.42f, 0.075f, true) + 0.018f);
                    k.Cylinder(new Vector3(side * 0.058f, 0.295f, z - 0.01f), mid, 0.004f, 0.004f, 6);
                    k.Cylinder(mid, new Vector3(side * (nr + 0.014f), ny + 0.010f, nz), 0.004f, 0.004f, 6);
                }
                k.Sub = 1;
                k.Sphere(new Vector3(0f, 0.267f, z + 0.056f), 0.022f, 12, 8);
                Part(buste, "Appareil", k, Mat("sombre", new Color(0.07f, 0.07f, 0.08f), 0.4f), Mat("verres", new Color(0.10f, 0.12f, 0.16f), 0.85f));
            }
        }

        /// <summary>Chaussures de marche du jeu et bas de pantalon : fixes (les pieds ne bougent pas).</summary>
        static void BuildFeet(Transform corps, NpcLook l, PilotBodyFbx b)
        {
            var style = ClothingStyle.ShoesLow;
            var shoe = Mat(l.Id + "_chaussures", l.Shoes, 0.35f);
            var rubber = Mat("semelle", new Color(0.09f, 0.09f, 0.09f), 0.2f);
            var lace = Mat("lacets", new Color(0.75f, 0.70f, 0.58f), 0.1f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var ank = new Vector3(side * 0.115f, Ankle, i == 0 ? 0.03f : -0.02f);
                var t = Part(corps, "Chaussure" + (i == 0 ? "G" : "D"), PilotRig.BootKit(style), shoe, rubber, lace, shoe, lace);
                t.localPosition = ank;
                t.localRotation = FootYaw(i);
                var hip = new Vector3(side * 0.09f, HipY, 0f);
                var knee = Joint2(hip, ank, b.Thigh, b.Shin, new Vector3(side * 0.15f, 0f, 1f));
                var u = (knee - ank).normalized;
                var k = new MeshKit();
                float r = Mathf.Max(0.062f, b.CuffRadius);
                k.Cylinder(ank + u * 0.035f, ank + u * (b.CuffLength + 0.05f), r + 0.006f, Mathf.Max(0.052f, b.CuffRadius * 0.98f), 16);
                Part(corps, "BasPantalon", k, Mat(l.Id + "_pantalon", l.Trousers, 0.12f));
            }
        }

        static readonly Vector3 StaffGrip = new Vector3(0.34f, 1.16f, 0.24f);

        static void BuildStaff(Transform corps, NpcLook l)
        {
            var k = new MeshKit();
            k.Cylinder(new Vector3(0.36f, 0f, 0.27f), new Vector3(0.33f, 1.62f, 0.225f), 0.016f, 0.013f, 8);
            k.Sphere(new Vector3(0.33f, 1.63f, 0.225f), 0.021f, 10, 6);
            Part(corps, "Baton", k, Mat(l.Id + "_baton", new Color(0.45f, 0.3f, 0.16f), 0.3f));
        }
    }

    public static class NpcFigures
    {
        /// <summary>Construit la figure de chaque ancre de la scène (idempotent par ancre).</summary>
        public static List<NpcFigure> Build()
        {
            var list = new List<NpcFigure>();
            foreach (var anchor in Object.FindObjectsByType<NpcAnchor>())
            {
                if (anchor.transform.Find("Corps") != null) continue;
                list.Add(NpcFigure.Build(anchor));
            }
            return list;
        }
    }
}
