using System;
using System.Collections.Generic;

// Codes secrets (v26), saisis dans Réglages. Pur : aucune référence au moteur.
//   - « bicicleta » : le vélo (SecretCode, Bicycle.cs ; le jeu gère l'apparition du vélo).
//   - « parapente » : +100 pièces, une seule fois.
//   - « arcoiris »  : coloris arc-en-ciel (WingRange.RainbowKey) pour toutes les voiles possédées, une seule fois ; les voiles
//     achetées ensuite le reçoivent aussi (GrantRainbowFor). Ce coloris ne se vend pas (Inventory.Buy → BuyResult.Secret).
// Une fois utilisé, un code de pièces ou d'arc-en-ciel renvoie CodeUsed (drapeau « code_… » de la progression).
namespace ChMickair.Sim
{
    public static class SecretCodes
    {
        public const string CoinsCode = "parapente";
        public const string RainbowCode = "arcoiris";
        /// <summary>v30 : « bus_magique » : un bus magique près du joueur (répétable : le nouveau remplace l'ancien).</summary>
        public const string BusCode = "bus_magique";
        /// <summary>Pièces données par le code « parapente ».</summary>
        public const int CoinsReward = 100;
        /// <summary>Drapeaux de la progression : un code, une seule fois.</summary>
        public const string CoinsFlag = "code_parapente";
        public const string RainbowFlag = "code_arcoiris";

        /// <summary>Saisie d'un code (sans casse ni accents, voir SecretCode.Normalize) : applique le code à l'inventaire et renvoie
        /// le résultat. Le code du vélo ne change rien ici (Bicycle) : le jeu l'applique. Inconnu : Unknown, rien ne change.</summary>
        public static SecretCodeResult Redeem(Inventory inv, string text)
        {
            if (inv == null) throw new ArgumentNullException(nameof(inv));
            string n = SecretCode.Normalize(text).Replace(' ', '_');   // v30 : « kim possible » vaut « kim_possible »
            RiddleRules.NoteFound(inv, n);   // v33 : le code est trouvé (énigmes d'Aubin ; sans effet sur les autres mots)
            if (n == SecretCode.Bike) return SecretCodeResult.Bicycle;
            if (n == SpecialPilot.Code)
            {
                if (SpecialPilot.Unlocked(inv)) return SecretCodeResult.CodeUsed;
                SpecialPilot.Unlock(inv);
                return SecretCodeResult.Character;
            }
            if (n == BusCode) return SecretCodeResult.Bus;   // v30 : le jeu fait apparaître le bus (HikeFlyGame)
            if (n == CoinsCode)
            {
                if (inv.HasFlag(CoinsFlag)) return SecretCodeResult.CodeUsed;
                inv.Flags[CoinsFlag] = true;
                inv.Add("coin", CoinsReward);
                return SecretCodeResult.Coins;
            }
            if (n == RainbowCode)
            {
                if (inv.HasFlag(RainbowFlag)) return SecretCodeResult.CodeUsed;
                inv.Flags[RainbowFlag] = true;
                foreach (var id in new List<string>(inv.Articles)) GrantRainbowFor(inv, id);
                return SecretCodeResult.Rainbow;
            }
            return SecretCodeResult.Unknown;
        }

        /// <summary>Le code « arcoiris » a été saisi : la voile `article` (possédée) reçoit son exemplaire arc-en-ciel, s'il est
        /// une voile de la gamme et que le code est utilisé. Sans effet sinon.</summary>
        public static void GrantRainbowFor(Inventory inv, string article)
        {
            if (!inv.HasFlag(RainbowFlag) || !ShopCatalog.Exists(article)) return;
            var a = ShopCatalog.Get(article);
            if (!a.IsWing || a.Secret || a.Model == null) return;
            inv.GrantArticle(ShopCatalog.WingId(a.Model.Key, a.WingSize, WingRange.RainbowKey));
        }
    }
}
