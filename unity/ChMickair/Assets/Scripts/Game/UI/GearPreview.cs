using System;
using System.Collections.Generic;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Aperçu 3D du pilote équipé, partagé par la boutique et le menu Équipement.
//
// Une scène à part, loin de la vallée (couche « Apercu3D », hors de la caméra principale) : un pilote (PilotRig)
// dans sa sellette, debout (tenue) ou sous sa voile gonflée (ParagliderView, voile de la simulation à sa vraie taille
// et forme : la mini est nettement plus petite). Le tout est rendu dans une RenderTexture, affichée par un RawImage.
// Fond : dégradé neutre (sphère intérieure). Éclairage : une lumière ponctuelle douce, suspendue près de la caméra
// (portée limitée à l'aperçu) ; le soleil de la vallée reste présent, les ombres de la scène sont coupées.
// Coût : rien n'est rendu tant que l'aperçu n'est pas visible (racine désactivée), et la voile n'est reconstruite
// que si l'article ou le coloris de la voile change.
//
// Rotation : glisser à la souris, stick droit, ou Orbit() ; zoom : molette ou Zoom().
// Une instance par écran (Get), chacune avec sa RenderTexture à la proportion de son cadre.
namespace ChMickair.Game.UI
{
    /// <summary>Cadrage : pilote entier debout (Pilot), tenue rapprochée sur le buste, sellette, casque et gants (Outfit), ou
    /// voile avec le pilote suspendu dessous à l'échelle, vue de trois quarts (Wing). Harness (v23) : pilote assis de trois
    /// quarts arrière, la sellette entière (airbag de dos, cocon) ; c'est le cadrage des sellettes, boutique et équipement.</summary>
    /// <summary>v25 : Head (casque), Legs (pantalon), Feet (chaussures) : la zone de l'article choisi, pilote debout.</summary>
    public enum GearShot { Pilot, Outfit, Wing, Accessories, Harness, Head, Legs, Feet }

    /// <summary>Ce que l'aperçu montre : couleurs et formes des vêtements (sellette, veste, casque, gants, pantalon, chaussures,
    /// veste de marche), voile (fiche et dessin).</summary>
    public struct GearPreviewLook
    {
        public Color Jacket, Glove, Helmet, Harness, Pants, Boot, Softshell;
        /// <summary>Couvre-chef et tour de cou (agent 3/3) ; HeadwearInstead : le couvre-chef essayé remplace le casque.</summary>
        public Color Headwear, Neck;
        public bool HeadwearInstead;
        /// <summary>Formes portées (modèles de vêtements) : le pilote de l'aperçu est refait si elles changent.</summary>
        public OutfitStyles Styles;
        public WingSpec Wing;
        public WingDesign Design;
        /// <summary>Accessoires emportés, visibles sur le pilote (lunettes, vario de poignet, GPS, radio).</summary>
        public PilotAccessories Acc;
        /// <summary>Signature de la voile (article et coloris) : la voile n'est reconstruite que si elle change.</summary>
        public string WingSig;
    }

    public sealed class GearPreview
    {
        /// <summary>Couche de l'aperçu (non nommée dans les réglages du projet ; retirée de la caméra principale).</summary>
        public const int Layer = 8;
        /// <summary>Champ de vision vertical (degrés).</summary>
        public const float Fov = 30f;
        /// <summary>Intensité de la lumière douce à distance 1 (× distance² à la prise de vue).</summary>
        const float KeyIntensity = 1.4f;
        const float MinZoom = 0.35f, MaxZoom = 2.2f;
        /// <summary>Cadrage de la voile (v20) : vue de DESSUS par défaut (pitch positif : la caméra est au-dessus), ou DESSOUS
        /// (bouton « Dessous ») ; trois quarts arrière (yaw) pour le relief de la toile. Le cadre tient la sphère qui contient
        /// toute la toile (rayon = 0,52 × envergure à plat) : rien ne sort du cadre, quel que soit l'angle. Le pilote est pendu
        /// dessous, hors du premier plan.</summary>
        const float WingFocusY = 3.0f, WingYaw = 215f, WingTopPitch = 66f, WingUnderPitch = -30f, WingRadius = 0.52f;
        const float PilotYaw = 0f, PilotPitch = 8f;
        /// <summary>Cadrage de la sellette (v23) : trois quarts arrière (l'airbag et le dossier visibles, la veste derrière eux),
        /// le cadre tient la boîte de la sellette avec une marge.</summary>
        const float HarnessYaw = 140f, HarnessPitch = 8f, HarnessMargin = 1.12f;
        /// <summary>Tenue rapprochée : le buste, la sellette, le casque et les gants occupent le cadre. Accessoires (v20) :
        /// tête, poignet et sellette, un peu plus serré.</summary>
        const float OutfitPitch = 4f, OutfitFill = 0.62f, AccessoriesFill = 0.5f;
        const float MinPitch = -40f, MaxPitch = 70f;
        /// <summary>Marge du cadrage d'une zone d'article (tête, jambes, pieds) : la zone occupe ~80 % du cadre.</summary>
        const float ZoneMargin = 1.25f;

