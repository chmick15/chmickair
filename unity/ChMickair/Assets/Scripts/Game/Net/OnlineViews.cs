using System.Collections.Generic;
using ChMickair.Game.Competition;
using ChMickair.Game.Glider;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;

// Affichage des pilotes de la manche en ligne (chantier 3, étape 3). Aucun nouveau rendu : on instancie le rendu existant par son
// API publique (ParagliderView.Create, qui porte le pilote), sans toucher à PilotRig.
//   - pilotes HUMAINS distants : voile complète (ParagliderView) sur leur parapente simulé (NetPilot.Glider) + étiquette de pseudo ;
//   - IA de remplissage et pilotes remplacés : CompetitorViews (repère simple, polaire), comme les concurrents du solo.
// Le parapente du joueur est celui du jeu (ValleyBootstrap) : il n'est pas redessiné ici.
namespace ChMickair.Game.Net
{
    public sealed class OnlineViews
    {
        const float LabelAboveM = 7f;

        sealed class Human
        {
            public ParagliderView View;
            public TextMeshPro Label;
            public string Wing;
        }

        readonly Dictionary<NetPilot, Human> _humans = new Dictionary<NetPilot, Human>();
        readonly CompetitorViews _ai = new CompetitorViews();
        readonly Transform _root = new GameObject("PilotesEnLigne").transform;
        readonly Camera _cam;

        public OnlineViews(Camera cam) { _cam = cam; }

        public void Clear()
        {
            foreach (var h in _humans.Values) Destroy(h);
            _humans.Clear();
            _ai.Clear();
        }

        static void Destroy(Human h)
        {
            if (h.View != null) Object.Destroy(h.View.gameObject);
            if (h.Label != null) Object.Destroy(h.Label.gameObject);
        }

        /// <summary>Une image : crée les voiles manquantes des humains distants, retire celles des pilotes remplacés, met à jour les IA.</summary>
        public void Update(OnlineRound round)
        {
            if (round == null || round.Run == null) return;
            var region = round.Region;
            int phase = 0;
            foreach (var p in round.Pilots)
            {
                if (p.IsLocal) continue;
                _humans.TryGetValue(p, out var h);
                bool visible = !p.Replaced && p.Glider != null && !p.Abandoned;
                if (!visible)
                {
                    if (h != null) { Destroy(h); _humans.Remove(p); }
                    continue;
                }
                if (h == null)
                {
                    string wing = OnlineDisciplines.WingFor(round.Def, p.Entry, p.Index);
                    var view = ParagliderView.Create(null, p.Glider, CompetitorViews.DesignOf(wing));
                    view.GroundHeight = (x, z) => region.GroundAt(x, -z);   // repère Unity : z inversé
                    h = new Human { View = view, Wing = wing, Label = MakeLabel(p.Entry.Name) };
                    _humans[p] = h;
                }
                var pos = Conv.ToUnity(p.Glider.PilotWorldPosition());
                // Même cadence allégée que les concurrents du solo (recette du 23/12/2026 : à 6, chaque voile était refaite à chaque image).
                h.View.UpdateEvery = CompetitorViews.LodEvery(pos, round.Local?.Glider, h.View.VisibleLastFrame);
                h.View.UpdatePhase = phase++;
                if (h.View.Wing != null && h.View.Wing.Soft != null) h.View.Wing.Soft.SubstepCap = 1;
                h.Label.transform.position = pos + Vector3.up * LabelAboveM;
                if (_cam != null) h.Label.transform.rotation = _cam.transform.rotation;   // face à la caméra
            }
            _ai.Update(round.Run, region, round.Local?.Glider);
        }

        TextMeshPro MakeLabel(string text)
        {
            var go = new GameObject("Pseudo " + text);
            go.transform.SetParent(_root, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = UiKit.Font;
            t.text = text;
            t.fontSize = 6f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = UiTheme.Accent;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = 0.18f;
            t.outlineColor = new Color32(0, 0, 0, 220);
            return t;
        }
    }
}
