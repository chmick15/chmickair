using System;
using System.Collections.Generic;
using ChMickair.Game.Glider;
using UnityEngine;
using UnityEngine.Rendering;

// Le randonneur à pied : le corps est le PilotRig (tête, veste, pantalon, bottes, bras),
// en pose debout ; il porte sa sellette (sangles, coque et dossier de sa couleur, v25) sans le cockpit ni le barreau, on ajoute un
// sac à dos, une casquette (le casque est dans le sac avec la voile) et, selon l'équipement possédé, des bâtons et
// des crampons. Bâtons : dans les mains seulement en marche sur pente raide (≥ 15°) ; sinon attachés au sac, et
// absents si non achetés. Crampons : aux chaussures seulement sur neige ou pente très raide (≥ 30°) ; sinon sur le
// sac, absents si non achetés. Avec la carte (touche M) ouverte, le randonneur s'arrête et tient une carte papier
// dépliée devant lui. La marche est animée par une petite cinématique IK (jambes et bras opposés) ; l'amplitude et
// la cadence suivent la vitesse de la simulation (Walker.Speed).
namespace ChMickair.Game.Play
{
    public sealed class HikerView : MonoBehaviour
    {
        /// <summary>Hauteur de la racine au-dessus du sol (m) : semelles posées sur le sol (0,66 m laissait les pieds
        /// s'enfoncer de 4 cm, pointes des crampons comprises).</summary>
        public const float RootHeight = 0.70f;
        /// <summary>Longueur d'un pas (m) ; un cycle complet = deux pas.</summary>
        const float StepLength = 0.65f;
        /// <summary>Longueur d'un bâton (m), de la main au sol.</summary>
        const float PoleLength = 0.92f;
        /// <summary>Pente (°) à partir de laquelle les bâtons sortent en marche, et pente (°) des crampons hors neige.</summary>
        public const float PoleSlopeDeg = 15f, CramponSlopeDeg = 30f;
        /// <summary>Longueur de la mesure de pente (m) : de part et d'autre de la position, le long du cap.</summary>
        const float SlopeProbe = 0.5f;

        /// <summary>Pièces cachées à pied. La sellette se porte à pied (v25 : sangles, coque et dossier, couleur du modèle) ; seuls
        /// le cockpit et le barreau restent des pièces assises.</summary>
        static readonly string[] HiddenParts = { "Cockpit", "Speedbar" };

        PilotRig _rig;
        readonly Transform[] _upper = new Transform[2], _fore = new Transform[2], _hand = new Transform[2];
        readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
        /// <summary>Bâtons dans les mains (enfants des mains) et rangés sur le sac.</summary>
        readonly Transform[] _pole = new Transform[2], _poleSac = new Transform[2];
        /// <summary>Crampons sous les chaussures (enfants des pieds) et rangés sur le sac.</summary>
        readonly Transform[] _crampFoot = new Transform[2];
        Transform _crampSac, _pack;
        Transform _paper;
        float _phase, _amp, _mapK;
        bool _handPoles, _bootCrampons;
        static readonly GliderPose Standing = new GliderPose { Standing = true };
        static Texture2D _mapTex;

        /// <summary>Dernier randonneur créé : HikeFlyGame y pose, à chaque image, l'équipement possédé et le relief.</summary>
        public static HikerView Current { get; private set; }
        /// <summary>Le randonneur possède des bâtons de marche (inventaire « poles ») : ils sortent en pente raide, sinon
        /// restent attachés au sac. Faux : pas de bâtons du tout.</summary>
        public bool HasPoles { get; set; }
        /// <summary>Le randonneur possède des crampons (inventaire « crampons ») : ils se chaussent sur neige ou pente très
        /// raide, sinon restent attachés au sac. Faux : pas de crampons du tout.</summary>
        public bool HasCrampons { get; set; }
        /// <summary>Hauteur du sol (repère Unity) au point (x, z) : pente et neige. Nul : sol plat à y = 0.</summary>
        public Func<float, float, float> GroundY { get; set; }
        /// <summary>Carte ouverte (touche M, à pied) : le randonneur tient la carte devant lui, les bâtons sont rangés.</summary>
        public bool MapOpen { get; set; }
        /// <summary>Vélo (v22) : le randonneur le pousse à côté de lui, ou le monte (roulant). Vélo posé (v24) : nul, il reste sur place.</summary>
        public BikeView Bike { get; set; }
        /// <summary>Sur le vélo, roulant : position cycliste (assis sur la selle, pieds sur les pédales, mains au guidon).</summary>
        public bool Riding { get; set; }
        /// <summary>Penchée vers l'avant sur le vélo (°) et hauteur du bassin au-dessus de la racine (m, repère du randonneur).
        /// v26 : 0,36 m, la hauteur du rig à pied (ThighL, Torso) ; l'ancienne valeur (0,27 m) décalait le bassin de 9 cm.</summary>
        const float RideLeanDeg = 32f, HipHeight = 0.36f;

