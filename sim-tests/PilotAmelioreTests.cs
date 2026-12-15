using System;
using System.Numerics;
using NUnit.Framework;
using ChMickair.Sim;

// Pilote amélioré (proposition v27 portée sur le code v34) : morphologie, coiffure, cache de maillages, course des mains,
// poignée tenue, jambes sans collision. Logique PURE (PilotLook, PilotHandPath, PilotLegPose) ; la partie Unity (zéro allocation
// dans ApplyPose, maillages réellement partagés) est mesurée par le banc éditeur PilotAllocBench.
namespace ChMickair.Sim.Tests
{
    [Category("PiloteAmeliore")]
    public class PilotAmelioreTests
    {
        // ---- Morphologie, coiffure ----
        [Test]
        public void MorphologyIsClamped()
        {
            var m = new PilotMorphology { Build = 5f, Limbs = 0.1f }.Clamped();
            Assert.AreEqual(PilotMorphology.BuildMax, m.Build);
            Assert.AreEqual(PilotMorphology.LimbsMin, m.Limbs);
            Assert.IsTrue(PilotMorphology.Default.Same(PilotMorphology.Default.Clamped()));
        }

        [Test]
        public void HairStyleIsIndependentFromSex()
        {
            Assert.IsTrue(PilotHairPlan.HasDrape(PilotHair.FromSex, true));      // femme : longue chevelure d'origine
            Assert.IsFalse(PilotHairPlan.HasDrape(PilotHair.FromSex, false));    // homme : calotte seule, comme avant
            Assert.IsTrue(PilotHairPlan.HasDrape(PilotHair.Long, false));
            Assert.IsFalse(PilotHairPlan.HasDrape(PilotHair.Short, true));
            Assert.Less(PilotHairPlan.DrapeBottomY(PilotHair.Long, false), PilotHairPlan.DrapeBottomY(PilotHair.Mid, false));
            Assert.AreEqual(-0.39f, PilotHairPlan.DrapeBottomY(PilotHair.FromSex, true));   // identique à l'ancien défaut Femme
            Assert.IsTrue(float.IsNaN(PilotHairPlan.DrapeBottomY(PilotHair.Short, false)));
        }

        // ---- Cache ----
        [Test]
        public void SameConfigurationGivesSameObject()
        {
            var c = new KeyedCache<object>();
            int built = 0;
            var a = c.Get("homme|std", () => { built++; return new object(); });
            var b = c.Get("homme|std", () => { built++; return new object(); });
            var d = c.Get("femme|std", () => { built++; return new object(); });
            Assert.AreSame(a, b);
            Assert.AreNotSame(a, d);
            Assert.AreEqual(2, built);
            Assert.AreEqual(1, c.Hits);
            Assert.AreEqual(2, c.Misses);
            Assert.AreEqual(2, c.Count);
        }

        [Test]
        public void DeadObjectIsRebuilt()
        {
            var c = new KeyedCache<string>();
            c.Get("k", () => "v1");
            var v = c.Get("k", () => "v2", s => s != "v1");
            Assert.AreEqual("v2", v);
        }

        // ---- Mains = fraction de frein ----
        [Test]
        public void HandsDropWithBrakeAndStayForward()
        {
            float prevY = float.MaxValue;
            for (float b = 0f; b <= 1.0001f; b += 0.1f)
            {
                PilotHandPath.Grip(1, b, 0.35f, 0.29f, 0.0f, 0.05f, out float x, out float y, out float z);
                Assert.Less(y, prevY + 1e-6f, "la main ne remonte jamais quand le frein augmente");
                prevY = y;
                Assert.GreaterOrEqual(z, 0.05f - 1e-6f, "le poing reste devant le buste");
            }
        }

        [Test]
        public void HandsStartAtChinAndEndAtHip()
        {
            float midY = 0.35f, hipY = 0.29f;   // mousquetons au-dessus du bassin (SeatBelowCarab 6 cm)
            PilotHandPath.Grip(1, 0f, midY, hipY, 0f, 0.05f, out _, out float y0, out _);
            PilotHandPath.Grip(1, 1f, midY, hipY, 0f, 0.05f, out _, out float y1, out _);
            Assert.AreEqual(hipY + PilotHandPath.HipY, y1, 1e-5f, "100 % : main le long de la hanche");
            Assert.Greater(y0 - hipY, 0.35f, "0 % : poing à hauteur de poitrine / menton, pas aux hanches");
            Assert.Greater(y0 - y1, 0.30f, "course ample : plus de 30 cm de descente");
        }

