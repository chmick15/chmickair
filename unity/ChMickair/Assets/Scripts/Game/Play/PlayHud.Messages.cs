using System;
using System.Collections.Generic;
using ChMickair.Game.Competition;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using SN = System.Numerics;

namespace ChMickair.Game.Play
{
    // Partie « PlayHud.Messages.cs » de PlayHud (découpage du lot 0 : aucun changement de comportement).
    public sealed partial class PlayHud
    {

        /// <summary>v26 : toast de ramassage (objet, pièces gagnées) : une file propre, un message à la fois, en bas au centre.</summary>
        void BuildPickups(Transform r)
        {
            _pickupBox = UiKit.Panel(r, "Toast", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, MessageZones.ToastBottomHike), new Vector2(MessageZones.ToastWidth, MessageZones.ToastHeight), 0.92f).rectTransform;
            _pickupBar = UiKit.Box(_pickupBox, "Bordure", UiKit.Gold, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(5f, 46f));
            _pickupBar.raycastTarget = false;
            _pickupIcon = UiKit.Box(_pickupBox, "Icone", UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(22f, 22f), UiKit.Circle);
            _pickupIcon.raycastTarget = false;
            _pickupRing = UiKit.Box(_pickupIcon.transform, "Anneau", Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f), UiKit.RingOf(0.2f));
            _pickupRing.raycastTarget = false;
            _pickupRing.gameObject.SetActive(false);
            _pickupTxt = UiKit.Label(_pickupBox, "Texte", "", 18f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                     new Vector2(50f, -11f), new Vector2(376f, 24f), true);
            // Charte : jamais de troncature (« … ») : le texte passe à la ligne et le cadre grandit avec lui (RefreshPickupsAndAdvice).
            _pickupTxt.textWrappingMode = TextWrappingModes.Normal;
            _pickupTxt.overflowMode = TextOverflowModes.Overflow;
            UiKit.Rebase(_pickupTxt);
            _pickupBox.gameObject.SetActive(false);
        }


        /// <summary>v26 : conseil du moniteur (à pied) : bandeau cyan au bas, étiquette « CONSEIL », texte sur deux lignes au plus.</summary>
        void BuildAdvice(Transform r)
        {
            _adviceBox = UiKit.Panel(r, "Conseil", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, MessageZones.TipBottomHike), new Vector2(MessageZones.TipWidth, MessageZones.TipHeight), 0.92f).rectTransform;
            _adviceBar = UiKit.Box(_adviceBox, "Bordure", UiKit.Cyan, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, new Vector2(5f, 58f));
            _adviceBar.raycastTarget = false;
            _adviceTag = UiKit.Label(_adviceBox, "Etiquette", "", 13f, UiKit.Cyan, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                     new Vector2(18f, -7f), new Vector2(620f, 18f), true);
            _adviceTxt = UiKit.Paragraph(_adviceBox, "Texte", 16f, UiKit.Soft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(18f, -26f), 628f);
            _adviceBox.gameObject.SetActive(false);
        }


        /// <summary>Toast de ramassage (v26) : pièces gagnées, objet trouvé, pièce spéciale. Sa propre file, à côté du message du haut.</summary>
        public void Pickup(string text, PickupKind kind, float seconds = 3f) => _pickups.Post(text, seconds, MessageKind.Toast, (int)kind);


        /// <summary>Conseil du moniteur (v26) : bandeau du bas, à pied. Sa propre file ; un conseil reste lisible sept secondes.
        /// V33-RETRY-POSE : `anyMode` : conseil de reprise, montré aussi en mode parapente (au-dessus des invites de la voile).</summary>
        public void Advice(string text, float seconds = 7f, bool anyMode = false) => _advice.Post(text, seconds, MessageKind.Event, anyMode ? 1 : 0, anyMode ? MessageScope.Any : MessageScope.OnFoot);

        /// <summary>V33-RETRY-POSE : Échap / B referment le conseil affiché. Renvoie vrai si la touche a servi.</summary>
        public bool DismissAdvice()
        {
            if (_advice.Current == null || !_adviceBox.gameObject.activeSelf) return false;
            _advice.ClearAll();
            _adviceBox.gameObject.SetActive(false);
            return true;
        }

        /// <summary>Le bandeau conseil est à l'écran (essais en jeu).</summary>
        public bool AdviceShown => _adviceBox != null && _adviceBox.gameObject.activeSelf;
        /// <summary>Cadre du bandeau conseil (essais en jeu : chevauchement avec les invites).</summary>
        public RectTransform AdviceRect => _adviceBox;


        bool _toastInFlight, _toastPlaced;

        /// <summary>Lot 1 : le toast d'objet est dans une colonne latérale, en bas à gauche en vol (au-dessus de la pastille
        /// « F1 : touches »), et au centre bas à pied. Replacé seulement au changement de mode.</summary>
        void PlaceToast(bool flight)
        {
            if (_toastPlaced && _toastInFlight == flight) return;
            _toastPlaced = true;
            _toastInFlight = flight;
            if (flight) UiKit.Place(_pickupBox, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, MessageZones.ToastBottomFlight), new Vector2(MessageZones.ToastWidth, MessageZones.ToastHeight));
            else UiKit.Place(_pickupBox, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, MessageZones.ToastBottomHike), new Vector2(MessageZones.ToastWidth, MessageZones.ToastHeight));
        }

        /// <summary>Toast et conseil (v26) : mise à jour chaque image (fondu, icône, texte, cadre selon le texte).</summary>
        void RefreshPickupsAndAdvice(float dt, bool hike, bool modal)
        {
            PlaceToast(!hike);
            // v27 : menu ou fenêtre ouverts (HUD caché) : les minuteries des toasts et des conseils se figent, rien ne s'écoule.
            if (!modal)
            {
                _pickups.Tick(dt);
                // Charte : le conseil attend (minuterie figée) tant qu'une progression ou une alerte de sécurité occupe l'écran.
                if (MessageArbiter.Allowed(MessageRole.Tip, ActiveMessageRoles())) _advice.Tick(dt);
            }
            var p = _pickups.Current;
            bool show = p != null && !modal;
            if (_pickupBox.gameObject.activeSelf != show) _pickupBox.gameObject.SetActive(show);
            if (show)
            {
                float fade = Mathf.Clamp01(p.Left / 0.5f) * Mathf.Clamp01((p.Total - p.Left) / 0.2f);
                var kind = (PickupKind)p.Tag;
                Color c = PickupColor(kind);
                if (kind != _pickupShown)
                {
                    _pickupShown = kind;
                    _pickupIcon.sprite = kind == PickupKind.Item ? null : UiKit.Circle;
                    _pickupIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, kind == PickupKind.Item ? 45f : 0f);
                    _pickupIcon.rectTransform.sizeDelta = kind == PickupKind.Item ? new Vector2(18f, 18f) : new Vector2(22f, 22f);
                    _pickupRing.gameObject.SetActive(kind == PickupKind.Special);
                }
                _pickupBox.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.07f, 0.92f * fade);
                _pickupBar.color = new Color(c.r, c.g, c.b, fade);
                _pickupIcon.color = new Color(c.r, c.g, c.b, fade);
                _pickupRing.color = new Color(1f, 1f, 1f, fade);
                if (_pickupTxt.text != p.Text)
                {
                    UiKit.SetText(_pickupTxt, p.Text);
                    // Hauteur selon le texte (jamais coupé) : rembourrage 8 px haut et bas (texte de 18 px), borne basse = zone nominale.
                    _pickupTxt.ForceMeshUpdate();
                    float th = Mathf.Max(MessageZones.ToastHeight, MessageZones.BlockHeight(Mathf.Ceil(_pickupTxt.preferredHeight), 18f, 24f, 160f));
                    _pickupBox.sizeDelta = new Vector2(MessageZones.ToastWidth, th);
                    _pickupBar.rectTransform.sizeDelta = new Vector2(5f, th);
                    var tr = _pickupTxt.rectTransform;
                    tr.anchoredPosition = new Vector2(50f, -(th - Mathf.Ceil(_pickupTxt.preferredHeight)) * 0.5f);
                    tr.sizeDelta = new Vector2(MessageZones.ToastWidth - 64f, Mathf.Ceil(_pickupTxt.preferredHeight));
                    _pickupIcon.rectTransform.anchoredPosition = new Vector2(24f, 0f);
                }
                _pickupTxt.color = new Color(UiKit.Soft.r, UiKit.Soft.g, UiKit.Soft.b, fade);
            }
            var a = _advice.Current;
            bool showA = a != null && (hike || a.Tag == 1) && !modal && MessageArbiter.Allowed(MessageRole.Tip, ActiveMessageRoles());
            // V33-RETRY-POSE : en mode parapente, au-dessus des invites de la voile (232 + 44 px) et sous le centre de l'écran.
            float adviceY = hike ? MessageZones.TipBottomHike : MessageZones.TipBottomFlight;
            if (!Mathf.Approximately(_adviceBox.anchoredPosition.y, adviceY)) _adviceBox.anchoredPosition = new Vector2(0f, adviceY);
            if (_adviceBox.gameObject.activeSelf != showA) _adviceBox.gameObject.SetActive(showA);
            if (!showA) return;
            float fadeA = Mathf.Clamp01(a.Left / 0.8f) * Mathf.Clamp01((a.Total - a.Left) / 0.25f);
            if (_adviceTxt.text != a.Text)
            {
                UiKit.SetText(_adviceTag, Loc.Get("ADVICE_TAG"));
                UiKit.SetText(_adviceTxt, a.Text);
                _adviceTxt.ForceMeshUpdate();
                float h = Mathf.Max(MessageZones.TipHeight, 32f + Mathf.Ceil(_adviceTxt.preferredHeight));
                _adviceBox.sizeDelta = new Vector2(MessageZones.TipWidth, h);
                _adviceBar.rectTransform.sizeDelta = new Vector2(5f, h);
            }
            _adviceBox.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.08f, 0.92f * fadeA);
            _adviceBar.color = new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, fadeA);
            _adviceTag.color = new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, fadeA);
            _adviceTxt.color = new Color(UiKit.Soft.r, UiKit.Soft.g, UiKit.Soft.b, fadeA);
        }


        static Color PickupColor(PickupKind k)
        {
            switch (k)
            {
                case PickupKind.Item: return UiKit.Cyan;
                case PickupKind.Special: return MapColors.SpecialCoin;
                default: return UiKit.Gold;
            }
        }


        /// <summary>Message de l'écran (une seule file, v18) : accueil, toast ou événement. `kind` règle la priorité : un message
        /// plus important interrompt l'autre, qui reprend ensuite ; un « Crash » est retiré quand on revole.</summary>
        public void Message(string text, float seconds = 4f, MessageKind kind = MessageKind.Toast, MessageScope scope = MessageScope.Any)
        {
            _queue.Post(text, seconds, kind, 0, scope);
            _message.text = _queue.Text;
        }


        /// <summary>V34 : le pilote change de lieu (téléportation, départ de leçon) : les messages éphémères d'avant (accueil, toasts, événements)
        /// et les conseils de marche sont retirés ; les alertes (Crash) et les objectifs restent.</summary>
        public void Relocated()
        {
            _queue.SetContext(MessageScope.OnFoot);   // le pilote est remis à pied : le toast d'arrivée posé juste après est de portée À pied
            _advice.SetContext(MessageScope.OnFoot);
            _queue.ClearTransient();
            _advice.ClearScope(MessageScope.OnFoot);
            _message.text = _queue.Text;
        }

        /// <summary>Efface le message affiché et ceux en attente (v25.4 : au redémarrage d'une leçon ou d'une mission, l'ancien
        /// résultat ne reste pas à l'écran).</summary>
        public void ClearMessages()
        {
            _queue.ClearAll();
            _pickups.ClearAll();
            _advice.ClearAll();
            _message.text = _queue.Text;
        }


        /// <summary>v27 : applique le style de la ligne du haut quand il change (couleur du texte, cadre, pastille ou anneau).
        /// Le fondu (couleur et alpha) est mis à jour à chaque image dans Refresh.</summary>
        void ApplyMessageStyle(MessageStyle s)
        {
            if (s == _msgStyleShown) return;
            _msgStyleShown = s;
            bool alert = s == MessageStyle.Alert, objective = s == MessageStyle.Objective;
            _msgTint = alert ? AlertTint : objective ? UiKit.Cyan : UiKit.Gold;
            if (_msgBg != null) _msgBg.color = alert ? AlertFill : objective ? ObjectiveFill : UiKit.BackingColor;
            if (_msgOutline != null)
            {
                _msgOutline.effectColor = _msgTint;
                _msgOutline.enabled = s != MessageStyle.Info;
            }
            _msgIcon.gameObject.SetActive(s != MessageStyle.Info);
            _msgIcon.sprite = objective ? UiKit.RingOf(0.2f) : UiKit.Circle;
            _msgBang.gameObject.SetActive(alert);
        }


        /// <summary>Position fixe de la ligne de messages (v18, lot A). À pied : sous le guide, au centre, hors du titre et des
        /// stats (à gauche). En vol : en haut au centre (le titre est masqué), au-dessus de l'aide des commandes.</summary>
        void PlaceMessage(bool hike)
        {
            // V33-RETRY-POSE : taille de titre de section du thème (Heading, 21) ; avant 22 / 24 px, 36 à 150 %.
            UiKit.SetBaseSize(_message, UiTheme.Size(TextSize.Heading));
        }
    }
}