        /// <summary>Crée le randonneur (racine de scène, sans parent).</summary>
        public static HikerView Create()
        {
            var go = new GameObject("Randonneur");
            var v = go.AddComponent<HikerView>();
            v.Build();
            Current = v;
            return v;
        }

        void Build()
        {
            _rig = gameObject.AddComponent<PilotRig>();
            _rig.Hiker = true;               // pas de cockpit, de radio ni de casque : une casquette
            _rig.ShowHarnessOnFoot = true;   // v25 : la sellette portée se voit sous le sac
            _rig.ShowBrakeHandles = false;   // à pied, la voile est rangée : aucune poignée ni élévateur en main
            _rig.Build(new WingShape());
            foreach (var n in HiddenParts)
            {
                var t = transform.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
            BuildPack();
            BindLimbs();
            BuildPoles();
            BuildCrampons();
            BuildPaper();
            _rig.ApplyPose(Standing, Vector3.up, Vector3.up);
        }

        void BuildPack()
        {
            var go = new GameObject("SacADos");
            go.transform.SetParent(transform, false);
            _pack = go.transform;
            var k = new MeshKit(1);
            // Sac de randonnée (≈ 35 L) posé sur le dos, entre les épaules et les hanches.
            k.RoundBox(new Vector3(0f, 0.50f, -0.25f), new Vector3(0.19f, 0.23f, 0.11f), Quaternion.identity, 4f);
            var mesh = k.ToMesh();
            mesh.name = "SacADos";
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial =
                GliderMaterials.Lit("SacADos", new Color(0.16f, 0.30f, 0.20f), 0.15f, 0f, 5, 3f, 0.8f);
        }

        /// <summary>Bâtons de marche : tige en aluminium, poignée et embout caoutchouc. Deux jeux de transformations :
        /// dans chaque main (ils suivent le poignet, leur inclinaison alterne avec la marche, voir Arm) et rangés sur le
        /// sac à dos (même maillage, plus court, attachés le long de l'épaule gauche et droite).</summary>
        void BuildPoles()
        {
            var shaft = GliderMaterials.Lit("Baton", new Color(0.55f, 0.56f, 0.58f), 0.55f, 0.6f);
            var grip = GliderMaterials.Lit("BatonGrip", new Color(0.12f, 0.12f, 0.13f), 0.25f);
            var tip = GliderMaterials.Lit("BatonTip", new Color(0.05f, 0.05f, 0.05f), 0.2f);
            var k = new MeshKit(3);
            k.Sub = 0;
            k.Cylinder(new Vector3(0f, 0f, 0.02f), new Vector3(0f, 0f, PoleLength - 0.02f), 0.0065f, 0.0055f, 10);
            k.Sub = 1;
            k.Cylinder(new Vector3(0f, 0f, -0.02f), new Vector3(0f, 0f, 0.13f), 0.013f, 0.0105f, 12);
            k.Sub = 2;
            k.Cylinder(new Vector3(0f, 0f, PoleLength - 0.035f), new Vector3(0f, 0f, PoleLength), 0.0055f, 0.0042f, 10);
            var mesh = k.ToMesh();
            mesh.name = "Baton";
            var mats = new[] { shaft, grip, tip };
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "L" : "R";
                int side = i == 0 ? -1 : 1;
                var go = new GameObject("Baton" + s);
                go.transform.SetParent(_hand[i] != null ? _hand[i] : transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                _pole[i] = go.transform;
                // Rangé : le bâton (poignée en haut) descend le long de l'épaule, pointe vers le bas et un peu vers l'arrière.
                var stowed = new GameObject("BatonSac" + s);
                stowed.transform.SetParent(_pack != null ? _pack : transform, false);
                stowed.transform.localPosition = new Vector3(side * 0.205f, 0.76f, -0.20f);
                stowed.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.95f, -0.30f).normalized, Vector3.up);
                stowed.transform.localScale = new Vector3(1f, 1f, 0.62f);
                stowed.AddComponent<MeshFilter>().sharedMesh = mesh;
                stowed.AddComponent<MeshRenderer>().sharedMaterials = mats;
                _poleSac[i] = stowed.transform;
            }
        }

