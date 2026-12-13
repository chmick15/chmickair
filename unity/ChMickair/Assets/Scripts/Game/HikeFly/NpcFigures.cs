using System.Collections.Generic;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;
using SN = System.Numerics;

// Les personnages (Lucie, Marcel, Anna, Théo, Julien) : figures humaines à tête, visage, cheveux et tenue propre.
//
// Explication
// -----------
// La scène ne porte qu'une ancre par personnage (NpcAnchor, à la position de la simulation, avec le collider
// de la simulation). À l'exécution, NpcFigures.Build construit la figure dans l'ancre (maillages procéduraux,
// comme le pilote de parapente) : jambes, buste, bras, tête, visage, cheveux, et ce qui distingue chacun
// (tablier de boutique, chapeau, bâton et barbe de berger, polaire et bonnet de gardienne).
// Animation d'attente (Animate) : respiration du buste, légère oscillation du poids, regard vers le joueur
// quand il approche (la tête tourne, puis le corps se tourne vers lui), regard qui balaie les environs sinon.
// v33 : repère « quête à faire » — un petit losange doré au-dessus de la tête, qui tourne doucement, visible à 150 m
// au plus (Quest). Il ne s'allume que si HikeFlyGame indique une mission ou un défi à faire avec ce personnage.
namespace ChMickair.Game.HikeFly
{
    public sealed class NpcFigure
    {
        public readonly string Id;
        readonly Transform _corps, _buste, _tete, _repere;
        readonly float _phase;
        float _headYaw, _headPitch, _bodyYaw;
        bool _markerShown;

        const float LookRadius = 14f, TurnRadius = 9f;
        /// <summary>Distance (m) à laquelle le repère « quête à faire » reste visible.</summary>
        public const float QuestMarkerRangeM = 150f;
        /// <summary>Hauteur du repère au-dessus du sol (m), au-dessus de la tête.</summary>
        const float QuestMarkerY = 2.35f;

        /// <summary>Une mission ou un défi reste à faire avec ce personnage (HikeFlyGame, par Sim Npcs.HasOpenQuest).</summary>
        public bool Quest;

        NpcFigure(string id, Transform corps, Transform buste, Transform tete, Transform repere)
        {
            Id = id;
            _corps = corps;
            _buste = buste;
            _tete = tete;
            _repere = repere;
            _phase = (id.Length * 0.37f) % 3f;
        }

        public static NpcFigure Build(NpcAnchor anchor)
        {
            var look = NpcLooks.For(anchor.Id);
            var root = anchor.transform;
            var corps = new GameObject("Corps").transform;
            corps.SetParent(root, false);
            var buste = new GameObject("Buste").transform;
            buste.SetParent(corps, false);
            buste.localPosition = new Vector3(0f, 0.95f, 0f);
            var tete = new GameObject("Tete").transform;
            tete.SetParent(corps, false);
            tete.localPosition = new Vector3(0f, 1.5f, 0f);

            BuildLegs(corps, look);
            BuildTorso(buste, look);
            BuildArms(buste, look);
            BuildHead(tete, look);
            if (look.Staff) BuildStaff(corps, look);
            var repere = BuildQuestMarker(root);
            return new NpcFigure(anchor.Id, corps, buste, tete, repere);
        }

        /// <summary>Repère « quête à faire » (v33) : un losange doré, procédural, masqué tant qu'il n'y a rien à faire.</summary>
        static Transform BuildQuestMarker(Transform root)
        {
            var go = new GameObject("RepereQuete");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, QuestMarkerY, 0f);
            var k = new MeshKit();
            k.Ellipsoid(new Vector3(0f, 0.12f, 0f), new Vector3(0.11f, 0.15f, 0.11f), Quaternion.identity, 6, 4);
            k.Ellipsoid(new Vector3(0f, -0.12f, 0f), new Vector3(0.11f, 0.15f, 0.11f), Quaternion.Euler(180f, 0f, 0f), 6, 4);
            var gold = Mat("repere_quete", new Color(1f, 0.8f, 0.22f), 0.7f);
            go.AddComponent<MeshFilter>().sharedMesh = k.ToMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = gold;
            go.SetActive(false);
            return go.transform;
        }