        static readonly Dictionary<string, GearPreview> Stages = new Dictionary<string, GearPreview>();

        /// <summary>Aperçu nommé (un par écran), créé à la première demande ou recréé après un changement de scène.
        /// origin : emplacement hors de la vallée (sous le relief, loin des autres). La taille de la RenderTexture est
        /// celle de la première demande : un RawImage garde sa texture, donc une taille différente n'en crée pas une autre.</summary>
        public static GearPreview Get(string name, Vector3 origin, int width, int height, Camera mainCamera)
        {
            if (!Stages.TryGetValue(name, out var s) || !s.Alive)
            {
                if (s != null) s.Dispose();
                s = new GearPreview(origin, width, height);
                Stages[name] = s;
            }
            // La caméra principale ne voit pas la couche de l'aperçu.
            if (mainCamera != null) mainCamera.cullingMask &= ~(1 << Layer);
            return s;
        }

        /// <summary>Cadrage voulu pour un article : la voile pour une voile, le pilote pour le reste.</summary>
        public static GearShot ShotOf(ChMickair.Sim.ShopSlot slot)
            => slot == ChMickair.Sim.ShopSlot.Wing ? GearShot.Wing
             : slot == ChMickair.Sim.ShopSlot.Harness ? GearShot.Harness          // v23 : la sellette, entière, assise
             : slot == ChMickair.Sim.ShopSlot.Accessory ? GearShot.Accessories   // v20 : gros plan tête, poignet, sellette
             : GearShot.Pilot;

        /// <summary>Cadrage de la boutique pour un article (v25) : la zone qu'il habille (tête pour le casque, jambes pour le
        /// pantalon, pieds pour les chaussures, buste pour la veste et les gants), puis le cadrage de la catégorie. Les
        /// vignettes gardent ShotOf.</summary>
        public static GearShot ZoneShotOf(ChMickair.Sim.ShopSlot slot)
            => slot == ChMickair.Sim.ShopSlot.Helmet || slot == ChMickair.Sim.ShopSlot.Headwear || slot == ChMickair.Sim.ShopSlot.Neck ? GearShot.Head
             : slot == ChMickair.Sim.ShopSlot.Pants ? GearShot.Legs
             : slot == ChMickair.Sim.ShopSlot.Shoes ? GearShot.Feet
             : slot == ChMickair.Sim.ShopSlot.Jacket || slot == ChMickair.Sim.ShopSlot.Softshell
               || slot == ChMickair.Sim.ShopSlot.Gloves ? GearShot.Outfit
             : ShotOf(slot);

        public readonly int Width, Height;
        public readonly RenderTexture Texture;
        readonly GameObject _root, _model;
        readonly Camera _cam;
        readonly Light _key;
        readonly Material _backdropMat;
        ParagliderView _view;
        string _sig = "";
        GearShot _shot = GearShot.Pilot;
        bool _framed;
        Vector3 _focus;
        float _dist = 4f;
        float _yaw, _pitch = PilotPitch, _zoom = 1f;
        float _span = 11.6f, _projSpan = 9.3f;
        readonly Transform _ruler, _rulerBar, _rulerEndA, _rulerEndB;
        readonly GameObject _sky, _floor;
        bool _thumb;
        /// <summary>Dernier aspect montré (Show) : le rendu des vignettes le remet en place après avoir changé l'état partagé.</summary>
        GearPreviewLook _look;
        bool _hasLook;
        /// <summary>Vrai pendant le rendu en file des vignettes (GearThumbs) : l'état des matières est partagé par toutes les
        /// scènes, donc les autres aperçus ne se rendent pas tant que la file tourne (ils gardent leur dernière image).</summary>
        public static bool Busy;
        static readonly Color BackdropClear = new Color(0.1f, 0.11f, 0.12f, 1f);

