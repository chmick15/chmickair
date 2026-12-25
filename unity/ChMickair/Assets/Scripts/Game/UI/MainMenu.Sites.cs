using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChMickair.Game.Audio;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Shop;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChMickair.Game.UI
{
    // Partie « MainMenu.Sites.cs » de MainMenu (découpage du lot 0 : aucun changement de comportement).
    public sealed partial class MainMenu
    {

        /// <summary>Premier lancement (v18, lot A) : carte d'accueil sur « Aller à… » (gros bouton vers l'école). Le bouton
        /// n'agit qu'à pied ; la liste des destinations reste accessible par le lien en bas de la carte.</summary>
        void BuildWelcome(RectTransform page)
        {
            _welcome = UiKit.Obj(page, "Accueil", TL, TL, V(0f, 0f), new Vector2(ContentW, ContentH));
            var bg = UiKit.Box(_welcome, "Fond", PanelBase, TL, TL, V(0f, 0f), new Vector2(ContentW, ContentH), UiKit.Pixel);
            bg.raycastTarget = true;
            var title = UiKit.Label(_welcome, "Titre", "", UiTheme.Size(TextSize.Title), Head, TextAlignmentOptions.Center, TL, TL, V(0f, 2f), new Vector2(ContentW, 36f));
            _texts.Add((title, "WELCOME_TITLE"));
            // But du jeu en trois lignes (v19), avant le texte d'accueil.
            var pitch = UiKit.Paragraph(_welcome, "But du jeu", UiTheme.Size(TextSize.Caption), UiKit.Soft, TL, TL, V(60f, 40f), ContentW - 120f);
            _texts.Add((pitch, "MENU_PITCH"));
            var body = UiKit.Paragraph(_welcome, "Texte", UiTheme.Size(TextSize.Body), UiKit.Soft, TL, TL, V(60f, 120f), ContentW - 120f);
            _texts.Add((body, "WELCOME_BODY"));
            _welcomeGo = UiKit.PrimaryButton(_welcome, "", 22f, TL, TL, V((ContentW - 520f) / 2f, 230f), new Vector2(520f, 66f), () => GoToSchool());
            _texts.Add((_welcomeGo.GetComponentInChildren<TextMeshProUGUI>(), "WELCOME_GO"));
            var list = UiKit.Button(_welcome, "", 17f, TL, TL, V((ContentW - 340f) / 2f, 316f), new Vector2(340f, 40f), () => { _welcomeOpen = false; RefreshWelcome(); });
            _texts.Add((list.GetComponentInChildren<TextMeshProUGUI>(), "WELCOME_LIST"));
            _welcome.gameObject.SetActive(false);
        }


        /// <summary>Carte d'accueil visible au premier lancement tant qu'on ne l'a pas fermée ; son bouton n'est actif qu'à pied.</summary>
        void RefreshWelcome()
        {
            if (_welcome == null) return;
            bool on = PlayerInventory.FirstLaunch && _welcomeOpen;
            _welcome.gameObject.SetActive(on);
            if (_welcomeGo != null) UiKit.SetInteractable(_welcomeGo, _owner.CurrentMode == ValleyBootstrap.PlayMode.Hike);
        }


        /// <summary>Carte d'accueil : le moniteur est à l'école ; le menu se ferme et le joueur y est déposé à pied.</summary>
        void GoToSchool()
        {
            _welcomeOpen = false;
            var school = SchoolSite();
            if (school != null) SiteChosen?.Invoke(school);
        }


        /// <summary>Ligne « Reprendre où tu étais (<lieu>) » : active à pied, s'il existe une position enregistrée.
        /// v25 : sans position, la ligne n'est plus affichée (plus de « pas encore de position ») et la liste remonte.</summary>
        void RefreshResumeRow()
        {
            if (_resumeRow == null) return;
            string place = _owner.ResumePlaceName();
            bool hasPlace = place != null;
            _resumeRow.gameObject.SetActive(hasPlace);
            if (hasPlace) UiKit.SetText(_resumeText, Loc.F("RESUME_BUTTON", place));
            UiKit.SetInteractable(_resumeRow, _sitesOnFoot && hasPlace);
            if (_firstSite != null) UiKit.Link(_resumeRow, null, _firstSite, null, null);
            if (_sitesViewport == null || _sitesFade == null || _sitesBar == null) return;
            // Zone de la liste : sous la ligne (vy) ou, sans ligne, à sa place, un ResumeRowH plus haute.
            const float vw = ContentW - 14f, vh = SitesViewH - ResumeRowH, vy = SitesTop + ResumeRowH;
            float top = hasPlace ? vy : SitesTop, h = hasPlace ? vh : vh + ResumeRowH;
            UiKit.Move(_sitesViewport, V(0f, top));
            UiKit.Resize(_sitesViewport, new Vector2(vw, h));
            UiKit.Move(_sitesFade, V(0f, top + h - 44f));
            var bar = _sitesBar.transform as RectTransform;
            if (bar != null) { bar.anchoredPosition = V(ContentW - 6f, top); bar.sizeDelta = new Vector2(6f, h); }
        }


        // ------------------------------------------------------------------
        // Partir : sites par groupe, grille de deux colonnes, défilement
        // ------------------------------------------------------------------

        // Une ligne de la liste « Partir » : un site (POI).
        struct SiteRow
        {
            public Poi Target;
            public string Label, Type;
            public bool Secret;
        }


        void BuildSites(RectTransform page)
        {
            // Une seule région (la Vallée) : pas de sélecteur. Le but du jeu en trois lignes (v19), l'indice, puis la liste des sites.
            var pitch = UiKit.Paragraph(page, "But du jeu", UiTheme.Size(TextSize.Caption), UiKit.Soft, TL, TL, V(0f, 0f), ContentW);
            pitch.rectTransform.sizeDelta = new Vector2(ContentW, 72f);   // v24 : trois lignes (sinon 40 px : réduit à 150 %)
            _texts.Add((pitch, "MENU_PITCH"));
            _sitesHint = UiKit.Label(page, "Indice", "", UiTheme.Size(TextSize.Caption), UiKit.Muted, TextAlignmentOptions.MidlineLeft, TL, TL, V(0f, 78f), new Vector2(ContentW, 22f));
            _texts.Add((_sitesHint, "MENU_SITES_HINT"));
            const float vw = ContentW - 14f, vh = SitesViewH - ResumeRowH, vy = SitesTop + ResumeRowH;
            // Reprise (v19) : « Reprendre où tu étais (<lieu>) » en tête de « Aller à… » ; grisée hors de la marche.
            _resumeRow = UiKit.Button(page, "", UiTheme.Size(TextSize.Body), TL, TL, V(0f, SitesTop - 2f), new Vector2(vw, 40f), () => ResumeRequested?.Invoke());
            _resumeText = _resumeRow.GetComponentInChildren<TextMeshProUGUI>();
            Widgets.Style(_resumeRow, Role.Primary);   // kit : action à retenir (accent or)
            var viewport = UiKit.Obj(page, "Zone", TL, TL, V(0f, vy), new Vector2(vw, vh));
            _sitesViewport = viewport;
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(0f, 0f, 0f, 0.001f);
            var content = UiKit.Obj(viewport, "Contenu", TL, TL, Vector2.zero, new Vector2(vw, vh));
            _sitesContent = content;
            _sitesScroll = viewport.gameObject.AddComponent<ScrollRect>();
            ConfigureScroll(_sitesScroll, content, viewport, 36f);
            _sitesFade = UiKit.Box(page, "Fondu liste", PanelBase, TL, TL, V(0f, vy + vh - 44f), new Vector2(vw, 44f), UiKit.Fade).rectTransform;
            _sitesBar = UiKit.VScrollbar(page, "Defilement", TL, TL, V(ContentW - 6f, vy), new Vector2(6f, vh));
            _sitesScroll.verticalScrollbar = _sitesBar;
            _sitesScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }


        void RebuildSites()
        {
            foreach (var o in _sitesWidgets) if (o != null) UnityEngine.Object.Destroy(o);
            _sitesWidgets.Clear();
            _siteButtons.Clear();
            _firstSite = null;
            // « Aller à… » ne marche qu'à pied (v17) : en vol ou voile étalée, la liste est grisée et l'indice dit pourquoi.
            _sitesOnFoot = _owner.CurrentMode == ValleyBootstrap.PlayMode.Hike;
            UiKit.SetText(_sitesHint, Loc.Get(_sitesOnFoot ? "MENU_SITES_HINT" : "TELEPORT_LAND_FIRST"));
            _sitesHint.color = _sitesOnFoot ? UiKit.Muted : Warn;
            var region = _owner.Region;
            // Groupes non vides : villages, décollages, sommets, atterrissages.
            var groups = new System.Collections.Generic.List<(string Head, System.Collections.Generic.List<SiteRow> Rows)>
            {
                ("MENU_GROUP_VILLAGES", VillageRows(region)),
                ("MENU_GROUP_TAKEOFFS", PoiRows(region, "takeoff")),
                ("MENU_GROUP_SUMMITS", PoiRows(region, "summit")),
                ("MENU_GROUP_LANDINGS", PoiRows(region, "landing")),
                ("MENU_GROUP_COMP", HallRows()),
                ("UI3_GROUP_NPC", NpcRows()),
            };
            const float colW = (ContentW - 14f - 16f) / 2f, gap = 16f;
            float y = 0f;
            for (int row = 0; row * 2 < groups.Count; row++)
            {
                float rowH = 0f;
                for (int col = 0; col < 2 && row * 2 + col < groups.Count; col++)
                {
                    var g = groups[row * 2 + col];
                    rowH = Mathf.Max(rowH, BuildGroup(g.Head, g.Rows, col * (colW + gap), y, colW));
                }
                y += rowH + 16f;
            }
            // v25 : ↑/↓ (et manette) parcourent tous les lieux dans l'ordre de la liste ; le premier remonte à l'onglet.
            for (int i = 0; i < _siteButtons.Count; i++)
                UiKit.Link(_siteButtons[i], i == 0 ? _tabButtons[(int)Tab.Sites] : _siteButtons[i - 1], i + 1 < _siteButtons.Count ? _siteButtons[i + 1] : null);
            UiKit.Resize(_sitesContent, new Vector2(ContentW - 14f, Mathf.Max(y, SitesViewH) + 44f));
            UiKit.Move(_sitesContent, Vector2.zero);
            if (_firstSite != null) _firstOf[(int)Tab.Sites] = _firstSite;   // liens ↑/↓ : chaîne ci-dessus (v25)
            RefreshResumeRow();
        }


        /// <summary>Villages, plus l'école de vol libre (v16) : même destination que le moniteur Julien (E devant l'école).</summary>
        System.Collections.Generic.List<SiteRow> VillageRows(RegionData region)
        {
            var rows = PoiRows(region, "village");
            rows.AddRange(HamletRows());   // v28 : les hameaux sont des destinations comme les villages
            var school = SchoolSite();
            if (school != null)
            {
                var row = new SiteRow { Target = school, Label = Loc.PlaceName(school.Id, school.Name) + " — " + Loc.F("ALT_M", Math.Round(school.Y)), Type = "village" };
                // Tant qu'aucun brevet n'est obtenu, l'école est la première destination (v18, lot A).
                if (!_owner.Missions.Progress.HasAnyLicence) rows.Insert(0, row);
                else rows.Add(row);
            }
            return rows;
        }


        /// <summary>Hameaux (v28) : un lieu par hameau, à sa position (« Aller à… » y téléporte comme aux autres lieux).</summary>
        System.Collections.Generic.List<SiteRow> HamletRows()
        {
            var rows = new System.Collections.Generic.List<SiteRow>();
            if (_owner.Hamlets == null) return rows;
            foreach (var h in _owner.Hamlets.List)
                rows.Add(new SiteRow { Target = HamletSheet.PoiOf(h), Label = Loc.ShortName(Loc.PlaceName(h.Id, h.Name)) + " — " + Loc.F("ALT_M", Math.Round(h.Pos.Y)), Type = "village" });
            return rows;
        }


        /// <summary>Personnages (PNJ) : Théo, Lucie, Marcel… chacun à sa position actuelle (« Aller à… » y dépose le pilote, comme
        /// aux lieux). Le moniteur (école) et l'organisatrice (abri des compétitions) ont leur propre ligne ailleurs.</summary>
        System.Collections.Generic.List<SiteRow> NpcRows()
        {
            var rows = new System.Collections.Generic.List<SiteRow>();
            if (_owner.Npcs == null) return rows;
            foreach (var id in _owner.Npcs.Ids)
            {
                if (id == School.MonitorId || id == Npcs.Organiser) continue;
                if (!_owner.Npcs.Positions.TryGetValue(id, out var p)) continue;
                string name = HikeFlyGame.NpcName(id);
                var site = new Poi { Id = "pnj_" + id, Name = name, Type = "village", X = p.X, Y = p.Y, Z = p.Z };
                rows.Add(new SiteRow { Target = site, Label = name + " — " + Loc.F("ALT_M", Math.Round(p.Y)), Type = "npc" });
            }
            return rows;
        }


        /// <summary>Point d'arrivée devant l'école : à pied, à côté du moniteur, face à sa maison (School.EntrancePoint).</summary>
        Poi SchoolSite()
        {
            var hut = _owner.Layout.Buildings.Find(b => b.Group == School.MonitorId);
            if (hut == null || !_owner.Npcs.Positions.TryGetValue(School.MonitorId, out var npc)) return null;
            var (x, z, heading) = School.EntrancePoint(npc, hut.Pos);
            return new Poi { Id = "ecole_vol_libre", Name = Loc.Get("SCHOOL_NAME"), Type = "village", X = x, Y = npc.Y, Z = z, HeadingDeg = heading };
        }


        /// <summary>Bâtiment des compétitions (« Ir a… ») : l'abri de l'organisateur, à Saint-Aile. Le lieu n'est pas un POI de la
        /// région : il est créé ici à la position de l'organisateur (même téléportation que les autres sites).</summary>
        System.Collections.Generic.List<SiteRow> HallRows()
        {
            var rows = new System.Collections.Generic.List<SiteRow>();
            if (_owner.Npcs == null || !_owner.Npcs.Positions.TryGetValue(Npcs.Organiser, out var p)) return rows;
            var hall = new Poi { Id = "comp_hall", Name = Loc.Get("CP_HALL_NAME"), Type = "village", X = p.X, Y = p.Y, Z = p.Z };
            rows.Add(new SiteRow { Target = hall, Label = Loc.PlaceName(hall.Id, hall.Name) + " — " + Loc.F("ALT_M", Math.Round(p.Y)), Type = "village", Secret = false });
            return rows;
        }


        static System.Collections.Generic.List<SiteRow> PoiRows(RegionData region, string type)
        {
            var rows = new System.Collections.Generic.List<SiteRow>();
            foreach (var p in region.PoisOfType(type))
                // v24 : nom court (sans « · manche à air ») : la ligne tient dans la liste à 100 %.
                rows.Add(new SiteRow { Target = p, Label = Loc.ShortName(Loc.PlaceName(p.Id, p.Name)) + " — " + Loc.F("ALT_M", Math.Round(p.Y)), Type = type, Secret = p.Secret });
            return rows;
        }


        float BuildGroup(string headKey, System.Collections.Generic.List<SiteRow> rows, float x, float y, float w)
        {
            // V33-LISIBILITE : un groupe qui a des lieux secrets dit combien sont trouvés (« 2 / 5 trouvés ») ; un secret
            // trouvé porte la pastille « Secret trouvé » (état « nouveau »), un secret à trouver est une carte verrouillée.
            int secrets = 0, found = 0;
            foreach (var r in rows) if (r.Secret) { secrets++; if (_discovered(r.Target)) found++; }
            float cy = y + Widgets.GroupHeader(_sitesContent, Loc.Get(headKey), secrets > 0 ? Loc.F("V33L_COUNT_FOUND", found, secrets) : null,
                                                V(x, y), w, o => _sitesWidgets.Add(o));
            foreach (var row in rows)
            {
                var poi = row.Target;
                if (row.Secret && !_discovered(poi))
                {
                    // Secret non découvert : carte verrouillée (cadenas, condition écrite), sans action ; hors de la chaîne ↑/↓.
                    // Texte agrandi : même carte que les autres lieux (une ligne par texte) ; la carte d'état passait sur la suivante.
                    var locked = Stacked
                        ? Widgets.ListCard(_sitesContent, "???", Loc.Get("V33L_SECRET_LOCKED"), null, IconKind.Padlock, UiTheme.TextMuted, false,
                                           TL, TL, V(x, cy), new Vector2(w, SiteCardH), () => { })
                        : Widgets.StatusCard(_sitesContent, "???", Loc.Get("V33L_SECRET_LOCKED"), ItemStatus.Locked, null, false,
                                             TL, TL, V(x, cy), new Vector2(w, SiteCardH), () => { });
                    UiKit.SetInteractable(locked, false);
                    KeepReadableWhenDisabled(locked);
                    _sitesWidgets.Add(locked.gameObject);
                    cy += SiteCardH + SiteGap;
                    continue;
                }
                // Kit (lot 0) : chaque lieu est une carte (icône, nom, altitude) ; la liste et le focus restent ceux d'avant.
                SplitLabel(row.Label, out var name, out var alt);
                var b = Widgets.ListCard(_sitesContent, name, alt, null, SiteIcon(row), TypeColor(row.Type), false, TL, TL,
                                         V(x, cy), new Vector2(w, SiteCardH), () => SiteChosen?.Invoke(poi));
                if (row.Secret)
                {
                    var rt = (RectTransform)b.transform;
                    foreach (var n in new[] { "Titre", "Sous-titre" })
                        if (rt.Find(n) is RectTransform t) t.sizeDelta = new Vector2(t.sizeDelta.x - 144f, t.sizeDelta.y);
                    Widgets.StatusChip(rt, ItemStatus.New, Loc.Get("V33L_SECRET_FOUND"), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                                       new Vector2(-UiTheme.Space.Default, 0f), 144f);
                }
                // Hors marche (en vol, voile étalée) : lieux grisés, la raison est écrite en tête de la liste.
                UiKit.SetInteractable(b, _sitesOnFoot);
                KeepReadableWhenDisabled(b);
                UiKit.AddScrollFollow(b, _sitesScroll);
                _sitesWidgets.Add(b.gameObject);
                if (_firstSite == null) _firstSite = b;
                _siteButtons.Add(b);
                cy += SiteCardH + SiteGap;
            }
            return cy - y;
        }

        /// <summary>Carte désactivée lisible (V33-LISIBILITE) : la teinte « désactivé » du kit (gris à 40 %) noircissait la
        /// carte sombre ; elle garde son fond, à demi atténué, et son texte reste lisible.</summary>
        static void KeepReadableWhenDisabled(Button b)
        {
            var c = b.colors;
            c.disabledColor = new Color(1f, 1f, 1f, 0.7f);
            b.colors = c;
        }

        /// <summary>Hauteur d'une carte de lieu et écart entre deux cartes (px de référence).</summary>
        const float SiteCardH = 56f, SiteGap = 8f;

        /// <summary>Libellé « Nom — altitude » coupé en nom et altitude (même texte qu'avant : le séparateur est « — »).</summary>
        static void SplitLabel(string label, out string name, out string alt)
        {
            int i = label.IndexOf(" — ", StringComparison.Ordinal);
            if (i < 0) { name = label; alt = ""; return; }
            name = label.Substring(0, i);
            alt = label.Substring(i + 3);
        }

        /// <summary>Icône d'un lieu : école, lieu de concours, puis type (décollage, atterrissage, sommet, village).</summary>
        static IconKind SiteIcon(SiteRow row)
        {
            if (row.Target != null && row.Target.Id == "comp_hall") return IconKind.Trophy;
            if (row.Target != null && row.Target.Id == "ecole_vol_libre") return IconKind.School;
            switch (row.Type)
            {
                case "npc": return IconKind.Npc;
                case "takeoff": return IconKind.Takeoff;
                case "landing": return IconKind.Landing;
                case "summit": return IconKind.Mountain;
                default: return IconKind.Village;
            }
        }


        /// <summary>Couleur des icônes de lieu : une seule, neutre (palette 60 / 30 / 10 : la forme de l'icône distingue le type,
        /// la couleur ne sert plus de décor ; l'accent reste réservé à la sélection et aux actions).</summary>
        static Color TypeColor(string type) => UiTheme.TextPrimary;
    }
}
