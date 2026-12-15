using System;
using System.Collections.Generic;
using NUnit.Framework;
using ChMickair.Sim;

// Corps FBX du pilote (décision client du 2026-12-14) : logique PURE (PilotBodyRig). La partie Unity (retargeting des os, maillages,
// allocations) est contrôlée par les bancs éditeur (PilotAllocBench, captures).
namespace ChMickair.Sim.Tests
{
    [Category("PilotBodyFbx")]
    public class PilotBodyFbxTests
    {
        // Noms des os des deux rigs, relevés dans les FBX importés (parents → enfants).
        static readonly string[] MaleBones =
        {
            "pelvis", "spine", "chest", "neck", "head", "shoulder_left", "upper_arm_left", "forearm_left", "hand_left", "f_middle.01.L", "thumb.01.L", "thumb.02.L",
            "shoulder_right", "upper_arm_right", "forearm_right", "hand_right", "f_middle.01.R", "thumb.01.R", "thumb.02.R",
            "thigh_left", "shin.L", "foot_left", "thigh_right", "shin.R", "foot_right",
        };
        static readonly string[] FemaleBones =
        {
            "hips", "spine", "chest", "neck", "head", "head_end", "shoulder.L", "upper_arm.L", "forearm.L", "hand.L", "thumb.L", "thumb.L_end",
            "shoulder.R", "upper_arm.R", "forearm.R", "hand.R", "thumb.R", "thumb.R_end",
            "thigh.L", "shin.L", "foot.L", "toe.L", "toe.L_end", "thigh.R", "shin.R", "foot.R", "toe.R", "toe.R_end",
        };

        static string[] BonesOf(PilotSex s) => s == PilotSex.Woman ? FemaleBones : MaleBones;

        [Test]
        public void BodyChosenFromSex()
        {
            Assert.AreEqual("male_casual", PilotBodyRig.AssetName(PilotSex.Man));
            Assert.AreEqual("female_secretary", PilotBodyRig.AssetName(PilotSex.Woman));
            Assert.AreEqual("man_tex", PilotBodyRig.TextureName(PilotSex.Man));
            Assert.AreEqual("secretary_tex", PilotBodyRig.TextureName(PilotSex.Woman));
            Assert.AreEqual("PilotBodies/male_casual", PilotBodyRig.ResourcePath(PilotSex.Man));
            Assert.AreNotEqual(PilotBodyRig.ResourcePath(PilotSex.Man), PilotBodyRig.ResourcePath(PilotSex.Woman));
        }

        [TestCase(PilotSex.Man)]
        [TestCase(PilotSex.Woman)]
        public void EveryPoseJointHasABoneInTheRig(PilotSex sex)
        {
            var names = new HashSet<string>(BonesOf(sex));
            var seen = new HashSet<string>();
            for (int b = 0; b < PilotBodyRig.BoneCount; b++)
            {
                string n = PilotBodyRig.BoneName(sex, (PilotBone)b);
                Assert.IsTrue(names.Contains(n), sex + " : os introuvable " + n);
                Assert.IsTrue(seen.Add(n), sex + " : os utilisé deux fois " + n);
            }
        }

        [TestCase(PilotSex.Man)]
        [TestCase(PilotSex.Woman)]
        public void SidesMatchBoneNames(PilotSex sex)
        {
            for (int b = 0; b < PilotBodyRig.BoneCount; b++)
            {
                var role = (PilotBone)b;
                string n = PilotBodyRig.BoneName(sex, role).ToLowerInvariant();
                int side = PilotBodyRig.SideOf(role);
                bool left = n.EndsWith(".l") || n.EndsWith("_left"), right = n.EndsWith(".r") || n.EndsWith("_right");
                Assert.AreEqual(side < 0, left, n);
                Assert.AreEqual(side > 0, right, n);
            }
        }