        public bool Alive => _root != null;
        public bool Visible { get; private set; }
        public GearShot Shot => _shot;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public float ZoomLevel => _zoom;
        /// <summary>Envergure à plat de la voile montrée (m), pour l'indication d'échelle ; 0 pour un pilote seul.</summary>
        public float WingSpan => _shot == GearShot.Wing ? _span : 0f;

        GearPreview(Vector3 origin, int width, int height)
        {
            Width = width;
            Height = height;
            Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "GearPreview_" + width + "x" + height,
                antiAliasing = 4,
                useMipMap = false,
                autoGenerateMips = false,
            };
            Texture.Create();

            _root = new GameObject("Apercu tenue");
            _root.transform.position = origin;
            _root.AddComponent<GearStageDriver>().Owner = this;

            _model = new GameObject("Modele");
            _model.transform.SetParent(_root.transform, false);

            var camGo = new GameObject("Camera apercu");
            camGo.transform.SetParent(_root.transform, false);
            _cam = camGo.AddComponent<Camera>();
            // Caméra de prévisualisation (v20) : la forêt (ForestStreamer) et les systèmes de scène ne réagissent qu'aux caméras de jeu.
            _cam.cameraType = CameraType.Preview;
            _cam.enabled = false;                       // rendu piloté par Tick (Camera.Render), une fois par image
            _cam.cullingMask = 1 << Layer;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = BackdropClear;
            _cam.fieldOfView = Fov;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 400f;
            _cam.targetTexture = Texture;

            var lightGo = new GameObject("Lumiere douce");
            lightGo.transform.SetParent(camGo.transform, false);
            _key = lightGo.AddComponent<Light>();
            _key.type = LightType.Point;
            _key.color = new Color(1f, 0.97f, 0.93f, 1f);
            _key.shadows = LightShadows.None;
            _key.intensity = KeyIntensity;
            _key.range = 40f;

            _backdropMat = BackdropMaterial();
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "Fond";
            sky.transform.SetParent(_root.transform, false);
            sky.transform.localPosition = new Vector3(0f, 4f, 0f);
            sky.transform.localScale = Vector3.one * 240f;
            sky.GetComponent<Renderer>().sharedMaterial = _backdropMat;
            Kill(sky.GetComponent<Collider>());
            _sky = sky;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Sol";
            floor.transform.SetParent(_root.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.98f, 0f);
            floor.transform.localScale = new Vector3(0.85f, 0.01f, 0.85f);
            floor.GetComponent<Renderer>().sharedMaterial = GliderMaterials.Lit("PreviewFloor", new Color(0.13f, 0.14f, 0.15f), 0.35f);
            Kill(floor.GetComponent<Collider>());
            _floor = floor;

            // Règle d'échelle au sol (envergure réelle) : visible avec la voile.
            var rulerMat = GliderMaterials.Lit("PreviewRuler", new Color(0.95f, 0.82f, 0.25f), 0.25f);
            _ruler = new GameObject("Regle envergure").transform;
            _ruler.SetParent(_root.transform, false);
            _ruler.localPosition = new Vector3(0f, -0.95f, -2.2f);
            _rulerBar = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            _rulerBar.SetParent(_ruler, false);
            _rulerEndA = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            _rulerEndA.SetParent(_ruler, false);
            _rulerEndB = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            _rulerEndB.SetParent(_ruler, false);
            foreach (var t in new[] { _rulerBar, _rulerEndA, _rulerEndB })
            {
                t.GetComponent<Renderer>().sharedMaterial = rulerMat;
                Kill(t.GetComponent<Collider>());
            }
            _rulerEndA.localScale = new Vector3(0.03f, 0.3f, 0.03f);
            _rulerEndB.localScale = new Vector3(0.03f, 0.3f, 0.03f);
            _ruler.gameObject.SetActive(false);

