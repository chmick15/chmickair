using System;
using System.Collections.Generic;
using System.Numerics;

// Le vélo (v22, easter egg « bicicleta »). Pur : aucune référence au moteur, testé dans sim-tests (V22Tests).
//
// Déblocage : le code « bicicleta » saisi dans Réglages (SecretCode, insensible à la casse et aux accents). Le drapeau « bicicleta » est
// sauvegardé dans la progression (Inventory.BikeUnlocked) ; une sauvegarde d'avant n'a pas le drapeau : pas de vélo.
//
// Vitesse à vélo (pente S = dh/dx dans le sens de la marche, comme Walker) :
//   sur route ou sentier plat : 18 km/h (5 m/s) ; en montée : × e^(−2,2·S) (≈ 14 km/h à 10 %, 13 km/h à 15 %) ;
//   en descente : × (1 + min(−S ; 0,15)), soit au plus +15 % ; hors sentier : × 0,6 (terrain herbeux, sol meuble).
//   Maj (v24) : pédaler fort = × 28/18, soit 28 km/h sur le plat ; la montée perd autant qu'en pédalant normalement.
// Au-delà de 25 % de pente (15 % avant la v24) on pousse le vélo à la main : la vitesse est celle de la marche (Tobler,
// Walker) et le vélo ne sert qu'à porter. Le blocage du terrain (pente au-delà de 45°, eau, neige sans crampons, arbres et
// murs) reste celui de Walker : rien n'est ajouté pour le vélo.
// Énergie : rouler coûte la moitié de la marche (RideDrainFactor) ; pousser coûte comme la marche ; pédaler fort coûte comme
// la course (PedalDrainMult, seulement fatigue activée).
// Pas de vélo pendant une navette, un téléphérique (quai) ou en vol : voir CheckMount.
// Le vélo posé (v24) : BikeParking (un seul vélo dans le monde) et BikeRecord (sauvegarde).
namespace ChMickair.Sim
{
    /// <summary>Pourquoi on ne peut pas monter sur le vélo (None : on peut).</summary>
    public enum MountBlock { None, Locked, InVehicle, OnDeck, Flying }

    public static class Bicycle
    {
        /// <summary>Vitesse sur route ou sentier plat (m/s) : 18 km/h.</summary>
        public const float FlatSpeedMs = 5f;
        /// <summary>Coefficient de la perte de vitesse en montée (e^(−k·S)).</summary>
        public const float ClimbLoss = 2.2f;
        /// <summary>Gain maximal en descente (fraction de la vitesse plate).</summary>
        public const float DownhillGain = 0.15f;
        /// <summary>Vitesse hors sentier (fraction de la vitesse sur sentier).</summary>
        public const float OffTrailFactor = 0.6f;
        /// <summary>Pente (1.0 = 45°) au-delà de laquelle on pousse le vélo à la main : 25 % (v24 ; 15 % avant).</summary>
        public const float PushGradient = 0.25f;
        /// <summary>Fraction de l'énergie dépensée en roulant (par rapport à la marche).</summary>
        public const float RideDrainFactor = 0.5f;
        /// <summary>Pédaler fort (Maj) : 28 km/h sur le plat, soit 28/18 de la vitesse normale (v24).</summary>
        public const float PedalSpeedFactor = 28f / 18f;
        /// <summary>Coût de l'énergie en pédalant fort : comme la course à pied (Walker, RunFactor).</summary>
        public const double PedalDrainMult = 2.2;

        /// <summary>Faut-il pousser le vélo à la main à cette pente (S, dans le sens de la marche) ?</summary>
        public static bool MustPush(float s) => s > PushGradient;

        /// <summary>Vitesse en roulant (m/s) pour une pente S dans le sens de la marche. Hors sentier : × OffTrailFactor.
        /// `pedal` : Maj tenue, pédalage fort (× PedalSpeedFactor). Ne vaut pas pour la poussée (voir MustPush) : dans ce cas,
        /// la vitesse est celle de la marche.</summary>
        public static float RidingSpeed(float s, bool onTrail, bool pedal = false)
        {
            float up = MathF.Max(0f, s);
            float down = MathF.Min(MathF.Max(0f, -s), DownhillGain);
            float v = FlatSpeedMs * MathF.Exp(-ClimbLoss * up) * (1f + down);
            if (pedal) v *= PedalSpeedFactor;
            return onTrail ? v : v * OffTrailFactor;
        }

        /// <summary>Peut-on monter sur le vélo ? `unlocked` : le drapeau d'easter egg est sauvegardé ; `inVehicle` :
        /// navette ou minibus ; `onDeck` : sur un quai de téléphérique ; `flying` : en vol ou au-dessus du sol.</summary>
        public static MountBlock CheckMount(bool unlocked, bool inVehicle, bool onDeck, bool flying)
        {
            if (!unlocked) return MountBlock.Locked;
            if (inVehicle) return MountBlock.InVehicle;
            if (onDeck) return MountBlock.OnDeck;
            if (flying) return MountBlock.Flying;
            return MountBlock.None;
        }

