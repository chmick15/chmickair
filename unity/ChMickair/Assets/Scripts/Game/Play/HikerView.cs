using System;
using System.Collections.Generic;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.Rendering;

// Le randonneur à pied : le corps est le PilotRig (tête, veste, pantalon, bottes, bras),
// en pose debout. v33 (V33-SELLETTE-SOL) : il porte le sac qui contient sa voile, et ce sac montre sa sellette : la sellette
// légère réversible retournée EST le sac (sa toile, sa couleur, ses sangles, ses mousquetons) ; une sellette classique (école,
// airbag, cocon, course) est rangée dans un sac de portage assorti (couleur de la sellette, signe du modèle : dôme d'airbag,
// carénage roulé, queue de course). Voir PilotRig.CarryBagKit et l'ADR de la v33. On ajoute une
// casquette (le casque est dans le sac avec la voile) et, selon l'équipement possédé, des bâtons et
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
        Transform _crampSac, _pack, _bag, _straps;
        ClothingStyle _packStyle;
        PilotSex _packSex;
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
        /// <summary>v33 (V33-SIEGE) : place du siège de télésiège où s'asseoir (point de l'assise sous le bassin, +Z vers
        /// l'avant du siège). Nul : pas de siège.</summary>
        public Transform Seat { get; set; }
        /// <summary>v33 : 0 debout … 1 assis sur Seat (on se retourne, on s'assoit ; à l'arrivée, on se relève).</summary>
        public float SeatK { get; set; }
        /// <summary>Hauteur du bassin au-dessus de l'assise (m) : la chair des fesses et le bas de la sellette portée.</summary>
        const float SeatHipAbove = 0.10f;
        /// <summary>Hauteur de l'assise au-dessus du plancher du siège (à quai : le quai), m (ChairliftModel.SeatTopY − 0,63).</summary>
        const float SeatAboveFloor = 0.47f;
        float _seatT;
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
            _rig.ShowHarnessOnFoot = false;  // v33 : la sellette est dans le sac (classique) ou EST le sac (légère)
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
            PlaceStowedGear();
            _rig.ApplyPose(Standing, Vector3.up, Vector3.up);
        }

        /// <summary>Sac porté : un conteneur (SacADos, à l'origine du randonneur, qui passe sur les genoux au télésiège) qui
        /// porte le sac de la sellette équipée (SacPortage), les bâtons et les crampons rangés ; les bretelles (Bretelles) sont
        /// à part, posées sur le buste (elles ne suivent pas le sac sur les genoux).</summary>
        void BuildPack()
        {
            var go = new GameObject("SacADos");
            go.transform.SetParent(transform, false);
            _pack = go.transform;
            _bag = NewMeshChild("SacPortage", _pack);
            _straps = NewMeshChild("Bretelles", transform);
            RebuildPack();
        }

        Transform NewMeshChild(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>();
            return go.transform;
        }

        /// <summary>Refait le sac pour la sellette portée (PilotRig.Styles) et la silhouette (Femme : bretelles) : maillages du
        /// sac et des bretelles, place des bâtons et des crampons rangés.</summary>
        void RebuildPack()
        {
            _packStyle = PilotRig.Styles.Harness;
            _packSex = PilotRig.Sex;
            var bagMats = PilotRig.CarryBagMaterials();
            SetMesh(_bag, PilotRig.CarryBagKit(_packStyle, true), "SacPortage", bagMats);
            _bag.localPosition = PilotRig.CarryBagCentre(_packStyle);
            SetMesh(_straps, PilotRig.CarryStrapsKit(_packStyle), "Bretelles", new[] { bagMats[3], bagMats[2], bagMats[0] });
            PlaceStowedGear();
        }

        static void SetMesh(Transform t, MeshKit k, string name, Material[] mats)
        {
            var mf = t.GetComponent<MeshFilter>();
            var old = mf.sharedMesh;
            var mesh = k.ToMesh();
            mesh.name = name;
            mf.sharedMesh = mesh;
            t.GetComponent<MeshRenderer>().sharedMaterials = mats;
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old);
                else DestroyImmediate(old);
            }
        }

        void OnDestroy()
        {
            foreach (var t in new[] { _bag, _straps, _crampSac })
            {
                var m = t != null ? t.GetComponent<MeshFilter>()?.sharedMesh : null;
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
        }

        /// <summary>Bâtons rangés le long des flancs du sac, crampons sanglés sur son dos (de part et d'autre de la queue de
        /// course, plus bas) : suivent les dimensions du sac porté.</summary>
        void PlaceStowedGear()
        {
            var c = PilotRig.CarryBagCentre(_packStyle);
            var h = PilotRig.CarryBagHalf(_packStyle);
            for (int i = 0; i < 2; i++)
            {
                if (_poleSac[i] == null) continue;
                int side = i == 0 ? -1 : 1;
                _poleSac[i].localPosition = new Vector3(side * (h.x + 0.016f), c.y + h.y + 0.03f, c.z + 0.06f);
            }
            if (_crampSac == null) return;
            bool race = _packStyle == ClothingStyle.HarnessRace;
            float back = c.z - h.z;
            // Sac de portage : crampons bas sur le dos (le signe de la sellette reste visible au-dessus) ; course : de part et
            // d'autre de la pointe de la queue ; légère : sous la sangle de poitrine, entre les cuissardes.
            bool light = _packStyle == ClothingStyle.HarnessLight;
            var cx = race ? 0.13f : light ? 0.065f : 0.075f;
            float cy = race ? c.y - 0.14f : light ? c.y - 0.03f : c.y - 0.12f;
            float w = race ? 0.048f : light ? 0.05f : 0.055f;
            var ks = new MeshKit(2);
            ks.Sub = 0;
            foreach (float x in new[] { -cx, cx })
                ks.Box(new Vector3(x, cy, back - 0.016f), new Vector3(w, 0.10f, 0.004f), Quaternion.identity);
            ks.Sub = 1;
            foreach (float y in new[] { cy - 0.08f, cy + 0.08f })
                foreach (float x in new[] { -cx, cx })
                    ks.Box(new Vector3(x, y, back - 0.021f), new Vector3(w + 0.01f, 0.006f, 0.005f), Quaternion.identity);
            SetMesh(_crampSac, ks, "CramponsSac", _crampSac.GetComponent<MeshRenderer>().sharedMaterials);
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
            // Rangés : deux plaques plates contre la face arrière du sac, sanglées, sans pointes qui dépassent ; le sac
            // (parent) les entraîne. Maillage refait avec le sac (PlaceStowedGear : dimensions du sac porté).
            var sac = new GameObject("CramponsSac");
            sac.transform.SetParent(_pack != null ? _pack : transform, false);
            sac.AddComponent<MeshFilter>();
            var strap = GliderMaterials.Lit("SangleSac", new Color(0.04f, 0.04f, 0.045f), 0.25f, 0f, 2, 8f, 0.8f);
            sac.AddComponent<MeshRenderer>().sharedMaterials = new[] { steel, strap };
            _crampSac = sac.transform;
            PlaceStowedGear();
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
            if (PilotRig.Styles.Harness != _packStyle || PilotRig.Sex != _packSex) RebuildPack();
            if (_straps != null && !_straps.gameObject.activeSelf) _straps.gameObject.SetActive(true);
            // Vélo d'abord : le randonneur s'y pose (position cycliste) ou marche à côté de lui (v22).
            if (Bike != null) Bike.Place(groundPos, headingRad, Riding, speed, dt);
            if (Bike != null && Riding)
            {
                SyncRiding(headingRad);
                return;
            }
            if (Seat != null && SeatK > 0f)
            {
                SyncSeated(groundPos, headingRad, dt);
                return;
            }
            if (_pack != null && _pack.localRotation != Quaternion.identity)
            {
                _pack.localPosition = Vector3.zero;
                _pack.localRotation = Quaternion.identity;
            }
            var rot = Conv.Heading(headingRad);
            // Pente : le corps descend jusqu'à ce que le pied le plus bas touche le sol ; l'autre jambe plie (Leg).
            _groundPos = groundPos;
            _rootDrop = 0f;
            if (GroundY != null)
                for (int i = 0; i < 2; i++)
                {
                    var f = groundPos + rot * new Vector3(i == 0 ? -0.11f : 0.11f, 0f, 0.02f + 0.21f * _amp * Mathf.Sin(_phase + (i == 0 ? 0f : Mathf.PI)));
                    _rootDrop = Mathf.Min(_rootDrop, Mathf.Clamp(PilotRig.SoleHeight(GroundY, f, rot * Vector3.forward, out _) - groundPos.y, -0.28f, 0f));
                }
            transform.SetPositionAndRotation(groundPos + Vector3.up * (RootHeight + _rootDrop), rot);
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
            _rig.DriveLimbs();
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
            _rig.DriveLimbs();
        }

        /// <summary>v33 (V33-SIEGE) : assis sur un siège de télésiège (PilotRig.ApplySeatedPose). Le bassin se pose sur
        /// l'assise de Seat ; le sac (voile pliée dedans) passe du dos aux genoux, posé à plat, mains dessus ; la tête regarde
        /// la pente (vers le bas, et balaie lentement de côté). Transition (SeatK entre 0 et 1) : le randonneur, debout au
        /// point de la simulation, se retourne (première moitié), puis s'assoit (seconde moitié) ; l'inverse à l'arrivée.</summary>
        public void SyncSeated(Vector3 groundPos, float headingRad, float dt)
        {
            if (Seat == null) return;
            if (Gone(_thigh) || Gone(_upper) || Gone(_hand) || Gone(_foot) || Gone(_fore) || Gone(_shin)) BindLimbs();
            if (PilotRig.Styles.Harness != _packStyle || PilotRig.Sex != _packSex) RebuildPack();
            float k = Mathf.Clamp01(SeatK);
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2f));
            float sit = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2f - 1f));
            _seatT += dt;
            // Regard : vers le bas de la pente, balayage lent (±25°, 40 s).
            float yaw = 25f * Mathf.Sin(_seatT * 0.157f) * sit;
            _rig.ApplySeatedPose(new PilotRig.SeatedPose { Sit = sit, LookYaw = yaw, LookPitch = -14f * sit, LapTop = sit > 0f ? LapTop : 0f });
            // Assis, les bretelles quitteraient le buste avec le sac posé sur les genoux : elles sont rangées.
            if (_straps != null && _straps.gameObject.activeSelf == sit > 0.05f) _straps.gameObject.SetActive(sit <= 0.05f);
            var hip = _rig.HipLocal;
            var seatRot = Seat.rotation;
            var standRot = Conv.Heading(headingRad);
            var rot = Quaternion.Slerp(standRot, seatRot, turn);
            var standRoot = groundPos + Vector3.up * RootHeight;
            // Debout devant le siège, au niveau du plancher du siège (à quai : le quai), les pieds devant le bord de l'assise :
            // le bassin glisse en avant et monte (on se lève) ou recule et descend (on s'assoit).
            var front = Seat.position + seatRot * new Vector3(0f, -SeatAboveFloor + RootHeight, 0.40f);
            if (turn > 0f) standRoot = Vector3.Lerp(standRoot, front, turn);
            var seatRoot = Seat.position + seatRot * Vector3.up * SeatHipAbove - rot * hip;
            // Trajet du bassin : d'abord en avant (au-dessus du bord de l'assise), puis vers le haut.
            var root = Vector3.Lerp(standRoot, seatRoot, sit);
            float rise = 1f - sit;
            root.y = Mathf.Lerp(seatRoot.y, standRoot.y, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rise * 1.6f - 0.6f)));
            transform.SetPositionAndRotation(root, rot);
            // Sac sur les genoux (à plat, bretelles vers le randonneur), bâtons et crampons rangés dedans.
            if (_pack != null)
            {
                var lap = Quaternion.Euler(90f, 0f, 0f);
                var packOn = new Vector3(0f, hip.y + 0.085f + PilotRig.CarryBagHalf(_packStyle).z, 0.25f) - lap * PackCentre;
                _pack.localRotation = Quaternion.Slerp(Quaternion.identity, lap, sit);
                _pack.localPosition = Vector3.Lerp(Vector3.zero, packOn, sit);
            }
            bool stowAway = sit > 0.05f;
            _handPoles = false;
            _bootCrampons = false;
            for (int i = 0; i < 2; i++)
            {
                if (_pole[i] != null && _pole[i].gameObject.activeSelf) _pole[i].gameObject.SetActive(false);
                bool stowed = HasPoles && !stowAway;
                if (_poleSac[i] != null && _poleSac[i].gameObject.activeSelf != stowed) _poleSac[i].gameObject.SetActive(stowed);
                if (_crampFoot[i] != null && _crampFoot[i].gameObject.activeSelf) _crampFoot[i].gameObject.SetActive(false);
            }
            bool packCramp = HasCrampons && !stowAway;
            if (_crampSac != null && _crampSac.gameObject.activeSelf != packCramp) _crampSac.gameObject.SetActive(packCramp);
            if (_paper != null && _paper.gameObject.activeSelf) _paper.gameObject.SetActive(false);
        }

        /// <summary>Centre du sac à dos dans son repère (BuildPack) et hauteur de son dessus posé à plat sur les cuisses, au-dessus
        /// du bassin (m) : cuisse (≈ 0,085) + épaisseur du sac (0,22).</summary>
        Vector3 PackCentre => PilotRig.CarryBagCentre(_packStyle);
        float LapTop => 0.085f + 2f * PilotRig.CarryBagHalf(_packStyle).z;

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
            var hip = _rig.HipJoint(i, new Vector3(i == 0 ? -0.095f : 0.095f, HipHeight, 0f));
            // Le pied est posé sur la pédale (la cheville est un peu au-dessus de la semelle).
            var ankleLocal = transform.InverseTransformPoint(Bike.PedalWorld(i) + Vector3.up * _rig.FbxAnkleHeight);
            var knee = Solve(hip, ankleLocal, _rig.ThighLen, _rig.ShinLen, Vector3.forward, out var ankle);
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
            var shoulder = _rig.ShoulderJoint(i, new Vector3(side * 0.22f, 0.87f, -0.12f));
            var wrist = transform.InverseTransformPoint(Bike.GripWorld(i));
            var elbow = Solve(shoulder, wrist, _rig.UpperArmLen, _rig.ForearmLen, new Vector3(side * 0.4f, 0f, -1f), out var end);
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

        Vector3 _groundPos;
        float _rootDrop;
        /// <summary>Cheville au sol (repère du rig) : semelle à FeetLocalY, plus la hauteur de cheville du corps affiché.</summary>
        float FootOnGround => PilotRig.FeetLocalY + _rig.FbxAnkleHeight;

        void Leg(int i)
        {
            if (_thigh[i] == null || _shin[i] == null || _foot[i] == null) return;
            float side = i == 0 ? -1f : 1f;
            float a = _phase + (i == 0 ? 0f : Mathf.PI);
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            var hip = _rig.HipJoint(i, new Vector3(side * 0.095f, 0.27f, 0f));
            var target = new Vector3(side * 0.11f, FootOnGround + 0.07f * _amp * Mathf.Max(0f, c), 0.02f + 0.21f * _amp * s);
            float tilt = 0f;
            if (GroundY != null)
            {
                var w = transform.TransformPoint(new Vector3(target.x, 0f, target.z));
                var f = transform.forward;
                target.y += Mathf.Clamp(PilotRig.SoleHeight(GroundY, w, f, out tilt) - _groundPos.y, -0.32f, 0.32f) - _rootDrop;
            }
            var knee = Solve(hip, target, _rig.ThighLen, _rig.ShinLen, Vector3.forward, out var ankle);
            Place(_thigh[i], hip, knee, Vector3.forward);
            Place(_shin[i], knee, ankle, Vector3.forward);
            _foot[i].localPosition = ankle;
            _foot[i].localRotation = Quaternion.Euler(-tilt, 0f, 0f);   // la semelle suit la pente
        }

        void Arm(int i)
        {
            if (_upper[i] == null || _fore[i] == null || _hand[i] == null) return;
            float side = i == 0 ? -1f : 1f;
            // Les bras balancent à contre-temps des jambes du même côté ; le bâton suit le bras (planté derrière quand la main est devant).
            float a = _phase + (i == 0 ? Mathf.PI : 0f);
            var shoulder = _rig.ShoulderJoint(i, new Vector3(side * 0.172f, 0.732f, -0.012f));
            var wrist = shoulder + new Vector3(side * 0.05f, -0.955f * (_rig.UpperArmLen + _rig.ForearmLen), 0.03f + 0.19f * _amp * Mathf.Sin(a));
            var rot = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            // Carte : chaque main tient un bord de la carte (poignet à hauteur de poitrine, doigts vers le centre).
            if (_mapK > 0f)
            {
                var mapWrist = new Vector3(side * 0.20f, PaperCenter.y - 0.02f, PaperCenter.z - 0.06f);
                var mapRot = Quaternion.LookRotation(Vector3.right * -side, Vector3.up);
                wrist = Vector3.Lerp(wrist, mapWrist, _mapK);
                rot = Quaternion.Slerp(rot, mapRot, _mapK);
            }
            // Vélo poussé (il est à droite) : la main droite tient sa poignée gauche.
            if (i == 1 && Bike != null)
            {
                var grip = transform.InverseTransformPoint(Bike.GripWorld(0));
                if ((grip - shoulder).magnitude < 1.15f * (_rig.UpperArmLen + _rig.ForearmLen)) { wrist = grip; rot = Quaternion.LookRotation(Vector3.forward, Vector3.up); }
            }
            var elbow = Solve(shoulder, wrist, _rig.UpperArmLen, _rig.ForearmLen, new Vector3(side, 0f, -0.6f), out var end);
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