            SetLayers(_root.transform, false);
            _root.SetActive(false);
        }

        public void Dispose()
        {
            if (Texture != null) Texture.Release();
            if (_root != null) Kill(_root);
        }

        /// <summary>Vignettes (v21) : fond transparent (ni ciel ni sol) et sans règle d'échelle, pour que le pilote ou la voile
        /// se détache sur la ligne de la liste. Désactivé : l'aperçu garde son décor.</summary>
        public void SetThumbnailMode(bool on)
        {
            if (!Alive) return;
            _thumb = on;
            _sky.SetActive(!on);
            _floor.SetActive(!on);
            _cam.backgroundColor = on ? new Color(0f, 0f, 0f, 0f) : BackdropClear;
            UpdateRuler();
        }

        /// <summary>Affiche ou masque l'aperçu. Masqué : rien n'est calculé ni rendu.</summary>
        public void SetVisible(bool on)
        {
            if (!Alive || on == Visible) return;
            Visible = on;
            _root.SetActive(on);
            UpdateRuler();
            if (on) Tick(0f);
        }

        /// <summary>Montre le pilote (ou sa voile) avec ces couleurs. Reconstruit la voile si elle a changé ; une voile ou un
        /// cadrage nouveau repart du cadrage voulu (trois quarts arrière pour la voile, de face pour le pilote).</summary>
        public void Show(GearPreviewLook look, GearShot shot)
        {
            if (!Alive) return;
            bool wingChanged = _view == null || _sig != look.WingSig;
            if (wingChanged) Rebuild(look);
            _look = look;
            _hasLook = true;
            ApplyLook(look);
            if (shot != _shot || wingChanged)
            {
                _yaw = shot == GearShot.Wing ? WingYaw : shot == GearShot.Harness ? HarnessYaw : PilotYaw;
                _pitch = PitchOf(shot);
                _zoom = 1f;
            }
            _shot = shot;
            // Tenue (pilote entier ou rapprochée) : pilote debout, voile rangée (la vue ne la dessine pas). Voile : vol, gonflée.
            // Sellette (v23) : pilote assis, voile rangée (la sellette n'existe pas debout : ni assise, ni dossier, ni cockpit).
            _view.Pose = shot == GearShot.Wing
                ? new GliderPose()
                : shot == GearShot.Harness
                    ? new GliderPose { WingPacked = true }
                    : new GliderPose { WingPacked = true, Standing = true };
            _framed = false;
            _view.StepTime = 0f;
            _view.Refresh();
            UpdateRuler();
            if (Visible) Tick(0f);
        }

        /// <summary>Met en place les couleurs et formes de ce look sur les matières et pilotes partagés (sans rien rendre).</summary>
        static void ApplyLook(GearPreviewLook look)
        {
            PilotRig.SetGearColors(look.Jacket, look.Glove, look.Helmet);
            PilotRig.SetHarnessColor(look.Harness);
            PilotRig.SetWearColors(look.Pants, look.Boot, look.Softshell);
            PilotRig.SetHeadwearColors(look.Headwear, look.Neck);
            PilotRig.SetHeadwearInstead(look.HeadwearInstead);
            PilotRig.SetGearStyles(look.Styles);     // avant Rebuild : la voile et le pilote neufs prennent ces formes
            PilotRig.SetAccessories(look.Acc);       // accessoires visibles (refait le pilote seulement s'ils changent)
        }

        /// <summary>Remet le look de cet aperçu en place (les vignettes l'ont changé le temps de leur rendu). Sans effet si
        /// rien n'a encore été montré ; les setters ne refont le pilote que si une forme a réellement changé.</summary>
        public void Reapply()
        {
            if (Alive && _hasLook) ApplyLook(_look);
        }

        /// <summary>Remet en place le look de chaque aperçu affiché (fin du rendu des vignettes).</summary>
        public static void ReapplyVisible()
        {
            foreach (var s in Stages.Values)
                if (s != null && s.Alive && s.Visible && !s._thumb) s.Reapply();
        }

