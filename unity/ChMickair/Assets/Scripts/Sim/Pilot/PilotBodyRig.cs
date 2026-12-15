using System;

// Corps FBX du pilote (décision client du 2026-12-14) : PURE et testable hors Unity.
//   - choix du corps selon le sexe ;
//   - correspondance os du rig ↔ articulations de la pose (épaule, coude, poignet, hanche, genou, cheville, cou, tête) ;
//   - classement des os (mains retirées du maillage : les gants du jeu les remplacent ; tête séparée pour le masque FPV) ;
//   - calage de la taille : un corps (jambes) trop court ou trop long pour la hauteur de hanche imposée par la simulation
//     (0,95 m de la hanche au sol) est ajusté par une échelle générale et un étirement des jambes.
namespace ChMickair.Sim
{
    /// <summary>Rôle d'un os du corps FBX dans la pose du jeu.</summary>
    public enum PilotBone
    {
        Pelvis, Spine, Chest, Neck, Head,
        ShoulderL, ShoulderR, UpperArmL, UpperArmR, ForearmL, ForearmR, HandL, HandR,
        ThighL, ThighR, ShinL, ShinR, FootL, FootR,
    }

    /// <summary>Résultat du calage d'un corps : échelle générale, étirement des jambes, hauteur de cheville.</summary>
    public struct PilotBodyFit
    {
        /// <summary>Échelle générale du corps (homothétie).</summary>
        public float Scale;
        /// <summary>Étirement longitudinal des jambes (cuisse et tibia), ≥ 1 : le pied touche le sol quand la hanche est à HipToGround.</summary>
        public float LegStretch;
        /// <summary>Hauteur de l'os de cheville au-dessus de la semelle (m), après échelle.</summary>
        public float AnkleHeight;
    }

    public static class PilotBodyRig
    {
        /// <summary>Hauteur de la hanche au sol, imposée par la simulation (FeetLocalY de PilotRig : −0,95 m du bassin).</summary>
        public const float HipToGround = 0.95f;
        /// <summary>Marge de la jambe presque tendue (1 % de plus que le strict nécessaire : jamais verrouillée à plat).</summary>
        public const float LegSlack = 1.01f;

        /// <summary>Cheville au-dessus de la semelle (m) des bottes de randonnée du jeu (les chaussures du modèle sont retirées).</summary>
        public const float BootAnkle = 0.09f;

        public const int BoneCount = 19;

        public static string AssetName(PilotSex sex) => sex == PilotSex.Woman ? "female_secretary" : "male_casual";
        public static string TextureName(PilotSex sex) => sex == PilotSex.Woman ? "secretary_tex" : "man_tex";
        /// <summary>Chemin Resources (Assets/Art/Pilot/Resources/PilotBodies/…).</summary>
        public static string ResourcePath(PilotSex sex) => "PilotBodies/" + AssetName(sex);
        public static string TexturePath(PilotSex sex) => "PilotBodies/" + TextureName(sex);

        /// <summary>Échelle générale du corps : l'homme est au gabarit du jeu ; la femme du modèle (1,65 m) est un peu agrandie.</summary>
        public static float BodyScale(PilotSex sex) => sex == PilotSex.Woman ? 1.04f : 1f;

        /// <summary>Écartement latéral ajouté à chaque épaule du modèle (m, à l'échelle du jeu) : le rig du jeu place les épaules à ±22 cm et
        /// règle son dégagement des élévateurs (≥ 2 cm) là-dessus ; les modèles ont des épaules plus serrées (homme ±20,3 cm, femme ±16,9 cm).</summary>
        public static float ShoulderSpread(PilotSex sex) => sex == PilotSex.Woman ? -0.015f : -0.02f;

        /// <summary>Échelle des bras : les bras des modèles (homme 0,515 m, femme 0,489 m) sont plus courts que ceux du jeu (0,57 m) sur lesquels
        /// le dégagement des élévateurs est réglé ; un léger agrandissement rend à l'IK sa portée.</summary>
        public static float ArmFit(PilotSex sex) => sex == PilotSex.Woman ? 1.12f : 1.10f;

        /// <summary>Rehaussement du thorax (m) : le rig du jeu place les épaules 52 cm au-dessus des hanches (les élévateurs naissent aux mousquetons,
        /// 10 cm plus bas) ; les modèles les ont à 46 cm (homme) et 48 cm (femme), si bien que le haut du bras tombe sur le pied des élévateurs.</summary>
        public static float ChestRaise(PilotSex sex) => sex == PilotSex.Woman ? 0.04f : 0.06f;

