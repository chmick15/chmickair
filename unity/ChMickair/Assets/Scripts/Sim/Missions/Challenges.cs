using System;
using System.Collections.Generic;
using System.Numerics;

// Défis libres de la vallée (v32, lot contenu) : des sommets à atteindre (à pied, ou en vol à basse altitude) et des photos
// cadrées (un lieu dans le viseur, à bonne distance). Ils ne se lancent pas comme une mission : ils restent ouverts pendant
// la marche et le vol, et se valident d'eux-mêmes (sommet) ou à la touche de l'appareil photo (photo). Une réussite rapporte
// ses pièces une seule fois. L'état est rangé dans les drapeaux de l'inventaire (clé « challenges »), comme la progression des
// missions. Logique pure : aucune référence à Unity.
namespace ChMickair.Sim
{
    /// <summary>Défi sommet : être sur le sommet `Poi` (POI de type summit) : à `RadiusM` au plus, horizontalement, et à une
    /// altitude comprise entre le sommet − `BelowM` et le sommet + `AboveM`. À pied, on est au sol ; en vol, il faut être assez bas.</summary>
    public sealed class SummitChallenge
    {
        public string Id = "", Poi = "", NameKey = "", BriefKey = "";
        /// <summary>Départ conseillé à pied : un parking (v33, lot V33-SOMMETS, révisé) au bout d'une route ou d'une piste, à 2 450 m
        /// au plus. Il devient un arrêt de la navette (Shuttle.cs). Son identifiant, son nom de repli, et sa position (x, z).</summary>
        public string Start = "", StartName = "";
        public float StartX, StartZ;
        /// <summary>Difficulté croissante (altitude du sommet) : 1 (facile) à 3 (difficile).</summary>
        public int Tier;
        public float RadiusM, BelowM, AboveM;
        public int Coins;
    }

    /// <summary>Défi photo : cadrer la cible (POI, ou « cable » : la gare basse du téléphérique, passée par l'appelant) dans le
    /// viseur, à une distance comprise entre `MinDistM` et `MaxDistM`, avec un écart au regard d'au plus `MaxAngleDeg`.</summary>
    public sealed class PhotoChallenge
    {
        public string Id = "", Target = "", NameKey = "", BriefKey = "";
        /// <summary>Hauteur visée au-dessus du POI (ou du sol, pour le téléphérique) : m.</summary>
        public float AimHeightM;
        public float MinDistM, MaxDistM;
        public float MaxAngleDeg;
        public int Coins;
    }

    /// <summary>Survol d'un sommet, demandé par un PNJ (Elena au Pic du Cumulus, Sylvain au Mont Venturi) : passer à moins de
    /// `RadiusM` du sommet, à au moins `HeightM` au-dessus. v33 : 30 m au lieu de 60 m. En « cross_day », l'ascendance
    /// n'atteint presque jamais 60 m au-dessus du Mont Venturi (2 % des instants) ; à 30 m, elle y est 3 fois sur 4 (docs/fr/audit-defis-v33.md).</summary>
    public static class FlyoverChallenge
    {
        public const float RadiusM = 150f, HeightM = 30f;
    }