        /// <summary>Animation d'attente. `player` : position du joueur (Unity), `t` : temps (s), `dt` : pas de l'image.</summary>
        public void Animate(Vector3 player, float t, float dt)
        {
            AnimateQuestMarker(player, t, dt);
            // Respiration : le buste s'élargit et se soulève très légèrement.
            float breath = Mathf.Sin((t + _phase) * Mathf.PI * 2f * 0.22f);
            _buste.localScale = new Vector3(1f, 1f + 0.007f * breath, 1f + 0.012f * breath);
            Vector3 from = _corps.position;
            Vector3 d = player - from;
            d.y = 0f;
            float dist = d.magnitude;
            float targetHead = 0f, targetPitch = Mathf.Sin((t + _phase) * 0.31f) * 4f;
            float targetBody = 0f;   // sans personne à proximité, le corps reprend sa place
            if (dist < LookRadius && dist > 0.01f)
            {
                // Angle du joueur dans le repère de la figure.
                Vector3 local = _corps.InverseTransformDirection(d / dist);
                float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                float proximity = Mathf.InverseLerp(LookRadius, TurnRadius, dist);   // 0 loin … 1 près
                targetHead = Mathf.Clamp(yaw, -70f, 70f) * Mathf.Clamp01(proximity + 0.3f);
                targetPitch = -6f;
                if (dist < TurnRadius) targetBody = _bodyYaw + yaw;
            }
            else
            {
                // Regard qui balaie les environs.
                targetHead = Mathf.Sin((t + _phase) * 0.23f) * 18f;
            }
            float k = 1f - Mathf.Exp(-4f * dt);
            _headYaw = Mathf.Lerp(_headYaw, targetHead, k);
            _headPitch = Mathf.Lerp(_headPitch, targetPitch, k);
            _bodyYaw = Mathf.LerpAngle(_bodyYaw, targetBody, 1f - Mathf.Exp(-1.5f * dt));
            // Poids qui passe d'une jambe à l'autre (léger roulis) et corps tourné vers le joueur.
            _corps.localRotation = Quaternion.Euler(0f, _bodyYaw, 0f) * Quaternion.Euler(0f, 0f, Mathf.Sin((t + _phase) * 0.45f) * 0.6f);
            _tete.localRotation = Quaternion.Euler(_headPitch, _headYaw, 0f);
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

        // ------------------------------------------------------------ construction

        static Transform Part(Transform parent, string name, MeshKit k, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = k.ToMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go.transform;
        }

        static Material Mat(string key, Color c, float smooth = 0.35f) => GliderMaterials.Lit(key, c, smooth);

        static void BuildLegs(Transform corps, NpcLook l)
        {
            var trousers = Mat(l.Id + "_pantalon", l.Trousers);
            var shoes = Mat(l.Id + "_chaussures", l.Shoes, 0.5f);
            var k = new MeshKit();
            k.RoundBox(new Vector3(0f, 0.93f, 0f), new Vector3(0.19f, 0.1f, 0.12f), Quaternion.identity, 4f);
            Part(corps, "Bassin", k, trousers);
            foreach (int s in new[] { -1, 1 })
            {
                var j = new MeshKit();
                float x = s * 0.105f;
                j.Cylinder(new Vector3(x, 0.92f, 0f), new Vector3(x * 0.95f, 0.5f, 0f), 0.085f, 0.065f, 12);
                j.Cylinder(new Vector3(x * 0.95f, 0.5f, 0f), new Vector3(x * 0.9f, 0.09f, 0f), 0.064f, 0.05f, 12);
                Part(corps, "Jambe" + (s < 0 ? "G" : "D"), j, trousers);
                var b = new MeshKit();
                b.RoundBox(new Vector3(x * 0.9f, 0.06f, 0.03f), new Vector3(0.065f, 0.06f, 0.12f), Quaternion.identity, 4f);
                Part(corps, "Chaussure" + (s < 0 ? "G" : "D"), b, shoes);
            }
        }

        static void BuildTorso(Transform buste, NpcLook l)
        {
            var top = Mat(l.Id + "_haut", l.Top);
            var k = new MeshKit();
            k.Ellipsoid(new Vector3(0f, 0.27f, 0f), new Vector3(0.2f, 0.3f, 0.13f), Quaternion.identity, 20, 12);
            k.Cylinder(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.6f, 0f), 0.06f, 0.055f, 12);   // cou
            Part(buste, "Torse", k, top);
            if (l.Apron)
            {
                var a = new MeshKit();
                a.RoundBox(new Vector3(0f, 0.18f, 0.138f), new Vector3(0.16f, 0.2f, 0.01f), Quaternion.identity, 4f);
                a.Box(new Vector3(0f, 0.42f, 0.13f), new Vector3(0.1f, 0.012f, 0.01f), Quaternion.identity);
                Part(buste, "Tablier", a, Mat(l.Id + "_tablier", l.Accent));
            }
            if (l.Vest)
            {
                var v = new MeshKit();
                v.RoundBox(new Vector3(0f, 0.28f, 0.142f), new Vector3(0.205f, 0.27f, 0.02f), Quaternion.identity, 4f);
                Part(buste, "Gilet", v, Mat(l.Id + "_gilet", l.Accent));
            }
            if (l.Fleece)
            {
                var z = new MeshKit();
                z.Box(new Vector3(0f, 0.3f, 0.136f), new Vector3(0.008f, 0.24f, 0.004f), Quaternion.identity);
                z.RoundBox(new Vector3(0f, 0.53f, 0.04f), new Vector3(0.1f, 0.05f, 0.09f), Quaternion.identity, 3f);   // col montant
                Part(buste, "Fermeture", z, Mat(l.Id + "_fermeture", new Color(0.1f, 0.1f, 0.12f), 0.5f));
            }
        }