        [Test]
        public void HandsAreMirroredBySide()
        {
            PilotHandPath.Grip(-1, 0.4f, 0.3f, 0.2f, 0f, 0.1f, out float xl, out float yl, out float zl);
            PilotHandPath.Grip(1, 0.4f, 0.3f, 0.2f, 0f, 0.1f, out float xr, out float yr, out float zr);
            Assert.AreEqual(-xl, xr, 1e-6f);
            Assert.AreEqual(yl, yr, 1e-6f);
            Assert.AreEqual(zl, zr, 1e-6f);
        }

        [Test]
        public void ArcBumpsMidCourseOnly()
        {
            PilotHandPath.Offsets(1, 0f, out _, out _, out _, out _, out _, out _, out float bx0, out float bz0);
            PilotHandPath.Offsets(1, 0.5f, out _, out _, out _, out _, out _, out _, out float bx5, out float bz5);
            PilotHandPath.Offsets(1, 1f, out _, out _, out _, out _, out _, out _, out float bx1, out float bz1);
            Assert.AreEqual(0f, bx0, 1e-6f); Assert.AreEqual(0f, bx1, 1e-5f);
            Assert.AreEqual(PilotHandPath.BumpX, bx5, 1e-5f); Assert.AreEqual(PilotHandPath.BumpZ, bz5, 1e-5f);
            Assert.AreEqual(0f, bz0, 1e-6f); Assert.AreEqual(0f, bz1, 1e-5f);
        }

        [Test]
        public void MicroCorrectionsStayUnderHalfCentimetre()
        {
            for (float t = 0f; t < 60f; t += 0.05f)
                for (int h = 0; h < 2; h++)
                {
                    PilotHandPath.Micro(h, t, 1f, out float dx, out float dy);
                    Assert.LessOrEqual(Math.Abs(dx), 0.005f);
                    Assert.LessOrEqual(Math.Abs(dy), 0.005f);
                }
        }

        // ---- Poignée tenue ----
        [Test]
        public void HandleIsHeldInsideTheFingers()
        {
            Assert.GreaterOrEqual(PilotHandGeometry.FingerWrapClearance(), 0f, "les doigts enveloppent la poignée sans la traverser");
            Assert.LessOrEqual(PilotHandGeometry.FingersSpan(), 2f * PilotHandGeometry.HandleHalfLength, "les quatre doigts tiennent sur la longueur de la poignée");
            Assert.LessOrEqual(PilotHandGeometry.FingerLoopRadius, PilotHandGeometry.HandleRadius + 2f * PilotHandGeometry.FingerRadiusMax + 0.01f,
                "dernière phalange : la boucle des doigts est serrée sur la poignée");
        }

        // ---- Jambes : aucune collision ----
        const float Hip = 0.095f;
        static Vector3 Ik(Vector3 a, Vector3 t, Vector3 pole, out Vector3 end)
        {
            const float l1 = 0.44f, l2 = 0.44f;
            var d = t - a;
            float dist = Math.Min(Math.Max(d.Length(), 1e-3f), l1 + l2 - 1e-3f);
            var dir = Vector3.Normalize(d);
            end = a + dir * dist;
            float x = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
            float h = (float)Math.Sqrt(Math.Max(0f, l1 * l1 - x * x));
            var pn = pole - dir * Vector3.Dot(pole, dir);
            pn = Vector3.Normalize(pn);
            return a + dir * x + pn * h;
        }