    public static class SummitChallenges
    {
        /// <summary>Les trois sommets nommés de la vallée, du plus bas au plus haut (rayon et tolérance se resserrent, la
        /// récompense grandit). Chaque sommet est un POI de type « summit » de region.json. Pas de chronomètre.
        /// v33 (révisé) : chaque sommet part d'un parking au bout d'une route (chemin ou piste) au terrain peu pentu :
        /// Brise, piste nouvelle de 36 m et parking à 2 160 m (marche 47 min, cible ≤ 1 h 15) ; Venturi, fin du chemin du Venturi
        /// à 1 708 m (marche 4 h 20 : aucune route ne monte plus haut, cible ≤ 1 h 30 hors d'atteinte) ; Cumulus, fin de la
        /// traversée d'alpage à 2 050 m (marche 4 h 23 ; une cible ≤ 2 h est hors d'atteinte sous 2 450 m). Détail :
        /// docs/fr/audit-defis-v33.md.</summary>
        public static List<SummitChallenge> All() => new List<SummitChallenge>
        {
            new SummitChallenge { Id = "sommet_brise", Poi = "dent_brise", Start = "parking_brise", StartName = "Parking du Col de la Dent", StartX = -4300f, StartZ = 7350f,
                Tier = 1, RadiusM = 60f, BelowM = 60f, AboveM = 150f, Coins = 10, NameKey = "V32D_SUMMIT_NAME_BRISE", BriefKey = "V33M_SUMMIT_BRIEF" },
            new SummitChallenge { Id = "sommet_venturi", Poi = "mont_venturi", Start = "parking_venturi", StartName = "Parking du Chemin du Venturi", StartX = 9340f, StartZ = 5142f,
                Tier = 2, RadiusM = 45f, BelowM = 35f, AboveM = 90f, Coins = 18, NameKey = "V32D_SUMMIT_NAME_VENTURI", BriefKey = "V33R_SUMMIT_VENTURI_BRIEF" },
            new SummitChallenge { Id = "sommet_cumulus", Poi = "pic_cumulus", Start = "parking_cumulus", StartName = "Parking de la Traversée du Cumulus", StartX = 3320f, StartZ = -3860f,
                Tier = 3, RadiusM = 35f, BelowM = 20f, AboveM = 50f, Coins = 30, NameKey = "V32D_SUMMIT_NAME_CUMULUS", BriefKey = "V33R_SUMMIT_CUMULUS_BRIEF" },
        };

        /// <summary>Position (x, z) du départ conseillé d'un sommet : l'arrêt de navette.</summary>
        public static Vector2 StartPos(SummitChallenge c) => new Vector2(c.StartX, c.StartZ);

        public const string Cable = "cable";

        public static SummitChallenge Find(string id)
        {
            foreach (var c in All()) if (c.Id == id) return c;
            return null;
        }

        /// <summary>Vrai si le sommet du défi existe dans la région, avec le bon type. Sinon, le message d'erreur (« » sinon).</summary>
        public static string Check(SummitChallenge c, RegionData region)
        {
            var p = region.Poi(c.Poi);
            if (p == null) return c.Id + " : sommet inconnu " + c.Poi;
            if (p.Type != "summit") return c.Id + " : " + c.Poi + " n'est pas un sommet";
            return "";
        }

        /// <summary>Vrai si la position (x, y, z) de la simulation est dans le défi : au-dessus du sommet, dans le rayon, et dans
        /// la tranche d'altitude du défi. Le sommet est le POI (y = altitude du sommet).</summary>
        public static bool Reached(SummitChallenge c, RegionData region, float x, float y, float z)
        {
            var p = region.Poi(c.Poi);
            if (p == null) return false;
            if (TaskRules.Horizontal(x, z, p.X, p.Z) > c.RadiusM) return false;
            return y >= p.Y - c.BelowM && y <= p.Y + c.AboveM;
        }
    }

    public static class PhotoChallenges
    {
        /// <summary>Quatre cadrages : un village, le lac, le téléphérique (gare basse) et le Pic du Cumulus. Distances et écarts
        /// au regard calibrés pour une prise de vue lisible (un village à 60-400 m, un sommet de loin).</summary>
        public static List<PhotoChallenge> All() => new List<PhotoChallenge>
        {
            new PhotoChallenge { Id = "photo_saint_aile", Target = "saint_aile", AimHeightM = 8f, MinDistM = 60f, MaxDistM = 400f, MaxAngleDeg = 14f, Coins = 6, NameKey = "V32D_PHOTO_NAME_SAINT_AILE", BriefKey = "V32D_PHOTO_BRIEF" },
            new PhotoChallenge { Id = "photo_lac", Target = "atterro_port", AimHeightM = 2f, MinDistM = 100f, MaxDistM = 600f, MaxAngleDeg = 14f, Coins = 8, NameKey = "V32D_PHOTO_NAME_LAC", BriefKey = "V32D_PHOTO_BRIEF" },
            new PhotoChallenge { Id = "photo_telepherique", Target = SummitChallenges.Cable, AimHeightM = 15f, MinDistM = 60f, MaxDistM = 500f, MaxAngleDeg = 14f, Coins = 8, NameKey = "V32D_PHOTO_NAME_CABLE", BriefKey = "V32D_PHOTO_BRIEF" },
            new PhotoChallenge { Id = "photo_cumulus", Target = "pic_cumulus", AimHeightM = 0f, MinDistM = 150f, MaxDistM = 1500f, MaxAngleDeg = 10f, Coins = 12, NameKey = "V32D_PHOTO_NAME_CUMULUS", BriefKey = "V32D_PHOTO_BRIEF" },
        };