        static void BuildArms(Transform buste, NpcLook l)
        {
            var sleeve = Mat(l.Id + "_manche", l.Sleeve);
            var skin = Mat(l.Id + "_peau", l.Skin, 0.45f);
            foreach (int s in new[] { -1, 1 })
            {
                var shoulder = new GameObject(s < 0 ? "EpauleG" : "EpauleD").transform;
                shoulder.SetParent(buste, false);
                shoulder.localPosition = new Vector3(s * 0.235f, 0.5f, 0f);
                var a = new MeshKit();
                a.Sphere(Vector3.zero, 0.07f, 12, 8);
                a.Cylinder(Vector3.zero, new Vector3(0f, -0.3f, 0.02f), 0.05f, 0.042f, 10);
                a.Cylinder(new Vector3(0f, -0.3f, 0.02f), new Vector3(0f, -0.58f, 0.05f), 0.042f, 0.034f, 10);
                Part(shoulder, "Bras", a, sleeve);
                var h = new MeshKit();
                h.Ellipsoid(new Vector3(0f, -0.64f, 0.055f), new Vector3(0.035f, 0.055f, 0.03f), Quaternion.identity, 10, 8);
                Part(shoulder, "Main", h, skin);
            }
        }

        static void BuildHead(Transform tete, NpcLook l)
        {
            var skin = Mat(l.Id + "_visage", l.Skin, 0.4f);
            var dark = Mat("npc_yeux", new Color(0.08f, 0.06f, 0.05f), 0.6f);
            var lips = Mat("npc_levres", new Color(0.62f, 0.3f, 0.26f), 0.5f);
            var hair = Mat(l.Id + "_cheveux", l.Hair, 0.3f);
            var k = new MeshKit();
            // Crâne et mâchoire.
            k.Ellipsoid(new Vector3(0f, 0.1f, 0f), new Vector3(0.085f, 0.11f, 0.095f), Quaternion.identity, 24, 16);
            k.Ellipsoid(new Vector3(0f, -0.04f, 0.025f), new Vector3(0.068f, 0.06f, 0.07f), Quaternion.identity, 16, 10);
            // Nez, pommettes, oreilles.
            k.Ellipsoid(new Vector3(0f, 0.065f, 0.1f), new Vector3(0.014f, 0.03f, 0.02f), Quaternion.identity, 10, 8);
            foreach (int s in new[] { -1, 1 })
                k.Ellipsoid(new Vector3(s * 0.086f, 0.08f, 0f), new Vector3(0.012f, 0.028f, 0.02f), Quaternion.identity, 8, 6);
            Part(tete, "Tete", k, skin);
            var e = new MeshKit();
            foreach (int s in new[] { -1, 1 })
                e.Ellipsoid(new Vector3(s * 0.033f, 0.11f, 0.082f), new Vector3(0.013f, 0.008f, 0.006f), Quaternion.identity, 8, 5);
            Part(tete, "Yeux", e, dark);
            var br = new MeshKit();
            foreach (int s in new[] { -1, 1 })
                br.Ellipsoid(new Vector3(s * 0.033f, 0.135f, 0.085f), new Vector3(0.022f, 0.004f, 0.005f), Quaternion.Euler(0f, 0f, s * -8f), 8, 4);
            Part(tete, "Sourcils", br, hair);
            var m = new MeshKit();
            m.Ellipsoid(new Vector3(0f, 0.035f, 0.088f), new Vector3(0.022f, 0.006f, 0.008f), Quaternion.identity, 10, 5);
            Part(tete, "Bouche", m, lips);

            // Cheveux selon le personnage.
            var h = new MeshKit();
            if (l.Beard)
            {
                h.Ellipsoid(new Vector3(0f, -0.06f, 0.05f), new Vector3(0.078f, 0.075f, 0.062f), Quaternion.identity, 16, 10);
                h.Ellipsoid(new Vector3(0f, 0.13f, -0.005f), new Vector3(0.088f, 0.1f, 0.1f), Quaternion.identity, 20, 10, 30f, 90f);
            }
            else if (l.Bun)
            {
                h.Ellipsoid(new Vector3(0f, 0.12f, -0.01f), new Vector3(0.09f, 0.1f, 0.1f), Quaternion.identity, 20, 10, 25f, 90f);
                h.Sphere(new Vector3(0f, 0.07f, -0.13f), 0.06f, 12, 8);
            }
            else
            {
                // Carré : la calotte descend sur la nuque, frange en biais.
                h.Ellipsoid(new Vector3(0f, 0.12f, -0.015f), new Vector3(0.092f, 0.108f, 0.104f), Quaternion.identity, 22, 12, 15f, 90f);
                h.RoundBox(new Vector3(0f, 0.0f, -0.07f), new Vector3(0.088f, 0.085f, 0.03f), Quaternion.identity, 3f);
                h.Ellipsoid(new Vector3(0f, 0.15f, 0.06f), new Vector3(0.082f, 0.024f, 0.04f), Quaternion.Euler(-28f, 0f, 0f), 14, 6);
            }
            if (l.LongHair) h.RoundBox(new Vector3(0f, -0.2f, -0.06f), new Vector3(0.09f, 0.1f, 0.05f), Quaternion.identity, 3f);
            Part(tete, "Cheveux", h, hair);

            if (l.Beanie)
            {
                var b = new MeshKit();
                b.Ellipsoid(new Vector3(0f, 0.14f, -0.01f), new Vector3(0.094f, 0.11f, 0.102f), Quaternion.identity, 20, 10, 10f, 90f);
                Part(tete, "Bonnet", b, Mat(l.Id + "_bonnet", l.Accent, 0.2f));
            }
            if (l.Hat)
            {
                var hat = new MeshKit();
                hat.Cylinder(new Vector3(0f, 0.19f, 0f), new Vector3(0f, 0.205f, 0f), 0.3f, 0.3f, 24);
                hat.Cylinder(new Vector3(0f, 0.205f, 0f), new Vector3(0f, 0.33f, 0f), 0.15f, 0.14f, 20);
                Part(tete, "Chapeau", hat, Mat(l.Id + "_chapeau", l.Accent, 0.25f));
            }
        }