        /// <summary>Hauteur de caméra d'un cadrage : la voile de dessus (ou de dessous, si demandé), le pilote de face.</summary>
        float PitchOf(GearShot shot)
        {
            if (shot == GearShot.Wing) return Under ? WingUnderPitch : WingTopPitch;
            if (shot == GearShot.Harness) return HarnessPitch;
            return shot == GearShot.Outfit || shot == GearShot.Accessories || shot == GearShot.Head ? OutfitPitch : PilotPitch;
        }

        /// <summary>Voile vue de dessous (v20, bouton « Dessous ») ou de dessus (défaut). Sans effet sur les autres cadrages.</summary>
        public void SetUnder(bool on)
        {
            Under = on;
            if (_shot != GearShot.Wing) return;
            _pitch = PitchOf(GearShot.Wing);
            if (Visible) Tick(0f);
        }

        /// <summary>Vrai : la voile est vue de dessous.</summary>
        public bool Under { get; private set; }

        void UpdateRuler()
        {
            bool wing = _shot == GearShot.Wing;
            _ruler.gameObject.SetActive(wing && Visible && !_thumb);
            if (!wing) return;
            _rulerBar.localScale = new Vector3(_span, 0.02f, 0.02f);
            _rulerEndA.localPosition = new Vector3(-_span * 0.5f, 0.12f, 0f);
            _rulerEndB.localPosition = new Vector3(_span * 0.5f, 0.12f, 0f);
        }

        /// <summary>Fait tourner l'aperçu (degrés) autour du pilote.</summary>
        public void Orbit(float dYaw, float dPitch)
        {
            _yaw = Mathf.Repeat(_yaw + dYaw, 360f);
            _pitch = Mathf.Clamp(_pitch + dPitch, MinPitch, MaxPitch);
        }

