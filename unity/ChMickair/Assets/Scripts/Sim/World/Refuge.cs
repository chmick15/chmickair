using System;
using System.Collections.Generic;

// Refuge du Cumulus (v33, lot V33-REFUGE) : un gîte de montagne sur l'itinéraire du Cumulus, à 2 690 m, près de la gare amont du télésiège, tenu par un gardien.
// Services payés en pièces, au gardien : la nuit (l'heure avance jusqu'au matin, l'énergie est rechargée à fond et la
// progression est sauvegardée) et le petit déjeuner (le matin, une fois par jour : l'énergie remonte).
//
// Pur : aucune référence au moteur. Le jeu applique le résultat (énergie du randonneur, heure de l'horloge, sauvegarde).
// Le refuge est un lieu secret du jeu (region.json, « Aller à… » et carte) : il se découvre en s'en approchant.
namespace ChMickair.Sim
{
    /// <summary>Issue d'un service du refuge.</summary>
    public enum RefugeOutcome
    {
        /// <summary>Service rendu : énergie, heure et pièces mises à jour.</summary>
        Done,
        /// <summary>Pièces insuffisantes : rien n'a changé.</summary>
        NoMoney,
        /// <summary>Trop tôt pour la nuit (avant 17 h) ou hors du matin (petit déjeuner de 7 h à 11 h) : rien n'a changé.</summary>
        WrongTime,
        /// <summary>Petit déjeuner déjà pris ce matin : rien n'a changé.</summary>
        AlreadyServed,
    }

    /// <summary>Résultat d'un service : issue, énergie et heure résultantes (heure −1 si elle ne change pas).</summary>
    public readonly struct RefugeResult
    {
        public readonly RefugeOutcome Outcome;
        public readonly double Energy;
        public readonly float Hour;
        public readonly int Price;
        public RefugeResult(RefugeOutcome outcome, double energy, float hour, int price)
        {
            Outcome = outcome; Energy = energy; Hour = hour; Price = price;
        }
        public bool Ok => Outcome == RefugeOutcome.Done;
    }

    public static class RefugeRules
    {
        /// <summary>Identifiant du lieu (region.json, type « refuge ») et du gardien (Npcs.Places).</summary>
        public const string PoiId = "refuge_cumulus", GuardianId = "gardien";
        /// <summary>Prix (pièces) de la nuit et du petit déjeuner : une nuit ≈ une demi-heure de marche rémunérée (2 pièces / 5 min).</summary>
        public const int NightPrice = 6, BreakfastPrice = 3;
        /// <summary>Nuit : service à partir de 17 h ; l'heure repart à 7 h le lendemain (WorldClock : la journée reprend à 5 h).</summary>
        public const float NightFromH = 17f, WakeH = 7f;
        /// <summary>Petit déjeuner : de 7 h à 11 h, une fois par matin.</summary>
        public const float BreakfastFromH = 7f, BreakfastToH = 11f;
        /// <summary>Énergie apportée par le petit déjeuner (fraction de la réserve, plafonnée à 1).</summary>
        public const double BreakfastEnergy = 0.35;
        /// <summary>Drapeau : numéro du jour du dernier petit déjeuner (un seul par matin).</summary>
        public const string BreakfastFlag = "refuge_breakfast_day";

        /// <summary>Nuit au refuge : pièces payées, énergie à 1, heure à 7 h (le jour suivant).</summary>
        public static RefugeResult Night(Inventory inv, double energy, float hour)
        {
            if (!(hour >= NightFromH && hour < WorldClock.DayEndH)) return new RefugeResult(RefugeOutcome.WrongTime, energy, -1f, NightPrice);
            if (!inv.Spend(NightPrice)) return new RefugeResult(RefugeOutcome.NoMoney, energy, -1f, NightPrice);
            return new RefugeResult(RefugeOutcome.Done, 1.0, WakeH, NightPrice);
        }

        /// <summary>Petit déjeuner : pièces payées, énergie remontée (plafonnée à 1). Une fois par jour simulé (`dayIndex`).</summary>
        public static RefugeResult Breakfast(Inventory inv, double energy, float hour, int dayIndex)
        {
            if (!(hour >= BreakfastFromH && hour < BreakfastToH)) return new RefugeResult(RefugeOutcome.WrongTime, energy, -1f, BreakfastPrice);
            if (inv.FlagDouble(BreakfastFlag) == dayIndex + 1) return new RefugeResult(RefugeOutcome.AlreadyServed, energy, -1f, BreakfastPrice);
            if (!inv.Spend(BreakfastPrice)) return new RefugeResult(RefugeOutcome.NoMoney, energy, -1f, BreakfastPrice);
            inv.Flags[BreakfastFlag] = (double)(dayIndex + 1);
            return new RefugeResult(RefugeOutcome.Done, EnergyRules.Clamp01(energy + BreakfastEnergy), -1f, BreakfastPrice);
        }

        /// <summary>Options de dialogue du gardien (clé de texte, prix, action). Le petit déjeuner n'est proposé que le matin.</summary>
        public static List<(string Key, string Action)> GuardianOptions(float hour)
        {
            var o = new List<(string, string)>();
            if (hour >= NightFromH && hour < WorldClock.DayEndH) o.Add(("V33R_GUARDIAN_NIGHT", "refuge_night"));
            if (hour >= BreakfastFromH && hour < BreakfastToH) o.Add(("V33R_GUARDIAN_BREAKFAST", "refuge_breakfast"));
            return o;
        }
    }
}