        static float SegDist(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r), s, t;
            float c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), den = a * e - b * b;
            s = den > 1e-9f ? Math.Min(1f, Math.Max(0f, (b * f - c * e) / den)) : 0f;
            t = (b * s + f) / e;
            if (t < 0f) { t = 0f; s = Math.Min(1f, Math.Max(0f, -c / a)); }
            else if (t > 1f) { t = 1f; s = Math.Min(1f, Math.Max(0f, (b - c) / a)); }
            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
        }

        /// <summary>Marge entre deux capsules coniques (rayon r0 en a, r1 en b) : échantillonnage 13 × 13 des deux axes.</summary>
        static float ConeGap(Vector3 a0, Vector3 a1, float ra0, float ra1, Vector3 b0, Vector3 b1, float rb0, float rb1)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 12; i++)
            {
                float u = i / 12f; var pa = Vector3.Lerp(a0, a1, u); float ra = ra0 + (ra1 - ra0) * u;
                for (int j = 0; j <= 12; j++)
                {
                    float v = j / 12f; var pb = Vector3.Lerp(b0, b1, v); float rb = rb0 + (rb1 - rb0) * v;
                    best = Math.Min(best, Vector3.Distance(pa, pb) - ra - rb);
                }
            }
            return best;
        }

        [Test]
        public void LegsNeverCollide()
        {
            // Rayons coniques : cuisse 0,084 → 0,058, tibia 0,056 → 0,044, botte (sphère à la cheville) 0,058.
            float worst = float.MaxValue; int cases = 0;
            var up = Vector3.UnitY; var fwd = Vector3.UnitZ;
            foreach (float sb in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            foreach (float ws in new[] { -1f, -0.5f, 0f, 0.5f, 1f })
            foreach (float dis in new[] { -1f, -0.75f, -0.5f, -0.3f, -0.15f, -0.05f, 0f, 0.05f, 0.15f, 0.3f, 0.5f, 0.75f, 1f })
            for (int ph = 0; ph < 16; ph++)
            {
                float t = ph * 0.4f;
                var knee = new Vector3[2]; var ank = new Vector3[2]; var hip = new Vector3[2];
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    PilotLegPose.Ankle(side, ws, sb, dis, t, 1f, out float x, out float y, out float z, out _);
                    hip[i] = new Vector3(side * Hip, 0f, 0f);
                    var target = new Vector3(x, y, z);
                    knee[i] = Ik(hip[i], target, up * 0.3f + fwd, out ank[i]);
                }
                float dThigh = ConeGap(hip[0], knee[0], 0.084f, 0.058f, hip[1], knee[1], 0.084f, 0.058f);
                float dShin = ConeGap(knee[0], ank[0], 0.056f, 0.044f, knee[1], ank[1], 0.056f, 0.044f);
                float dBoot = Vector3.Distance(ank[0], ank[1]) - 2f * 0.058f;
                float dCross0 = ConeGap(knee[0], ank[0], 0.056f, 0.044f, hip[1], knee[1], 0.084f, 0.058f);
                float dCross1 = ConeGap(knee[1], ank[1], 0.056f, 0.044f, hip[0], knee[0], 0.084f, 0.058f);
                float m = Math.Min(Math.Min(dShin, dBoot), Math.Min(dCross0, dCross1));
                // Les cuisses partent des hanches (0,19 m d'écart, rayon 0,084) : on vérifie seulement qu'elles ne se recoupent pas.
                m = Math.Min(m, dThigh);
                worst = Math.Min(worst, m);
                cases++;
                if (m < 0f) Assert.Fail($"collision {m * 100f:F1} cm (cuisses {dThigh * 100f:F1} tibias {dShin * 100f:F1} bottes {dBoot * 100f:F1} croisés {dCross0 * 100f:F1}/{dCross1 * 100f:F1}) : sb={sb} ws={ws} dis={dis} t={t}");
            }
            Assert.Greater(cases, 5000);
            TestContext.Out.WriteLine($"[Ch'Mickair] jambes : {cases} cas, pire marge {worst * 100f:F1} cm");
        }

        [Test]
        public void LegsAreUntouchedInsideAFairing()
        {
            // relax = 0 (cocon, course) : position d'origine exacte, indépendante du temps et des freins.
            PilotLegPose.Ankle(1, 0.3f, 0.2f, 0.8f, 0f, 0f, out float x0, out float y0, out float z0, out float c0);
            PilotLegPose.Ankle(1, 0.3f, 0.2f, 0.8f, 7.7f, 0f, out float x1, out float y1, out float z1, out float c1);
            Assert.AreEqual(x0, x1); Assert.AreEqual(y0, y1); Assert.AreEqual(z0, z1);
            Assert.AreEqual(0f, c0);
            Assert.AreEqual(1 * 0.12f + 0.3f * 0.10f + (1 * 0.088f + 0.3f * 0.06f - (0.12f + 0.03f)) * 0.2f, x0, 1e-5f);
        }

        [Test]
        public void LegsCrossOnlyOnTheInnerSideOfATurn()
        {
            // Frein gauche tiré (dissym < 0) : la jambe droite croise (x ramené vers l'intérieur, plus haut) ; la gauche non.
            PilotLegPose.Ankle(1, 0f, 0f, -0.8f, 0f, 1f, out float xr, out float yr, out _, out float cr);
            PilotLegPose.Ankle(-1, 0f, 0f, -0.8f, 0f, 1f, out float xl, out float yl, out _, out float cl);
            Assert.Greater(cr, 0.9f);
            Assert.AreEqual(0f, cl, 1e-6f);
            Assert.Greater(yr, yl + 0.2f, "la jambe qui croise passe nettement au-dessus de l'autre");
        }
    }
}