        /// <summary>Crampons : plaque d'acier et douze pointes sous chaque chaussure (enfant du pied) ; et une paire
        /// accrochée au bas du sac, pour le rangement.</summary>
        void BuildCrampons()
        {
            var steel = GliderMaterials.Lit("Crampon", new Color(0.46f, 0.48f, 0.52f), 0.6f, 0.9f);
            // Pied (repère pied : origine à la cheville, +Z vers la pointe, sous la semelle à y ≈ −0,09).
            var kf = new MeshKit(1);
            kf.Box(new Vector3(0f, -0.098f, 0.06f), new Vector3(0.042f, 0.0035f, 0.105f), Quaternion.identity);
            for (int r = 0; r < 4; r++)
                foreach (float x in new[] { -0.034f, 0.034f })
                {
                    float z = -0.01f + r * 0.035f;
                    kf.Cylinder(new Vector3(x, -0.100f, z), new Vector3(x, -0.128f, z), 0.0030f, 0.0010f, 6);
                }
            var footMesh = kf.ToMesh();
            footMesh.name = "CramponsPied";
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Crampons" + (i == 0 ? "L" : "R"));
                go.transform.SetParent(_foot[i] != null ? _foot[i] : transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = footMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = steel;
                _crampFoot[i] = go.transform;
            }
            // Rangés : deux plaques plates contre la face arrière du sac (centrées, sanglées), sans pointes qui
            // dépassent ; le sac (parent) les entraîne. Face arrière du sac : z = −0,36 m.
            var ks = new MeshKit(2);
            ks.Sub = 0;
            foreach (float x in new[] { -0.07f, 0.07f })
                ks.Box(new Vector3(x, 0.50f, -0.366f), new Vector3(0.058f, 0.10f, 0.004f), Quaternion.identity);
            ks.Sub = 1;
            foreach (float y in new[] { 0.42f, 0.58f })
                ks.Box(new Vector3(0f, y, -0.370f), new Vector3(0.13f, 0.006f, 0.005f), Quaternion.identity);
            var sacMesh = ks.ToMesh();
            sacMesh.name = "CramponsSac";
            var sac = new GameObject("CramponsSac");
            sac.transform.SetParent(_pack != null ? _pack : transform, false);
            sac.AddComponent<MeshFilter>().sharedMesh = sacMesh;
            var strap = GliderMaterials.Lit("SangleSac", new Color(0.04f, 0.04f, 0.045f), 0.25f, 0f, 2, 8f, 0.8f);
            sac.AddComponent<MeshRenderer>().sharedMaterials = new[] { steel, strap };
            _crampSac = sac.transform;
        }

        /// <summary>Carte papier dépliée (quadrilatère double face, texture de carte procédurale).</summary>
        void BuildPaper()
        {
            var go = new GameObject("Carte");
            go.transform.SetParent(transform, false);
            const float hw = 0.22f, hh = 0.155f;
            var k = new MeshKit(1);
            int a = k.Add(new Vector3(-hw, -hh, 0f), new Vector2(0f, 0f));
            int b = k.Add(new Vector3(hw, -hh, 0f), new Vector2(1f, 0f));
            int c = k.Add(new Vector3(hw, hh, 0f), new Vector2(1f, 1f));
            int d = k.Add(new Vector3(-hw, hh, 0f), new Vector2(0f, 1f));
            k.Quad(a, b, c, d);
            var mesh = k.ToMesh();
            mesh.name = "Carte";
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GliderMaterials.Textured("HikerMap", MapTexture(), 0.12f, true);
            go.transform.localPosition = PaperCenter;
            go.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            go.SetActive(false);
            _paper = go.transform;
        }

        static readonly Vector3 PaperCenter = new Vector3(0f, 0.63f, 0.42f);