        /// <summary>Multiplie le zoom (factor &lt; 1 : plus près).</summary>
        public void Zoom(float factor) => _zoom = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);

        /// <summary>Cadrage voulu (captures et réinitialisation).</summary>
        public void SetView(float yaw, float pitch, float zoom)
        {
            _yaw = Mathf.Repeat(yaw, 360f);
            _pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            _zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
        }

        /// <summary>Une image de l'aperçu : animation de la voile (dt), cadrage, lumière, rendu dans la RenderTexture.</summary>
        public void Tick(float dt)
        {
            if (!Visible || _view == null) return;
            if (Busy && !_thumb) return;   // file de vignettes en cours : cet aperçu garde sa dernière image
            _view.StepTime = dt;
            _view.Refresh();
            if (!_framed) Frame();
            float dist = _dist * _zoom;
            var rot = Quaternion.Euler(-_pitch, _yaw, 0f);      // pitch positif : caméra au-dessus
            var cam = _cam.transform;
            // Yaw 0 : de face (le pilote regarde vers −z) ; 180° : de dos.
            cam.position = _focus + rot * (Vector3.forward * dist);
            cam.LookAt(_focus);
            // Lumière douce près de la caméra, à côté et au-dessus ; son intensité suit la distance (éclairage stable).
            _key.transform.position = cam.position + cam.right * (dist * 0.4f) + cam.up * (dist * 0.45f);
            _key.range = dist * 6f;
            _key.intensity = KeyIntensity * dist * dist;
            _cam.Render();
        }

        // ------------------------------------------------------------------ construction du modèle

        void Rebuild(GearPreviewLook look)
        {
            if (_view != null) Kill(_view.gameObject);
            var pg = new Paraglider(look.Wing, null, null);     // géométrie de la voile seule (pas de relief ni d'air)
            var shape = WingShape.FromSim(pg);
            shape.SetInflation(_ => 1f);                         // voile gonflée
            var go = new GameObject("Voile et pilote");
            go.transform.SetParent(_model.transform, false);
            _view = go.AddComponent<ParagliderView>();
            _view.Design = look.Design;
            _view.UseRestCanopy = true;
            _view.enabled = false;                               // pas de LateUpdate : Tick commande le rendu
            _view.Build(shape);
            _sig = look.WingSig;
            _span = look.Wing.FlatSpan;
            _projSpan = look.Wing.ProjectedSpan;
            SetLayers(go.transform, true);
        }

        void Frame()
        {
            if (_shot == GearShot.Wing)
            {
                // Toute la toile dans le cadre : la sphère de rayon WingRadius × envergure la contient, quel que soit l'angle.
                _focus = _model.transform.position + new Vector3(0f, WingFocusY, 0f);
                _dist = WingRadius * _span / Mathf.Sin(Fov * 0.5f * Mathf.Deg2Rad);
                _framed = true;
                return;
            }
            if (_shot == GearShot.Harness && _view.Pilot.TryHarnessBounds(out var hb))
            {
                // Sellette : la boîte de ses pièces, centrée, à la distance qui la tient entière (airbag et cocon compris).
                _focus = hb.center;
                _dist = Mathf.Max(0.5f, hb.extents.magnitude) / Mathf.Sin(Fov * 0.5f * Mathf.Deg2Rad) * HarnessMargin;
                _framed = true;
                return;
            }
            var b = new Bounds(_model.transform.position, Vector3.one * 0.5f);
            bool any = false;
            foreach (var r in _view.GetComponentsInChildren<Renderer>(false))
            {
                var rb = TightBounds(r);
                if (!any) { b = rb; any = true; }
                else b.Encapsulate(rb);
            }
            if ((_shot == GearShot.Head || _shot == GearShot.Legs || _shot == GearShot.Feet) && any)
            {
                // Zone d'un article (v25) : la tête, les jambes ou les pieds, pilote debout. La hauteur du pilote donne l'échelle ;
                // la zone est centrée et le cadre la tient avec une marge (la largeur compte aussi : deux chaussures côte à côte).
                float h = b.size.y;
                float low, high;
                if (_shot == GearShot.Head) { low = b.max.y - 0.26f * h; high = b.max.y + 0.02f * h; if (_look.HeadwearInstead && _look.Styles.Headwear == ChMickair.Sim.ClothingStyle.HeadNone) high += 0.07f * h; }   // tête nue : la boîte s'arrête aux os, sous les cheveux
                else if (_shot == GearShot.Legs) { low = b.min.y - 0.02f * h; high = b.min.y + 0.52f * h; }
                else { low = b.min.y - 0.02f * h; high = b.min.y + 0.2f * h; }
                // La tête se cadre sur sa hauteur seule : la largeur du pilote (bras, commandes) la rendait minuscule, surtout pour la pilote.
                float half = _shot == GearShot.Head ? 0.5f * (high - low) : Mathf.Max(0.5f * (high - low), b.extents.x);
                _focus = new Vector3(b.center.x, 0.5f * (low + high), b.center.z);
                _dist = Mathf.Max(_shot == GearShot.Head ? 0.2f : 0.3f, half) / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * ZoneMargin;
                _framed = true;
                return;
            }
            if ((_shot == GearShot.Outfit || _shot == GearShot.Accessories) && any)
            {
                // Tenue rapprochée : du haut du buste au bas de la sellette (la moitié haute du pilote), centrée sur le buste.
                // Accessoires (v20) : tête, poignet et sellette ; le cadre descend un peu et s'élargit pour le poignet.
                float h = b.size.y;
                bool acc = _shot == GearShot.Accessories;
                _focus = new Vector3(b.center.x, b.max.y - (acc ? 0.5f : 0.36f), b.center.z);
                float fill = acc ? AccessoriesFill : OutfitFill;
                _dist = Mathf.Max(0.5f, h * 0.36f) / (fill * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad)) * 0.5f;
                _framed = true;
                return;
            }
            _focus = any ? b.center : _model.transform.position;
            float radius = Mathf.Max(0.6f, any ? b.extents.magnitude : 0.6f);
            // Le pilote est monté un peu : la tête reste sous la légende du haut de l'aperçu.
            _focus += Vector3.up * 0.2f;
            _dist = radius / Mathf.Sin(Fov * 0.5f * Mathf.Deg2Rad) * 0.92f;
            _framed = true;
        }

        /// <summary>Boîte d'un rendu pour le cadrage. Le corps FBX est une peau (SkinnedMeshRenderer) dont la boîte de culling est volontairement grande (2,6 m : la peau est
        /// conduite à la main, ses bornes ne se mettent pas à jour) : prise telle quelle, elle faisait un pilote minuscule et des cadrages de zone décalés. Pour une peau, la
        /// boîte est celle de ses os, élargie de 10 cm (épaisseur des membres) ; les pièces du jeu (casque, bottes…) donnent le haut de la tête et le bas des pieds.</summary>
        static Bounds TightBounds(Renderer r)
        {
            if (r is SkinnedMeshRenderer smr && smr.bones != null && smr.bones.Length > 0 && smr.bones[0] != null)
            {
                var b = new Bounds(smr.bones[0].position, Vector3.zero);
                foreach (var bone in smr.bones) if (bone != null) b.Encapsulate(bone.position);
                b.Expand(0.20f);
                return b;
            }
            return r.bounds;
        }

        /// <summary>Couche de l'aperçu, pas d'ombres portées ni reçues (la scène de la vallée est loin).</summary>
        void SetLayers(Transform t, bool shadows)
        {
            t.gameObject.layer = Layer;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer = Layer;
                r.receiveShadows = false;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var tr in t.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Layer;
        }

        static Material BackdropMaterial()
        {
            // Dégradé vertical neutre : sombre au sol, un peu plus clair en haut (sphère vue de l'intérieur).
            var tex = new Texture2D(2, 128, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FondApercu" };
            var px = new Color[2 * 128];
            var bottom = new Color(0.085f, 0.09f, 0.10f);
            var top = new Color(0.27f, 0.30f, 0.33f);
            for (int y = 0; y < 128; y++)
            {
                var c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, y / 127f));
                px[y * 2] = c;
                px[y * 2 + 1] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Texture");
            if (sh == null) sh = ChMickair.Game.Glider.GliderMaterials.LitShader();   // jamais null : sinon le menu entier tombe
            var m = new Material(sh) { name = "FondApercu", mainTexture = tex };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 1f);      // faces intérieures (Front culled)
            return m;
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (o is GameObject g) g.SetActive(false);   // hors du rendu et du cadrage tout de suite : Destroy n'agit qu'en fin d'image
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }
    }

    /// <summary>Pilote la boucle de l'aperçu en jeu : stick droit (tourner) puis rendu d'une image.</summary>
    public sealed class GearStageDriver : MonoBehaviour
    {
        public GearPreview Owner;

        void LateUpdate()
        {
            if (Owner == null || !Owner.Visible) return;
            // v33 : l'aperçu tourne au stick droit et au clavier (pavé 2 4 6 8, Alt + flèches) : sans clavier, il ne bougeait pas.
            var pad = Gamepad.current;
            if (Application.isPlaying)
            {
                var s = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
                s = Vector2.ClampMagnitude(s + ChMickair.Game.Play.PlayInputReader.KeyLookRate(Keyboard.current), 1f);
                if (s.sqrMagnitude > 0.04f) Owner.Orbit(s.x * 90f * Time.deltaTime, s.y * 60f * Time.deltaTime);
            }
            Owner.Tick(Time.deltaTime);
        }
    }

    /// <summary>Image de l'aperçu (RawImage) : glisser pour tourner, molette pour zoomer.</summary>
    public sealed class GearPreviewInput : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public GearPreview Stage;

        public void OnDrag(PointerEventData e)
        {
            if (Stage == null) return;
            Stage.Orbit(e.delta.x * 0.45f, e.delta.y * 0.3f);
            Stage.Tick(0f);
        }

        public void OnScroll(PointerEventData e)
        {
            if (Stage == null || Mathf.Approximately(e.scrollDelta.y, 0f)) return;
            Stage.Zoom(e.scrollDelta.y > 0f ? 0.9f : 1.11f);
            Stage.Tick(0f);
        }

        /// <summary>Crée l'image de l'aperçu dans un parent (la position et la taille sont celles du RectTransform).</summary>
        public static RawImage Create(Transform parent, GearPreview stage, string name = "Apercu 3D")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = stage.Texture;
            raw.color = Color.white;
            raw.raycastTarget = true;
            var input = go.AddComponent<GearPreviewInput>();
            input.Stage = stage;
            return raw;
        }
    }
}