        /// <summary>Nom exact de l'os dans le FBX (les deux rigs n'ont pas la même convention de noms).</summary>
        public static string BoneName(PilotSex sex, PilotBone b)
        {
            bool w = sex == PilotSex.Woman;
            switch (b)
            {
                case PilotBone.Pelvis: return w ? "hips" : "pelvis";
                case PilotBone.Spine: return "spine";
                case PilotBone.Chest: return "chest";
                case PilotBone.Neck: return "neck";
                case PilotBone.Head: return "head";
                case PilotBone.ShoulderL: return w ? "shoulder.L" : "shoulder_left";
                case PilotBone.ShoulderR: return w ? "shoulder.R" : "shoulder_right";
                case PilotBone.UpperArmL: return w ? "upper_arm.L" : "upper_arm_left";
                case PilotBone.UpperArmR: return w ? "upper_arm.R" : "upper_arm_right";
                case PilotBone.ForearmL: return w ? "forearm.L" : "forearm_left";
                case PilotBone.ForearmR: return w ? "forearm.R" : "forearm_right";
                case PilotBone.HandL: return w ? "hand.L" : "hand_left";
                case PilotBone.HandR: return w ? "hand.R" : "hand_right";
                case PilotBone.ThighL: return w ? "thigh.L" : "thigh_left";
                case PilotBone.ThighR: return w ? "thigh.R" : "thigh_right";
                case PilotBone.ShinL: return "shin.L";
                case PilotBone.ShinR: return "shin.R";
                case PilotBone.FootL: return w ? "foot.L" : "foot_left";
                case PilotBone.FootR: return w ? "foot.R" : "foot_right";
            }
            throw new ArgumentOutOfRangeException(nameof(b));
        }

        /// <summary>Os de la main ou des doigts (retirés du maillage : les gants du jeu les remplacent).</summary>
        public static bool IsHandBone(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.StartsWith("hand") || n.StartsWith("thumb") || n.StartsWith("f_") || n.StartsWith("finger");
        }

        /// <summary>Os de la tête (maillage de tête séparé : masqué en vue 1re personne, casque ajusté dessus).</summary>
        public static bool IsHeadBone(string name) => !string.IsNullOrEmpty(name) && name.ToLowerInvariant().StartsWith("head");

        /// <summary>Os du cou : son maillage suit la tête (masqué avec elle en vue 1re personne : la caméra ne voit pas le haut du cou de l'intérieur).</summary>
        public static bool IsNeckBone(string name) => !string.IsNullOrEmpty(name) && name.ToLowerInvariant().StartsWith("neck");

        /// <summary>Côté d'un rôle : −1 gauche (x &lt; 0), +1 droite, 0 sur l'axe.</summary>
        public static int SideOf(PilotBone b)
        {
            switch (b)
            {
                case PilotBone.ShoulderL: case PilotBone.UpperArmL: case PilotBone.ForearmL: case PilotBone.HandL:
                case PilotBone.ThighL: case PilotBone.ShinL: case PilotBone.FootL: return -1;
                case PilotBone.ShoulderR: case PilotBone.UpperArmR: case PilotBone.ForearmR: case PilotBone.HandR:
                case PilotBone.ThighR: case PilotBone.ShinR: case PilotBone.FootR: return 1;
                default: return 0;
            }
        }

        /// <summary>Os pilotés pour un côté (0 = gauche, 1 = droite) : épaule → bras → avant-bras → main ; cuisse → tibia → pied.</summary>
        public static PilotBone Arm(int side, int joint) => (PilotBone)((int)(side == 0 ? PilotBone.UpperArmL : PilotBone.UpperArmR) + 2 * joint);
        public static PilotBone Leg(int side, int joint) => (PilotBone)((int)(side == 0 ? PilotBone.ThighL : PilotBone.ThighR) + 2 * joint);

        /// <summary>Calage : <paramref name="legRest"/> = hanche → os du pied (m, à l'échelle 1), <paramref name="ankleRest"/> = os du pied
        /// au-dessus de la semelle (m, échelle 1). L'échelle est celle du sexe ; les jambes s'étirent pour que la hanche soit à
        /// <see cref="HipToGround"/> du sol quand le pilote est debout (jamais raccourcies).</summary>
        public static PilotBodyFit Fit(PilotSex sex, float legRest, float ankleRest)
        {
            float k = BodyScale(sex);
            float ankle = ankleRest * k;
            float leg = Math.Max(1e-3f, legRest * k);
            float stretch = Math.Max(1f, (HipToGround - ankle) * LegSlack / leg);
            return new PilotBodyFit { Scale = k, LegStretch = stretch, AnkleHeight = ankle };
        }
    }
}
