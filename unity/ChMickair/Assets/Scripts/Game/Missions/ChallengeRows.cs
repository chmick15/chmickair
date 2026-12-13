using System.Collections.Generic;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;

// Défis libres (v32) dans l'onglet Missions : une section « Sommets et photos » sous les missions. Ce sont des défis permanents,
// validés dans la vallée (en marche, en vol, à la touche O) : la liste ne les lance pas, elle dit ce qui est fait et ce qui reste,
// avec la récompense et le conseil. Lignes de texte, sans sélection : rien à cliquer, donc pas de focus à gérer.
// Le menu n'a qu'à appeler Build et à garder les objets créés (`rows`) pour les détruire au rafraîchissement.
namespace ChMickair.Game.Missions
{
    public static class ChallengeRows
    {
        static readonly Vector2 TL = UiKit.TopLeft;

        /// <summary>Ajoute la section sous la liste des missions, à partir de `y` (px, vers le bas). Renvoie la nouvelle hauteur.</summary>
        public static float Build(RectTransform content, float y, float width, List<GameObject> rows, RegionData region, ChallengeProgress progress)
        {
            var title = Widgets.Text(content, "Groupe defis", Loc.Get("V32D_GROUP"), TextSize.Heading, TL, TL, new Vector2(2f, -y), new Vector2(width, 28f));
            rows.Add(title.gameObject);
            var rule = UiKit.Box(content, "Filet defis", UiTheme.Rule, TL, TL, new Vector2(0f, -(y + 31f)), new Vector2(width, 1f), UiKit.Pixel);
            rows.Add(rule.gameObject);
            y += 40f;
            foreach (var c in SummitChallenges.All())
            {
                bool done = progress.SummitDone(c.Id);
                string head = Loc.Get(c.NameKey) + " · " + Status(done) + " · " + HikeFlyGame.CoinsText(c.Coins);
                string body = Loc.F(c.BriefKey, Round(c.RadiusM), Round(c.AboveM), HikeChallenges.StartName(c, region), HikeChallenges.WalkHours(c, region));
                y = Line(content, rows, y, width, head, body, done);
            }
            foreach (var c in PhotoChallenges.All())
            {
                bool done = progress.PhotoDone(c.Id);
                string head = Loc.Get(c.NameKey) + " · " + Status(done) + " · " + HikeFlyGame.CoinsText(c.Coins);
                string body = Loc.F(c.BriefKey, HikeChallenges.TargetName(c, region), Round(c.MinDistM), Round(c.MaxDistM));
                y = Line(content, rows, y, width, head, body, done);
            }
            return y;
        }

        /// <summary>Un défi pour la liste d'états (V33-LISIBILITE) : nom, consigne, fait ou non, récompense.</summary>
        public struct Item
        {
            public string Name, Brief;
            public bool Done;
            public int Coins;
        }

        /// <summary>Les défis sommets puis photos, avec leur état (l'onglet Défis les range : à faire d'abord, faits repliés).</summary>
        public static List<Item> Entries(RegionData region, ChallengeProgress progress)
        {
            var l = new List<Item>();
            foreach (var c in SummitChallenges.All())
                l.Add(new Item { Name = Loc.Get(c.NameKey), Done = progress.SummitDone(c.Id), Coins = c.Coins,
                                 Brief = Loc.F(c.BriefKey, Round(c.RadiusM), Round(c.AboveM), HikeChallenges.StartName(c, region), HikeChallenges.WalkHours(c, region)) });
            foreach (var c in PhotoChallenges.All())
                l.Add(new Item { Name = Loc.Get(c.NameKey), Done = progress.PhotoDone(c.Id), Coins = c.Coins,
                                 Brief = Loc.F(c.BriefKey, HikeChallenges.TargetName(c, region), Round(c.MinDistM), Round(c.MaxDistM)) });
            return l;
        }

        static string Status(bool done) => Loc.Get(done ? "MS_STATUS_DONE" : "MS_STATUS_TODO");

        static int Round(float m) => Mathf.RoundToInt(m);

        /// <summary>Une entrée : titre (fait ou à faire, récompense) puis le texte du défi. Hauteur selon le texte (v32, retouche :
        /// l'espagnol est plus long que la hauteur fixe d'avant, les entrées se chevauchaient).</summary>
        static float Line(RectTransform content, List<GameObject> rows, float y, float width, string head, string body, bool done)
        {
            var t = Widgets.Paragraph(content, "Defi", TextSize.Body, TL, TL, new Vector2(4f, -y), width - 8f,
                                      done ? UiTheme.ToneSuccess : UiTheme.TextPrimary);
            UiKit.SetText(t, head + "\n" + body);
            t.ForceMeshUpdate();
            float h = Mathf.Max(56f, t.preferredHeight + 8f);
            t.rectTransform.sizeDelta = new Vector2(width - 8f, h);
            rows.Add(t.gameObject);
            return y + h + 10f;
        }
    }
}