        static void BuildStaff(Transform corps, NpcLook l)
        {
            var k = new MeshKit();
            k.Cylinder(new Vector3(0.27f, 0f, 0.0f), new Vector3(0.3f, 1.62f, 0.05f), 0.016f, 0.013f, 8);
            Part(corps, "Baton", k, Mat(l.Id + "_baton", new Color(0.45f, 0.3f, 0.16f), 0.3f));
        }
    }

    /// <summary>Tenue et traits de chaque personnage.</summary>
    public sealed class NpcLook
    {
        public string Id;
        public Color Skin, Hair, Top, Sleeve, Trousers, Shoes, Accent;
        public bool Beard, Bun, LongHair, Apron, Vest, Fleece, Hat, Beanie, Staff;
    }

    public static class NpcLooks
    {
        public static NpcLook For(string id)
        {
            switch (id)
            {
                case "marcel":
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.78f, 0.6f, 0.46f), Hair = new Color(0.8f, 0.79f, 0.75f),
                        Top = new Color(0.7f, 0.18f, 0.14f), Sleeve = new Color(0.66f, 0.16f, 0.12f),
                        Trousers = new Color(0.66f, 0.58f, 0.42f), Shoes = new Color(0.2f, 0.15f, 0.1f),
                        Accent = new Color(0.42f, 0.3f, 0.17f),
                        Beard = true, Vest = true, Hat = true, Staff = true,
                    };
                case "vendeur":
                    // Théo, boutique de vol libre : polo orange, gilet bleu nuit, cheveux courts.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.8f, 0.6f, 0.47f), Hair = new Color(0.18f, 0.13f, 0.09f),
                        Top = new Color(0.93f, 0.45f, 0.12f), Sleeve = new Color(0.93f, 0.45f, 0.12f),
                        Trousers = new Color(0.22f, 0.24f, 0.27f), Shoes = new Color(0.1f, 0.1f, 0.12f),
                        Accent = new Color(0.1f, 0.16f, 0.36f),
                        Vest = true,
                    };
                case "moniteur":
                    // Julien, moniteur de l'école (v16) : polo rouge, gilet bleu marine, casquette, pantalon sombre.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.84f, 0.66f, 0.52f), Hair = new Color(0.22f, 0.16f, 0.1f),
                        Top = new Color(0.86f, 0.17f, 0.12f), Sleeve = new Color(0.86f, 0.17f, 0.12f),
                        Trousers = new Color(0.18f, 0.2f, 0.26f), Shoes = new Color(0.12f, 0.1f, 0.09f),
                        Accent = new Color(0.1f, 0.16f, 0.36f),
                        Vest = true, Hat = true,
                    };
                case "organisateur":
                    // Hélène, organisatrice des compétitions : polo bleu roi, gilet jaune de course, cheveux attachés.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.9f, 0.72f, 0.6f), Hair = new Color(0.55f, 0.32f, 0.16f),
                        Top = new Color(0.12f, 0.27f, 0.65f), Sleeve = new Color(0.12f, 0.27f, 0.65f),
                        Trousers = new Color(0.2f, 0.22f, 0.26f), Shoes = new Color(0.9f, 0.9f, 0.9f),
                        Accent = new Color(1f, 0.82f, 0.15f),
                        Bun = true, Vest = true,
                    };
                case "mathilde":
                    // Matylde (ex-Mathilde, v29), livreuse du hameau du Crêt (v26) : veste vert sapin, chignon, gilet jaune de livraison.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.86f, 0.7f, 0.58f), Hair = new Color(0.52f, 0.3f, 0.14f),
                        Top = new Color(0.2f, 0.45f, 0.36f), Sleeve = new Color(0.2f, 0.45f, 0.36f),
                        Trousers = new Color(0.3f, 0.3f, 0.36f), Shoes = new Color(0.2f, 0.15f, 0.1f),
                        Accent = new Color(0.95f, 0.8f, 0.2f),
                        Bun = true, Vest = true,
                    };
                case "ramon":
                    // Ramón, conseiller de la Crête (v26) : chemise blanche, barbe grise, chapeau de toile, gilet bleu.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.6f, 0.42f, 0.3f), Hair = new Color(0.62f, 0.62f, 0.6f),
                        Top = new Color(0.88f, 0.88f, 0.84f), Sleeve = new Color(0.88f, 0.88f, 0.84f),
                        Trousers = new Color(0.25f, 0.22f, 0.2f), Shoes = new Color(0.2f, 0.2f, 0.2f),
                        Accent = new Color(0.2f, 0.35f, 0.7f),
                        Beard = true, Vest = true, Hat = true,
                    };
                case "gaspard":
                    // Gaspard, fermier des Prés (v26) : chemise à carreaux verte, pantalon de toile, chapeau de paille.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.8f, 0.6f, 0.45f), Hair = new Color(0.5f, 0.4f, 0.3f),
                        Top = new Color(0.35f, 0.5f, 0.25f), Sleeve = new Color(0.35f, 0.5f, 0.25f),
                        Trousers = new Color(0.35f, 0.25f, 0.15f), Shoes = new Color(0.25f, 0.15f, 0.1f),
                        Accent = new Color(0.8f, 0.3f, 0.2f),
                        Hat = true,
                    };
                case "elena":
                    // Elena, photographe du Cumulus (v26) : veste violette, bonnet orange, appareil au cou.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.9f, 0.74f, 0.62f), Hair = new Color(0.2f, 0.12f, 0.08f),
                        Top = new Color(0.36f, 0.22f, 0.45f), Sleeve = new Color(0.36f, 0.22f, 0.45f),
                        Trousers = new Color(0.15f, 0.15f, 0.18f), Shoes = new Color(0.4f, 0.25f, 0.1f),
                        Accent = new Color(0.9f, 0.6f, 0.1f),
                        Beanie = true,
                    };
                case "bruno":
                    // Bruno, loueur de matériel (v26) : polo blanc, gilet noir, barbe de trois jours, pantalon gris.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.7f, 0.5f, 0.36f), Hair = new Color(0.15f, 0.1f, 0.07f),
                        Top = new Color(0.95f, 0.95f, 0.92f), Sleeve = new Color(0.95f, 0.95f, 0.92f),
                        Trousers = new Color(0.3f, 0.32f, 0.36f), Shoes = new Color(0.1f, 0.1f, 0.1f),
                        Accent = new Color(0.9f, 0.25f, 0.15f),
                        Beard = true, Vest = true,
                    };
                case "chus":
                    // Chus, pilote-moniteur du Speedfly (v28) : casquette, gilet orange, polo bleu clair.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.78f, 0.58f, 0.44f), Hair = new Color(0.1f, 0.08f, 0.07f),
                        Top = new Color(0.2f, 0.6f, 0.85f), Sleeve = new Color(0.2f, 0.6f, 0.85f),
                        Trousers = new Color(0.2f, 0.2f, 0.22f), Shoes = new Color(0.9f, 0.9f, 0.92f),
                        Accent = new Color(0.95f, 0.5f, 0.1f),
                        Vest = true, Hat = true,
                    };
                case "nieves":
                    // Nieves, hameau des Tuiles (v28) : chignon, tablier de cuisine rose, pantalon vert sombre.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.86f, 0.68f, 0.55f), Hair = new Color(0.3f, 0.18f, 0.1f),
                        Top = new Color(0.85f, 0.7f, 0.8f), Sleeve = new Color(0.85f, 0.7f, 0.8f),
                        Trousers = new Color(0.25f, 0.3f, 0.25f), Shoes = new Color(0.35f, 0.2f, 0.1f),
                        Accent = new Color(0.9f, 0.2f, 0.4f),
                        Bun = true, Apron = true,
                    };
                case "odile":
                    // Odile, pente-école des Prés (v28) : polaire brique, bonnet, pantalon bleu-gris.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.9f, 0.75f, 0.65f), Hair = new Color(0.85f, 0.8f, 0.7f),
                        Top = new Color(0.6f, 0.3f, 0.2f), Sleeve = new Color(0.6f, 0.3f, 0.2f),
                        Trousers = new Color(0.3f, 0.3f, 0.4f), Shoes = new Color(0.2f, 0.2f, 0.2f),
                        Accent = new Color(0.2f, 0.5f, 0.3f),
                        Fleece = true, Beanie = true,
                    };
                case "chusin":
                    // Chusín, Décollage de la Brise (v30) : casquette bleu pétrole, polo blanc, pantalon beige, barbe courte.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.7f, 0.5f, 0.36f), Hair = new Color(0.12f, 0.09f, 0.07f),
                        Top = new Color(0.94f, 0.94f, 0.92f), Sleeve = new Color(0.94f, 0.94f, 0.92f),
                        Trousers = new Color(0.7f, 0.62f, 0.45f), Shoes = new Color(0.25f, 0.2f, 0.15f),
                        Accent = new Color(0.1f, 0.35f, 0.42f),
                        Beard = true, Hat = true,
                    };
                case "elias":
                    // Elias, moniteur des Alpages (v30) : gilet vert forêt, bonnet, pantalon gris.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.86f, 0.68f, 0.55f), Hair = new Color(0.5f, 0.36f, 0.2f),
                        Top = new Color(0.3f, 0.45f, 0.3f), Sleeve = new Color(0.3f, 0.45f, 0.3f),
                        Trousers = new Color(0.4f, 0.4f, 0.42f), Shoes = new Color(0.2f, 0.14f, 0.1f),
                        Accent = new Color(0.9f, 0.6f, 0.15f),
                        Vest = true, Beanie = true,
                    };
                case "adan":
                    // Adan, défis du Cumulus (v30) : polaire grise, cheveux bouclés, tablier de service absent.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.6f, 0.42f, 0.3f), Hair = new Color(0.08f, 0.06f, 0.05f),
                        Top = new Color(0.55f, 0.58f, 0.62f), Sleeve = new Color(0.55f, 0.58f, 0.62f),
                        Trousers = new Color(0.2f, 0.22f, 0.26f), Shoes = new Color(0.8f, 0.8f, 0.8f),
                        Accent = new Color(0.8f, 0.25f, 0.2f),
                        Fleece = true, Bun = true,
                    };
                case "julia":
                    // Julia, conteuse de la vallée (v30) : châle bordeaux, cheveux longs, chapeau de paille.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.92f, 0.78f, 0.68f), Hair = new Color(0.75f, 0.6f, 0.4f),
                        Top = new Color(0.5f, 0.15f, 0.22f), Sleeve = new Color(0.5f, 0.15f, 0.22f),
                        Trousers = new Color(0.3f, 0.26f, 0.22f), Shoes = new Color(0.3f, 0.2f, 0.12f),
                        Accent = new Color(0.9f, 0.8f, 0.5f),
                        Hat = true,
                    };
                case "flavie":
                    // Flavie, conseillère de Port-Thermique (v30) : anorak jaune, cheveux attachés, pantalon noir.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.88f, 0.7f, 0.58f), Hair = new Color(0.4f, 0.25f, 0.14f),
                        Top = new Color(0.95f, 0.8f, 0.15f), Sleeve = new Color(0.95f, 0.8f, 0.15f),
                        Trousers = new Color(0.12f, 0.12f, 0.14f), Shoes = new Color(0.15f, 0.15f, 0.15f),
                        Accent = new Color(0.2f, 0.3f, 0.5f),
                        Bun = true, Vest = true,
                    };
                case "gardien":
                    // v33 : gardien du refuge du Cumulus : barbe grise, gilet rouge, pantalon vert sombre.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.72f, 0.52f, 0.4f), Hair = new Color(0.7f, 0.7f, 0.68f),
                        Trousers = new Color(0.22f, 0.3f, 0.22f), Shoes = new Color(0.2f, 0.16f, 0.12f),
                        Accent = new Color(0.8f, 0.15f, 0.12f),
                        Beard = true, Vest = true,
                    };
                case "lima":
                    // Lima, troc à l'atterrissage du Lac (v30) : tablier de toile vert olive, bonnet, cheveux courts.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.8f, 0.6f, 0.46f), Hair = new Color(0.2f, 0.14f, 0.1f),
                        Top = new Color(0.85f, 0.85f, 0.8f), Sleeve = new Color(0.85f, 0.85f, 0.8f),
                        Trousers = new Color(0.25f, 0.3f, 0.2f), Shoes = new Color(0.35f, 0.25f, 0.15f),
                        Accent = new Color(0.4f, 0.5f, 0.25f),
                        Apron = true, Beanie = true,
                    };
                case "aubin":
                    // v33 (V33-ENIGMES) : Aubin, ermite conteur : barbe blanche, cape vert sombre, bâton de marche.
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.8f, 0.6f, 0.46f), Hair = new Color(0.9f, 0.9f, 0.88f),
                        Top = new Color(0.26f, 0.36f, 0.24f), Sleeve = new Color(0.22f, 0.31f, 0.2f),
                        Trousers = new Color(0.3f, 0.24f, 0.18f), Shoes = new Color(0.2f, 0.15f, 0.1f),
                        Accent = new Color(0.55f, 0.4f, 0.22f),
                        Beard = true, Hat = true, Staff = true,
                    };
                case "anna":
                    return new NpcLook
                    {
                        Id = id, Skin = new Color(0.88f, 0.72f, 0.6f), Hair = new Color(0.86f, 0.72f, 0.42f),
                        Top = new Color(0.1f, 0.38f, 0.58f), Sleeve = new Color(0.1f, 0.38f, 0.58f),
                        Trousers = new Color(0.28f, 0.3f, 0.33f), Shoes = new Color(0.7f, 0.15f, 0.1f),
                        Accent = new Color(0.92f, 0.45f, 0.1f),
                        Bun = true, Fleece = true, Beanie = true,
                    };
                default:
                    return new NpcLook
                    {
                        Id = "lucie", Skin = new Color(0.93f, 0.8f, 0.68f), Hair = new Color(0.36f, 0.22f, 0.12f),
                        Top = new Color(0.94f, 0.93f, 0.9f), Sleeve = new Color(0.94f, 0.93f, 0.9f),
                        Trousers = new Color(0.14f, 0.18f, 0.3f), Shoes = new Color(0.35f, 0.2f, 0.1f),
                        Accent = new Color(0.12f, 0.42f, 0.3f),
                        Apron = true,
                    };
            }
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