        public static PhotoChallenge Find(string id)
        {
            foreach (var c in All()) if (c.Id == id) return c;
            return null;
        }

        /// <summary>Vrai si la cible existe (POI typé, ou téléphérique). Sinon, le message d'erreur (« » sinon).</summary>
        public static string Check(PhotoChallenge c, RegionData region)
        {
            if (c.Target == SummitChallenges.Cable) return "";
            if (region.Poi(c.Target) == null) return c.Id + " : cible inconnue " + c.Target;
            return "";
        }

        /// <summary>Point visé (x, y, z) de la cible. `cable` = position (x, z) de la gare basse, si la cible est le téléphérique.</summary>
        public static bool TargetPoint(PhotoChallenge c, RegionData region, Vector2? cable, out Vector3 aim)
        {
            aim = Vector3.Zero;
            if (c.Target == SummitChallenges.Cable)
            {
                if (cable == null) return false;
                float gx = cable.Value.X, gz = cable.Value.Y;
                aim = new Vector3(gx, region.GroundAt(gx, gz) + c.AimHeightM, gz);
                return true;
            }
            var p = region.Poi(c.Target);
            if (p == null) return false;
            aim = new Vector3(p.X, p.Y + c.AimHeightM, p.Z);
            return true;
        }

        /// <summary>Vrai si la cible tient dans le cadre : distance dans [MinDistM ; MaxDistM] et écart au regard ≤ MaxAngleDeg.
        /// `eye` = position de l'objectif, `forward` = direction de visée (pas forcément normalisée). Sans occultation (le relief
        /// n'est pas testé) : une cible derrière une crête reste « cadrée », comme un cliché de repérage.</summary>
        public static bool Framed(PhotoChallenge c, RegionData region, Vector2? cable, Vector3 eye, Vector3 forward)
        {
            if (!TargetPoint(c, region, cable, out var aim)) return false;
            var d = aim - eye;
            float dist = d.Length();
            if (dist < c.MinDistM || dist > c.MaxDistM) return false;
            float fl = forward.Length();
            if (fl < 1e-6f) return false;
            float cos = Vector3.Dot(forward / fl, d / dist);
            cos = Math.Max(-1f, Math.Min(1f, cos));
            return Math.Acos(cos) * 180.0 / Math.PI <= c.MaxAngleDeg;
        }
    }

    /// <summary>Progression des défis libres (v32) : sommets et photos réussis, rangés dans les drapeaux de l'inventaire
    /// (clé « challenges ») pour la sauvegarde existante. Une réussite ne se paie qu'une fois.</summary>
    public sealed class ChallengeProgress
    {
        public const string FlagKey = "challenges";

        readonly Dictionary<string, object> _done;

        public ChallengeProgress(Dictionary<string, object> flags)
        {
            if (flags == null) throw new ArgumentNullException(nameof(flags));
            if (!(flags.TryGetValue(FlagKey, out var o) && o is Dictionary<string, object> root))
            {
                root = new Dictionary<string, object>();
                flags[FlagKey] = root;
            }
            _done = root;
        }

        public bool SummitDone(string id) => _done.ContainsKey("summit:" + id);
        public bool PhotoDone(string id) => _done.ContainsKey("photo:" + id);

        /// <summary>Marque un défi sommet réussi ; vrai si c'est la première fois (il rapporte alors ses pièces).</summary>
        public bool RecordSummit(string id) => Record("summit:" + id);
        /// <summary>Marque une photo réussie ; vrai si c'est la première fois.</summary>
        public bool RecordPhoto(string id) => Record("photo:" + id);

        bool Record(string key)
        {
            if (_done.ContainsKey(key)) return false;
            _done[key] = true;
            return true;
        }

        public int SummitsDone()
        {
            int n = 0;
            foreach (var c in SummitChallenges.All()) if (SummitDone(c.Id)) n++;
            return n;
        }

        public int PhotosDone()
        {
            int n = 0;
            foreach (var c in PhotoChallenges.All()) if (PhotoDone(c.Id)) n++;
            return n;
        }
    }
}