        /// <summary>Clé de texte du message de refus (vide si on peut monter).</summary>
        public static string MountBlockKey(MountBlock b)
        {
            switch (b)
            {
                case MountBlock.Locked: return "";   // pas de message : le vélo n'existe pas encore
                case MountBlock.InVehicle: return "BIKE_NOT_IN_VEHICLE";
                case MountBlock.OnDeck: return "BIKE_NOT_ON_DECK";
                case MountBlock.Flying: return "BIKE_NOT_FLYING";
                default: return "";
            }
        }
    }

    /// <summary>Ce que fait K (v24, v25) : descendre, monter, rien (loin du vélo : message « Far » ; ou pas de vélo), ou refuser
    /// (raison : MountBlockKey).</summary>
    public enum BikeAction { None, Dismount, Mount, Far, Refused }

    /// <summary>Le vélo dans le monde (v24). Un seul vélo : il est sous le randonneur quand il roule (la position est alors celle
    /// du randonneur, tenue à jour par HikeFlyGame), posé sur place quand on en descend, ou absent (pas encore fait venir).
    /// Pur : positions du plan (x, z) de la simulation ; cap comme Walker.Heading (0 = nord, π/2 = est).</summary>
    public sealed class BikeParking
    {
        /// <summary>Distance (m) à laquelle on peut monter sur le vélo posé : au-delà, K le fait venir.</summary>
        public const float MountReachM = 3f;
        /// <summary>Distance (m) du randonneur à laquelle apparaît le vélo qu'il fait venir (sur un côté).</summary>
        public const float SummonSideM = 1f;

        /// <summary>Un vélo existe dans le monde (posé, ou sous le randonneur).</summary>
        public bool Exists { get; private set; }
        /// <summary>Position du vélo (x, z) de la simulation.</summary>
        public Vector2 Pos { get; private set; }
        /// <summary>Cap du vélo (rad, comme Walker.Heading).</summary>
        public float Heading { get; private set; }

        /// <summary>Pose le vélo en `p` (il existe désormais). Il n'a qu'une position : le poser ailleurs le déplace, l'ancien disparaît.</summary>
        public void Park(Vector2 p, float heading)
        {
            Exists = true;
            Pos = p;
            Heading = heading;
        }

        /// <summary>Le randonneur en `p` est assez près pour monter : le vélo existe et se trouve à MountReachM au plus.</summary>
        public bool InReach(Vector2 p) => Exists && Vector2.Distance(p, Pos) <= MountReachM;

        /// <summary>Point d'apparition d'un vélo qu'on fait venir : à SummonSideM d'un côté du randonneur (droite, gauche, devant,
        /// derrière), le premier point où `canStand` est vrai ; à défaut, `p`. Avant du randonneur = (sin cap, −cos cap).</summary>
        public static Vector2 SummonSpot(Vector2 p, float heading, Func<Vector2, bool> canStand)
        {
            var side = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
            var forward = new Vector2(MathF.Sin(heading), -MathF.Cos(heading));
            foreach (var d in new[] { side, -side, forward, -forward })
            {
                var q = p + d * SummonSideM;
                if (canStand(q)) return q;
            }
            return p;
        }

        /// <summary>Ce que fait K (v25) : roulant, on descend (toujours). Sinon : refus si la navette, le quai ou le vol
        /// l'interdisent (`block` : CheckMount, Locked si le vélo n'est pas débloqué) ; monter si le vélo posé est à portée
        /// (moins de MountReachM). Loin du vélo, K ne fait rien : un message dit où il est resté (BIKE_FAR). Sans vélo
        /// (jamais débloqué), K ne fait rien du tout. Faire venir un vélo n'est plus une touche : c'est le code secret (Réglages).</summary>
        public static BikeAction Decide(bool riding, MountBlock block, bool exists, bool inReach)
        {
            if (riding) return BikeAction.Dismount;
            if (block == MountBlock.Locked) return BikeAction.None;
            if (block != MountBlock.None) return BikeAction.Refused;
            if (!exists) return BikeAction.None;
            return inReach ? BikeAction.Mount : BikeAction.Far;
        }

        /// <summary>Clé de l'invite de K : « K : descendre du vélo » en roulant, « K : monter sur le vélo » près du vélo posé,
        /// "" ailleurs (pas d'invite loin du vélo, v25).</summary>
        public static string PromptKey(bool riding, bool exists, bool inReach)
        {
            if (riding) return "BIKE_PROMPT_DISMOUNT";
            return exists && inReach ? "BIKE_PROMPT_MOUNT" : "";
        }
    }

    /// <summary>Sauvegarde du vélo (v24) : la position posée, son cap et la région, rangés dans les drapeaux de l'inventaire
    /// (clé « bike », donc dans progress.json). Pas de drapeau : pas de vélo dans le monde. Lu au lancement, seulement dans la
    /// région où il a été posé (la Vallée, seule région du jeu).</summary>
    public static class BikeRecord
    {
        /// <summary>Clé du drapeau dans Inventory.Flags.</summary>
        public const string FlagKey = "bike";