        [Test]
        public void ArmAndLegChainsRunShoulderToHandAndHipToFoot()
        {
            Assert.AreEqual(PilotBone.UpperArmL, PilotBodyRig.Arm(0, 0));
            Assert.AreEqual(PilotBone.ForearmL, PilotBodyRig.Arm(0, 1));
            Assert.AreEqual(PilotBone.HandL, PilotBodyRig.Arm(0, 2));
            Assert.AreEqual(PilotBone.UpperArmR, PilotBodyRig.Arm(1, 0));
            Assert.AreEqual(PilotBone.HandR, PilotBodyRig.Arm(1, 2));
            Assert.AreEqual(PilotBone.ThighL, PilotBodyRig.Leg(0, 0));
            Assert.AreEqual(PilotBone.ShinL, PilotBodyRig.Leg(0, 1));
            Assert.AreEqual(PilotBone.FootL, PilotBodyRig.Leg(0, 2));
            Assert.AreEqual(PilotBone.FootR, PilotBodyRig.Leg(1, 2));
            // côté 0 = gauche (x < 0), comme le contrat d'orientation du rig (G = −x)
            Assert.AreEqual(-1, PilotBodyRig.SideOf(PilotBodyRig.Arm(0, 1)));
            Assert.AreEqual(1, PilotBodyRig.SideOf(PilotBodyRig.Leg(1, 1)));
        }

        [Test]
        public void HandBonesAreRemovedFromTheMeshButArmsAndHeadAreNot()
        {
            foreach (var n in new[] { "hand_left", "hand.R", "f_middle.01.L", "thumb.01.R", "thumb.L", "thumb.L_end", "finger_index" })
                Assert.IsTrue(PilotBodyRig.IsHandBone(n), n);
            foreach (var n in new[] { "forearm_left", "forearm.R", "head", "head_end", "shin.L", "chest", "", null })
                Assert.IsFalse(PilotBodyRig.IsHandBone(n), n ?? "null");
            Assert.IsTrue(PilotBodyRig.IsHeadBone("head"));
            Assert.IsTrue(PilotBodyRig.IsHeadBone("head_end"));
            Assert.IsFalse(PilotBodyRig.IsHeadBone("neck"));
            Assert.IsTrue(PilotBodyRig.IsNeckBone("neck"));
            Assert.IsFalse(PilotBodyRig.IsNeckBone("head"));
            Assert.IsFalse(PilotBodyRig.IsHeadBone("hand_left"));
            // chaque os de la pose est conservé dans le maillage (ni main ni tête sauf la tête elle-même)
            foreach (PilotSex sex in new[] { PilotSex.Man, PilotSex.Woman })
                for (int b = 0; b < PilotBodyRig.BoneCount; b++)
                {
                    var role = (PilotBone)b;
                    string n = PilotBodyRig.BoneName(sex, role);
                    Assert.AreEqual(role == PilotBone.HandL || role == PilotBone.HandR, PilotBodyRig.IsHandBone(n), n);
                    Assert.AreEqual(role == PilotBone.Head, PilotBodyRig.IsHeadBone(n), n);
                }
        }

        [Test]
        public void FitStretchesLegsSoTheFootReachesTheGround()
        {
            // Mesures réelles des deux rigs (échelle 1) : homme jambe 0,853 cheville 0,084 ; femme jambe 0,713 cheville 0,121.
            foreach (var c in new[] { (PilotSex.Man, 0.853f, 0.084f), (PilotSex.Woman, 0.713f, 0.121f) })
            {
                var fit = PilotBodyRig.Fit(c.Item1, c.Item2, c.Item3);
                float leg = c.Item2 * fit.Scale * fit.LegStretch;
                // jambe tendue + cheville ≥ hanche-sol (jamais de pied qui flotte), et seulement 1 % de plus (jamais verrouillée à plat)
                Assert.GreaterOrEqual(leg + fit.AnkleHeight, PilotBodyRig.HipToGround - 1e-4f, c.Item1.ToString());
                Assert.LessOrEqual(leg + fit.AnkleHeight, PilotBodyRig.HipToGround * 1.012f, c.Item1.ToString());
                Assert.GreaterOrEqual(fit.LegStretch, 1f);
                Assert.AreEqual(PilotBodyRig.BodyScale(c.Item1), fit.Scale);
            }
        }

        [Test]
        public void FitNeverShortensLongLegs()
        {
            var fit = PilotBodyRig.Fit(PilotSex.Man, 1.4f, 0.08f);   // jambes plus longues que la hanche imposée
            Assert.AreEqual(1f, fit.LegStretch);
        }

        [Test]
        public void WomanIsSlightlyEnlargedAndManIsAtGameScale()
        {
            Assert.AreEqual(1f, PilotBodyRig.BodyScale(PilotSex.Man));
            Assert.Greater(PilotBodyRig.BodyScale(PilotSex.Woman), 1f);
            Assert.Less(PilotBodyRig.BodyScale(PilotSex.Woman), 1.1f);
        }
    }
}