        /// <summary>Carte procédurale : fond papier, courbes de niveau, forêts, rivière et sentier en pointillés.</summary>
        static Texture2D MapTexture()
        {
            if (_mapTex != null) return _mapTex;
            const int w = 256, h = 180;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            var paper = new Color(0.93f, 0.90f, 0.79f);
            var green = new Color(0.72f, 0.82f, 0.60f);
            var brown = new Color(0.62f, 0.46f, 0.32f);
            var water = new Color(0.50f, 0.70f, 0.88f);
            var trail = new Color(0.82f, 0.12f, 0.10f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                float f = Mathf.PerlinNoise(u * 3.1f + 0.7f, v * 2.3f + 0.2f) * 0.75f + Mathf.PerlinNoise(u * 11f, v * 11f) * 0.25f;
                var c = Color.Lerp(paper, green, Mathf.SmoothStep(0.46f, 0.6f, f));
                float ct = Mathf.Abs(Mathf.Repeat(f * 13f, 1f) - 0.5f);
                if (ct < 0.035f) c = Color.Lerp(c, brown, 0.85f);
                float rv = Mathf.Abs(v - (0.52f + 0.16f * Mathf.Sin(u * 7.5f)));
                if (rv < 0.012f) c = water;
                float tr = Mathf.Abs(v - (0.22f + 0.55f * u * u));
                if (tr < 0.009f && (x / 5) % 2 == 0) c = trail;
                px[y * w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            _mapTex = tex;
            return tex;
        }

        /// <summary>Place le randonneur au sol (pos = point au sol, repère Unity) et anime la marche.</summary>
        public void Sync(Vector3 groundPos, float headingRad, float speed, float dt)
        {
            if (Gone(_thigh) || Gone(_upper) || Gone(_hand) || Gone(_foot) || Gone(_fore) || Gone(_shin)) BindLimbs();
            // Vélo d'abord : le randonneur s'y pose (position cycliste) ou marche à côté de lui (v22).
            if (Bike != null) Bike.Place(groundPos, headingRad, Riding, speed, dt);
            if (Bike != null && Riding)
            {
                SyncRiding(headingRad);
                return;
            }
            var rot = Conv.Heading(headingRad);
            transform.SetPositionAndRotation(groundPos + Vector3.up * RootHeight, rot);
            _rig.ApplyPose(Standing, Vector3.up, Vector3.up);
            float target = Mathf.Clamp01(speed / 0.9f);
            _amp = Mathf.MoveTowards(_amp, target, dt * 4f);
            _phase += 2f * Mathf.PI * speed * dt / (2f * StepLength);
            _phase = Mathf.Repeat(_phase, 2f * Mathf.PI);
            // Carte : les mains rejoignent la carte en ~0,3 s (ou la quittent).
            _mapK = Mathf.MoveTowards(_mapK, MapOpen ? 1f : 0f, dt * 3.5f);
            if (_paper != null) _paper.gameObject.SetActive(_mapK > 0.001f);
            UpdateGear(groundPos, rot * Vector3.forward, speed);
            for (int i = 0; i < 2; i++) Leg(i);
            for (int i = 0; i < 2; i++) Arm(i);
        }

        /// <summary>Position cycliste : le bassin posé sur la selle, le buste penché vers le guidon ; pieds sur les pédales,
        /// mains sur les poignées (IK, repère du randonneur). Les bâtons et les crampons sont rangés.</summary>
        void SyncRiding(float headingRad)
        {
            var lean = Conv.Heading(headingRad) * Quaternion.Euler(RideLeanDeg, 0f, 0f);
            var hip = Bike.SeatWorld() + Vector3.up * 0.06f;
            transform.SetPositionAndRotation(hip - lean * new Vector3(0f, HipHeight, 0f), lean);
            _rig.ApplyPose(Standing, Vector3.up, Vector3.up);
            _handPoles = false;
            _bootCrampons = false;
            for (int i = 0; i < 2; i++)
            {
                if (_pole[i] != null && _pole[i].gameObject.activeSelf) _pole[i].gameObject.SetActive(false);
                if (_poleSac[i] != null && _poleSac[i].gameObject.activeSelf) _poleSac[i].gameObject.SetActive(false);
                if (_crampFoot[i] != null && _crampFoot[i].gameObject.activeSelf) _crampFoot[i].gameObject.SetActive(false);
            }
            if (_crampSac != null && _crampSac.gameObject.activeSelf) _crampSac.gameObject.SetActive(false);
            for (int i = 0; i < 2; i++) RideLeg(i);
            for (int i = 0; i < 2; i++) RideArm(i);
        }

        /// <summary>Retrouve les membres du randonneur (bras, mains, cuisses, pieds) sous la racine. Le rig les reconstruit quand
        /// sa forme change (PilotRig.Refit, équipement) : les anciennes pièces sont détruites, d'où ce nouveau repérage.</summary>
        void BindLimbs()
        {
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "L" : "R";
                _upper[i] = transform.Find("UpperArm" + s);
                _fore[i] = transform.Find("Forearm" + s);
                _hand[i] = transform.Find("Hand" + s);
                _thigh[i] = transform.Find("Thigh" + s);
                _shin[i] = transform.Find("Shin" + s);
                _foot[i] = transform.Find("Foot" + s);
            }
        }

        /// <summary>Vrai si une des deux pièces d'un membre n'existe plus (détruite par un refit du rig).</summary>
        static bool Gone(Transform[] parts) => parts[0] == null || parts[1] == null;

        void RideLeg(int i)
        {
            if (_thigh[i] == null || _shin[i] == null || _foot[i] == null) return;
            var hip = new Vector3(i == 0 ? -0.095f : 0.095f, HipHeight, 0f);
            // Le pied est posé sur la pédale (la cheville est un peu au-dessus de la semelle).
            var ankleLocal = transform.InverseTransformPoint(Bike.PedalWorld(i) + Vector3.up * 0.075f);
            var knee = Solve(hip, ankleLocal, 0.44f, 0.44f, Vector3.forward, out var ankle);
            Place(_thigh[i], hip, knee, Vector3.forward);
            Place(_shin[i], knee, ankle, Vector3.forward);
            _foot[i].localPosition = ankle;
            _foot[i].localRotation = Quaternion.identity;
        }

        void RideArm(int i)
        {
            if (_upper[i] == null || _fore[i] == null || _hand[i] == null) return;
            float side = i == 0 ? -1f : 1f;
            // Épaule : le même point que le rig (UpperArmL/R à pied : ±0,22 ; 0,87 ; −0,12 dans le repère du randonneur).
            var shoulder = new Vector3(side * 0.22f, 0.87f, -0.12f);
            var wrist = transform.InverseTransformPoint(Bike.GripWorld(i));
            var elbow = Solve(shoulder, wrist, 0.30f, 0.27f, new Vector3(side * 0.4f, 0f, -1f), out var end);
            Place(_upper[i], shoulder, elbow, Vector3.forward);
            Place(_fore[i], elbow, end, Vector3.forward);
            _hand[i].localPosition = end;
            _hand[i].localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        }

        /// <summary>Pente (°) le long du cap, en valeur absolue : sol mesuré de part et d'autre de la position.</summary>
        float SlopeDeg(Vector3 p, Vector3 fwd)
        {
            if (GroundY == null) return 0f;
            var a = p - fwd * SlopeProbe;
            var b = p + fwd * SlopeProbe;
            float dh = GroundY(b.x, b.z) - GroundY(a.x, a.z);
            return Mathf.Atan2(Mathf.Abs(dh), 2f * SlopeProbe) * Mathf.Rad2Deg;
        }

        /// <summary>Bâtons et crampons : selon l'équipement possédé, la pente et la neige. En marche sur pente raide, les
        /// bâtons sont dans les mains ; les crampons se chaussent sur neige ou pente très raide. Le reste est rangé sur le sac.</summary>
        void UpdateGear(Vector3 groundPos, Vector3 fwd, float speed)
        {
            float slope = SlopeDeg(groundPos, fwd);
            float ground = GroundY != null ? GroundY(groundPos.x, groundPos.z) : groundPos.y;
            bool onSnow = ground > ChMickair.Sim.Walker.SnowLine - 40f;
            _handPoles = HasPoles && speed > 0.05f && slope >= PoleSlopeDeg && _mapK < 0.5f;
            _bootCrampons = HasCrampons && (onSnow || slope >= CramponSlopeDeg);
            for (int i = 0; i < 2; i++)
            {
                if (_pole[i] != null && _pole[i].gameObject.activeSelf != _handPoles) _pole[i].gameObject.SetActive(_handPoles);
                bool stowed = HasPoles && !_handPoles;
                if (_poleSac[i] != null && _poleSac[i].gameObject.activeSelf != stowed) _poleSac[i].gameObject.SetActive(stowed);
                if (_crampFoot[i] != null && _crampFoot[i].gameObject.activeSelf != _bootCrampons) _crampFoot[i].gameObject.SetActive(_bootCrampons);
            }
            bool packCramp = HasCrampons && !_bootCrampons;
            if (_crampSac != null && _crampSac.gameObject.activeSelf != packCramp) _crampSac.gameObject.SetActive(packCramp);
        }

        /// <summary>Vue 1re personne : la tête du pilote ne se voit plus (son ombre reste).</summary>
        public void SetFirstPerson(bool on)
        {
            foreach (var r in _rig.HeadRenderers)
                if (r != null) r.shadowCastingMode = on ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        /// <summary>Position et orientation des yeux (repère monde).</summary>
        public void Eye(out Vector3 pos, out Quaternion rot) => _rig.EyeWorld(out pos, out rot);

        void Leg(int i)
        {
            if (_thigh[i] == null || _shin[i] == null || _foot[i] == null) return;
            float side = i == 0 ? -1f : 1f;
            float a = _phase + (i == 0 ? 0f : Mathf.PI);
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            var hip = new Vector3(side * 0.095f, 0.27f, 0f);
            var target = new Vector3(side * 0.11f, -0.865f + 0.05f * _amp * Mathf.Max(0f, c), 0.03f + 0.13f * _amp * s);
            var knee = Solve(hip, target, 0.44f, 0.44f, Vector3.forward, out var ankle);
            Place(_thigh[i], hip, knee, Vector3.forward);
            Place(_shin[i], knee, ankle, Vector3.forward);
            _foot[i].localPosition = ankle;
            _foot[i].localRotation = Quaternion.identity;
        }

        void Arm(int i)
        {
            if (_upper[i] == null || _fore[i] == null || _hand[i] == null) return;
            float side = i == 0 ? -1f : 1f;
            // Les bras balancent à contre-temps des jambes du même côté ; le bâton suit le bras (planté derrière quand la main est devant).
            float a = _phase + (i == 0 ? Mathf.PI : 0f);
            var shoulder = new Vector3(side * 0.172f, 0.732f, -0.012f);
            var wrist = shoulder + new Vector3(side * 0.02f, -0.50f, 0.12f * _amp * Mathf.Sin(a));
            var rot = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            // Carte : chaque main tient un bord de la carte (poignet à hauteur de poitrine, doigts vers le centre).
            if (_mapK > 0f)
            {
                var mapWrist = new Vector3(side * 0.20f, PaperCenter.y - 0.02f, PaperCenter.z - 0.06f);
                var mapRot = Quaternion.LookRotation(Vector3.right * -side, Vector3.up);
                wrist = Vector3.Lerp(wrist, mapWrist, _mapK);
                rot = Quaternion.Slerp(rot, mapRot, _mapK);
            }
            var elbow = Solve(shoulder, wrist, 0.30f, 0.27f, new Vector3(side, 0f, -0.6f), out var end);
            Place(_upper[i], shoulder, elbow, Vector3.forward);
            Place(_fore[i], elbow, end, Vector3.forward);
            _hand[i].localPosition = end;
            _hand[i].localRotation = rot;
            if (_pole[i] != null && _handPoles)
            {
                // Inclinaison : 14° vers l'arrière au repos, plus quand la main est devant (le bout se plante derrière).
                _pole[i].localRotation = Quaternion.Euler(14f + 12f * _amp * Mathf.Sin(a), 0f, 0f);
            }
        }

        /// <summary>IK à deux segments : renvoie le coude (ou genou) ; `end` = extrémité atteignable.</summary>
        static Vector3 Solve(Vector3 a, Vector3 target, float l1, float l2, Vector3 pole, out Vector3 end)
        {
            var d = target - a;
            float len = Mathf.Clamp(d.magnitude, 1e-3f, (l1 + l2) * 0.999f);
            var dir = d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.down;
            float cosA = Mathf.Clamp((l1 * l1 + len * len - l2 * l2) / (2f * l1 * len), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            var bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.right);
            bend.Normalize();
            end = a + dir * len;
            return a + (dir * cosA + bend * sinA) * l1;
        }

        static void Place(Transform t, Vector3 from, Vector3 to, Vector3 upHint)
        {
            t.localPosition = from;
            var f = to - from;
            t.localRotation = f.sqrMagnitude > 1e-10f ? Quaternion.LookRotation(f, upHint) : Quaternion.identity;
        }
    }
}