        /// <summary>Écrit le vélo posé (ou retire le drapeau s'il n'existe pas).</summary>
        public static void Write(Dictionary<string, object> flags, BikeParking bike, string region)
        {
            if (!bike.Exists)
            {
                flags.Remove(FlagKey);
                return;
            }
            flags[FlagKey] = new Dictionary<string, object>
            {
                { "x", (double)bike.Pos.X }, { "z", (double)bike.Pos.Y },
                { "h", (double)bike.Heading }, { "region", region ?? "" },
            };
        }

        /// <summary>Remet le vélo posé à sa place. Faux (et le vélo reste absent) si rien n'est enregistré, si le drapeau est
        /// illisible, ou s'il a été posé dans une autre région.</summary>
        public static bool Read(Dictionary<string, object> flags, string region, BikeParking bike)
        {
            if (!flags.TryGetValue(FlagKey, out var o) || !(o is Dictionary<string, object> d)) return false;
            if (!(d.TryGetValue("x", out var x) && x is double dx) || !(d.TryGetValue("z", out var z) && z is double dz)) return false;
            double dh = d.TryGetValue("h", out var h) && h is double hv ? hv : 0.0;
            if (!(d.TryGetValue("region", out var r) && r is string rs) || rs != (region ?? "")) return false;
            if (!IsFinite(dx) || !IsFinite(dz) || !IsFinite(dh)) return false;
            bike.Park(new Vector2((float)dx, (float)dz), (float)dh);
            return true;
        }

        static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }

    /// <summary>Résultat d'un code secret saisi dans Réglages (v23). AlreadyUsed (v25) : le vélo était déjà débloqué ; le code
    /// en fait apparaître un neuf à côté du pilote quand même.</summary>
    public enum SecretCodeResult
    {
        Unknown, Bicycle, AlreadyUsed,
        /// <summary>v26 : « parapente » : 100 pièces (une seule fois).</summary>
        Coins,
        /// <summary>v26 : « arcoiris » : coloris arc-en-ciel pour toutes les voiles possédées (une seule fois).</summary>
        Rainbow,
        /// <summary>v26 : code de pièces ou arc-en-ciel déjà saisi.</summary>
        CodeUsed,
        /// <summary>v30 : « kim_possible » : le personnage spécial est débloqué (carte « Personnages spéciaux »).</summary>
        Character,
        /// <summary>v30 : « bus_magique » : un bus magique apparaît à côté du joueur (il remplace l'ancien). Répétable.</summary>
        Bus,
    }

    /// <summary>Codes secrets saisis dans Réglages (v23, remplace la détection de frappe à pied qui se mêlait aux touches
    /// d'action). Pur : le texte saisi est comparé à « bicicleta » sans tenir compte de la casse, des accents ni des espaces
    /// autour. Il n'y a aucune aide dans l'interface : seul le texte « Il existe des codes secrets… » est affiché.</summary>
    public static class SecretCode
    {
        /// <summary>Code du vélo.</summary>
        public const string Bike = "bicicleta";

        /// <summary>Résultat d'un texte saisi : Bicycle si c'est le code du vélo, Unknown sinon.</summary>
        public static SecretCodeResult Check(string text) => Normalize(text) == Bike ? SecretCodeResult.Bicycle : SecretCodeResult.Unknown;

        /// <summary>Forme comparable : minuscules, sans accents (français et espagnol), sans espaces ni ponctuation en bordure.
        /// Les caractères hors de ces règles restent tels quels (un code inconnu reste inconnu).</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char c0 in text)
            {
                char c = char.ToLowerInvariant(c0);
                sb.Append(Fold(c));
            }
            // v27 : espaces et ponctuation en bordure ne comptent pas (« bicicleta! », « ¡Bicicleta! »). Au milieu, ils comptent.
            int start = 0, end = sb.Length;
            while (start < end && IsEdgeNoise(sb[start])) start++;
            while (end > start && IsEdgeNoise(sb[end - 1])) end--;
            return sb.ToString(start, end - start);
        }

        static bool IsEdgeNoise(char c) => char.IsWhiteSpace(c) || char.IsPunctuation(c);

        static char Fold(char c)
        {
            switch (c)
            {
                case 'à': case 'â': case 'ä': case 'á': case 'ã': case 'å': return 'a';
                case 'é': case 'è': case 'ê': case 'ë': return 'e';
                case 'í': case 'ì': case 'î': case 'ï': return 'i';
                case 'ó': case 'ò': case 'ô': case 'ö': case 'õ': return 'o';
                case 'ú': case 'ù': case 'û': case 'ü': return 'u';
                case 'ç': return 'c';
                case 'ñ': return 'n';
                default: return c;
            }
        }
    }
}
