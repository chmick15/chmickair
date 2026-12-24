using System;
using ChMickair.Game;
using ChMickair.Sim;
using UnityEngine;

// Vue complète d'un parapente : voile (WingMeshBuilder, tissu souple SoftCanopy) + suspentage (LineRig) + pilote (PilotRig).
// L'objet porteur représente le PILOTE : sa position / rotation = Pilot de la simulation.
// La voile est un enfant posé à sa position RELATIVE (simulation) ou à la pose de repos.
//
// Étalage et rangement (au sol) : la voile suit FoldProgress (0 = étalée en croissant, 1 = rangée),
// le pilote s'agenouille face à elle. Pendant ces opérations la simulation ne déplace pas le pilote :
// on utilise alors l'ancrage au sol (GroundAnchored / GroundPosition / GroundYawDeg), posé par le monde.
// La voile est dans le repère monde figé : le pilote tourne autour (Δ = 180° à genoux), la voile non.
//
// Voile souple : la forme donnée par la simulation est la cible d'un tissu (SoftCanopy) qui avance à chaque
// image (StepTime = temps écoulé, consommé par Refresh). Gonflée, le tissu suit la forme ; fermée, étalée,
// posée, il se plie et se couche sur le relief (GroundHeight) et les obstacles du monde.
//
// Utilisation en jeu :   var v = ParagliderView.Create(parent, paraglider);   (LateUpdate suit la sim)
// Utilisation hors sim : v.Pose = …; v.StepTime = 1/60f; v.Refresh();
namespace ChMickair.Game.Glider
{
    /// <summary>Temps CPU cumulé de la voile par section (tissu, pilote, suspentes), en tics de Stopwatch.
    /// Lu et remis à zéro par le banc d'essai du jeu (build) ; ajouté à chaque image, coût négligeable.</summary>
    public static class GliderTiming
    {
        public static long Cloth, Pilot, Lines;
        /// <summary>Allocations managées (octets) par section, cumulées (banc : mesure des allocations par image).</summary>
        public static long AllocCloth, AllocPilot, AllocLines, AllocSync, AllocPre;
        public static long Now() => System.Diagnostics.Stopwatch.GetTimestamp();
        public static void Add(long cloth, long pilot, long lines)
        {
            Cloth += cloth;
            Pilot += pilot;
            Lines += lines;
        }
    }

    [DefaultExecutionOrder(50)]
    public sealed class ParagliderView : MonoBehaviour
    {
        public WingDesign Design = WingDesign.Default;
        public GliderPose Pose;
        /// <summary>Si vrai (hors sim), la voile est à sa pose de repos pour les commandes courantes.</summary>
        public bool UseRestCanopy = true;
        public Vector3 CanopyLocalPosition;
        public Quaternion CanopyLocalRotation = Quaternion.identity;
        /// <summary>Étalage / rangement : position monde du pilote (origine = centre de masse) et cap (°).</summary>
        public bool GroundAnchored;
        public Vector3 GroundPosition;
        public float GroundYawDeg;
        /// <summary>v25 : hauteur de la voile posée et remise, en tente (fourchette 1,4 à 1,8 m ; vue seulement).</summary>
        const float RecolocarTentM = 1.5f;
        /// <summary>Relief (monde Unity) : hauteur du sol en (x, z). Nul = sol plat à la hauteur des pieds du pilote.
        /// Utilisé par la voile étalée (posée sur le relief), par son tissu souple et par ses suspentes.</summary>
        public Func<float, float, float> GroundHeight;
        /// <summary>Voile souple : temps écoulé (s) depuis l'image précédente. Consommé (remis à zéro) par Refresh.
        /// LateUpdate le renseigne ; hors jeu (captures), l'appelant le règle avant chaque Refresh. Nul : le tissu reste figé.</summary>
        public float StepTime;
        /// <summary>Vitesse sol du pilote (m/s) : cadence et amplitude de la marche / course avant le décollage.
        /// Lue de la simulation à chaque image (SyncFromSim) ; hors jeu (captures), réglée par l'appelant.</summary>
        public float GroundSpeed;

        public Paraglider Sim { get; private set; }
        public WingShape Shape { get; private set; }
        public WingMeshBuilder Wing { get; private set; }
        public LineRig Lines { get; private set; }
        public PilotRig Pilot { get; private set; }
        /// <summary>Coupole du secours ouvert (v19), créée à la première ouverture ; ses coloris sont ceux de l'article porté.</summary>
        public RescueCanopyView RescueDome { get; private set; }
        public Color RescueColourA = new Color(0.85f, 0.14f, 0.12f), RescueColourB = new Color(0.96f, 0.80f, 0.14f);

        Func<Vector3, float, Vector3> _obstaclePush;
        bool _clothToReset;
        bool _wasHiddenByRescue;
        /// <summary>v32 : les mousquetons du pilote (PilotRig) ont déjà été posés au moins une fois (voir Refresh).</summary>
        bool _carabFresh;

        /// <summary>Rebranche la vue sur un autre parapente simulé du même modèle (v26 : une voile gardée d'une manche à l'autre) ;
        /// le tissu repart de sa forme de repos à l'image suivante.</summary>
        public void Rebind(Paraglider sim)
        {
            Sim = sim;
            var obs = sim != null ? sim.Obstacles : null;
            _obstaclePush = obs != null && !(obs is NoObstacles) ? (w, r) => ObstaclePush(obs, w, r) : null;
            _clothToReset = true;
        }

        public static ParagliderView Create(Transform parent, Paraglider sim, WingDesign? design = null)
        {
            var go = new GameObject("Parapente");
            if (parent != null) go.transform.SetParent(parent, false);
            var v = go.AddComponent<ParagliderView>();
            if (design.HasValue) v.Design = design.Value;
            v.Sim = sim;
            var obs = sim != null ? sim.Obstacles : null;
            if (obs != null && !(obs is NoObstacles)) v._obstaclePush = (w, r) => ObstaclePush(obs, w, r);
            v.Build(WingShape.FromSim(sim));
            return v;
        }

        /// <summary>Poussée monde d'un obstacle du monde sur un point du tissu (rayon r) : nulle si libre.</summary>
        static Vector3 ObstaclePush(IObstacles obs, Vector3 world, float radius)
        {
            if (!obs.Overlap(Conv.ToSim(world), radius, out var c) || c.Depth <= 0f) return Vector3.zero;
            return Conv.ToUnity(c.Normal) * c.Depth;
        }

        /// <summary>Libère les maillages propres de la voile, des suspentes, du pilote et de la coupole de secours (v20).
        /// Appelé à la destruction de la voile ; le banc éditeur l'appelle aussi, car OnDestroy n'est pas envoyé en édition.</summary>
        public void ReleaseAssets()
        {
            if (Wing != null) Wing.ReleaseMesh();
            if (Lines != null) Lines.ReleaseMeshes();
            if (Pilot != null) Pilot.ReleaseMeshes();
            if (RescueDome != null) RescueDome.ReleaseMesh();
        }

        void OnDestroy() => ReleaseAssets();

        public void Build(WingShape shape)
        {
            Shape = shape;
            var wgo = new GameObject("Voile", typeof(MeshFilter), typeof(MeshRenderer));
            wgo.transform.SetParent(transform, false);
            Wing = wgo.AddComponent<WingMeshBuilder>();
            Wing.Design = Design;
            Wing.Build(shape);

            var lgo = new GameObject("Suspentage");
            lgo.transform.SetParent(transform, false);
            Lines = lgo.AddComponent<LineRig>();
            Lines.Build();

            var pgo = new GameObject("Pilote");
            pgo.transform.SetParent(transform, false);
            Pilot = pgo.AddComponent<PilotRig>();
            Pilot.Build(shape);
            _carabFresh = false;
            Refresh();
            // Le tissu a été construit à l'origine du monde, avant que la voile soit placée : il repart de la forme
            // cible à la première image dont le repère est juste (sinon il garde sa place monde, à des kilomètres).
            _clothToReset = true;
        }

        /// <summary>LOD (v26) : la voile n'est mise à jour qu'une image sur `UpdateEvery` (1 = chaque image, défaut). Le tissu
        /// reçoit alors le temps écoulé depuis sa dernière mise à jour : son mouvement reste à l'échelle du temps réel.</summary>
        public int UpdateEvery = 1;
        /// <summary>Décalage (v28) des images de mise à jour : des voiles d'IA ne se mettent pas à jour toutes à la même image.</summary>
        public int UpdatePhase;
        float _pendingS;
        int _frameCount;
        Renderer _wingRenderer;

        /// <summary>La voile était à l'écran à la dernière image rendue (faux avant le premier rendu).</summary>
        public bool VisibleLastFrame
        {
            get
            {
                if (_wingRenderer == null && Wing != null) _wingRenderer = Wing.GetComponent<Renderer>();
                return _wingRenderer != null && _wingRenderer.isVisible;
            }
        }

        void LateUpdate()
        {
            long m0 = System.GC.GetTotalMemory(false);
            LateUpdateCore();
            ChMickair.Game.Competition.CompetitionTiming.WingAlloc += System.Math.Max(0L, System.GC.GetTotalMemory(false) - m0);
        }

        void LateUpdateCore()
        {
            if (Application.isPlaying) _pendingS += Time.deltaTime;
            if ((++_frameCount + UpdatePhase) % Mathf.Max(1, UpdateEvery) != 0) return;
            long sm0 = System.GC.GetTotalMemory(false);
            if (Sim != null) SyncFromSim();
            GliderTiming.AllocSync += System.Math.Max(0L, System.GC.GetTotalMemory(false) - sm0);
            StepTime = Application.isPlaying ? _pendingS : 0f;
            _pendingS = 0f;
            Refresh();
        }

        /// <summary>Lit l'état de la simulation (pose du pilote, voile relative, commandes, gonflage, rangement).</summary>
        /// <summary>v26 : ce pilote affiche les vraies valeurs sur ses instruments (le pilote du joueur ; les concurrents non).</summary>
        public bool ShowsInstruments;

        /// <summary>Avance de l'affichage sur le dernier pas de simulation (s) : reste de l'horloge du jeu. Sans elle, une image reçoit 1, 2 ou 3 pas et l'aile avance par à-coups.</summary>
        public float LeadS;

        public void SyncFromSim()
        {
            Pose = GliderSimAdapter.ReadPose(Sim, Pose.LookYaw, Pose.LookPitch);
            GroundSpeed = Sim.GroundSpeed;
            if (ShowsInstruments) GliderMaterials.SetVarioScreen(Sim.Vario, (float)Sim.Altitude(), Sim.GroundSpeed * 3.6f);
            GliderSimAdapter.PilotWorld(Sim, out var pp, out var pr);
            // Crash : le corps passe de debout à couché sur le relief (LyingFraction, 1 s) ; sans fraction (captures),
            // Lying = couché tout de suite.
            float lf = Pose.LyingFraction > 0f ? Pose.LyingFraction : (Pose.Lying ? 1f : 0f);
            Vector3 lyingRoot = Vector3.zero;
            Quaternion lyingRot = Quaternion.identity;
            if (lf > 0f)
            {
                // Dos au sol, tête vers l'arrière, même cap que la sim ; la racine reste sur le relief.
                float ground = Sim.Hf != null ? pp.y - Sim.HeightAboveGround() : pp.y;
                lyingRoot = new Vector3(pp.x, ground + LyingLift, pp.z);
                lyingRot = Quaternion.Euler(0f, pr.eulerAngles.y, 0f) * LyingRotation;
            }
            // Pendant l'étalage / le rangement, le pilote est au sol au point du monde (la sim ne l'a pas encore déplacé).
            if ((Pose.Stowing || Pose.WingPacked) && GroundAnchored)
            {
                transform.SetPositionAndRotation(GroundPosition, Quaternion.Euler(0f, GroundYawDeg, 0f));
            }
            else if (lf > 0f)
            {
                transform.SetPositionAndRotation(Vector3.Lerp(pp, lyingRoot, lf), Quaternion.Slerp(pr, lyingRot, lf));
            }
            else
            {
                if (LeadS > 0f && Sim.CurrentState == Paraglider.State.Flying)
                {
                    transform.SetPositionAndRotation(pp + Conv.ToUnity(Sim.Pilot.Velocity) * LeadS, GliderSimAdapter.Turned(Sim.Pilot.AngularVelocity, LeadS) * pr);
                }
                else transform.SetPositionAndRotation(pp, pr);
            }
            // Le pilote tourne autour de la voile pour se mettre face à elle (agenouillé).
            transform.rotation *= Quaternion.Euler(0f, 180f * Pose.Kneel, 0f);
            GliderSimAdapter.CanopyRelative(Sim, out var cp, out var cr);
            if (lf > 0f)
            {
                // La voile garde sa place monde (posée à côté) ; elle est exprimée dans le repère du corps qui tombe.
                var inv = Quaternion.Inverse(transform.rotation);
                CanopyLocalPosition = inv * (pp + pr * cp - transform.position);
                CanopyLocalRotation = inv * (pr * cr);
            }
            else
            {
                CanopyLocalPosition = cp;
                CanopyLocalRotation = cr;
            }
            UseRestCanopy = false;
            Shape.RefreshState(Sim);
        }

        /// <summary>Corps couché sur le dos (rotation de −90° autour de l'axe latéral : tête vers l'arrière, pieds devant).</summary>
        public static readonly Quaternion LyingRotation = Quaternion.Euler(-90f, 0f, 0f);
        /// <summary>Hauteur de la racine au-dessus du sol quand le corps est couché (le dos touche le sol).</summary>
        public const float LyingLift = 0.36f;

        /// <summary>Pose le pilote couché : racine au point donné (repère Unity, déjà au-dessus du sol), cap en degrés.</summary>
        public void PlaceLying(Vector3 root, float yawDeg)
        {
            transform.SetPositionAndRotation(root, Quaternion.Euler(0f, yawDeg, 0f) * LyingRotation);
        }

        public void Refresh()
        {
            long pm0 = System.GC.GetTotalMemory(false);
            if (Wing == null) return;
            if (Pilot != null && Pilot.GroundAt != GroundHeight) Pilot.GroundAt = GroundHeight;
            // Secours ouvert (v19) : la voile principale ne se montre pas ; la coupole du secours prend sa place.
            bool rescue = Sim != null && Sim.CurrentState == Paraglider.State.Rescue;
            // Refonte du secours (§ 3d) : la voile principale se dégonfle (écrasée, elle retombe derrière le pilote) puis disparaît.
            float deflate = rescue ? Sim.Rescue.MainDeflation : 0f;
            bool rescueHidden = rescue && deflate >= 0.999f;
            bool hideWing = Pose.WingPacked || rescueHidden;
            // La voile principale masquée sous secours ne doit plus être mise à jour (son tissu et ses suspentes gardaient une
            // position périmée) : au retour à l'écran (posé, remballage) le tissu repart de sa forme cible.
            if (_wasHiddenByRescue && !rescueHidden) _clothToReset = true;
            _wasHiddenByRescue = rescueHidden;
            if (Wing.gameObject.activeSelf == hideWing) Wing.gameObject.SetActive(!hideWing);
            if (Lines.gameObject.activeSelf == hideWing) Lines.gameObject.SetActive(!hideWing);
            // Coupole : en descente, puis affaissée au sol à côté du pilote tant que le secours est à remballer.
            bool showDome = Sim != null && (rescue || Sim.Rescue.Used);
            if (showDome)
            {
                if (RescueDome == null) RescueDome = RescueCanopyView.Create(transform, RescueColourA, RescueColourB);
                if (!RescueDome.gameObject.activeSelf) RescueDome.gameObject.SetActive(true);
                RescueDome.Sync(Sim, GroundHeight, StepTime);
            }
            else if (RescueDome != null && RescueDome.gameObject.activeSelf) RescueDome.gameObject.SetActive(false);
            var wt = Wing.transform;
            _rootToWorld = transform.localToWorldMatrix;
            float dt = StepTime;
            StepTime = 0f;
            // Cycle de marche (une fois par image) : sans effet hors pilote debout.
            Pilot.AdvanceGait(GroundSpeed, dt);
            var deform = new WingDeform
            {
                BrakeLeft = Pose.BrakeLeft,
                BrakeRight = Pose.BrakeRight,
                BigEars = Pose.BigEars,
                LaidOut = Pose.WingLaidOut,
                GroundY = Shape.FeetLocal.y,
                LaidDistance = Pose.LaidDistance > 0f ? Pose.LaidDistance : Shape.LineLength * 0.92f,
                // v25 : voile posée et remise (à plat derrière le pilote) : dessinée en tente, centre à ~1,5 m (sim inchangée).
                TentM = Pose.LaidBehind && !Pose.Stowing ? RecolocarTentM : 0f,
                Stow = Pose.Stow,
                Dt = dt,
                GroundWorld = GroundHeight,
                ObstaclePush = _obstaclePush,
            };
            if (Pose.WingLaidOut)
            {
                // Voile au sol : repère fixe du monde ; le pilote qui s'agenouille tourne à l'inverse.
                wt.localPosition = Vector3.zero;
                // v25 : voile remise à plat derrière le pilote (LaidBehind) : repère tourné de 180°.
                wt.localRotation = Quaternion.Euler(0f, -180f * Pose.Kneel + (Pose.LaidBehind ? 180f : 0f), 0f);
            }
            else if (UseRestCanopy)
            {
                var rest = Shape.RestPoseSpeedbar(Pose.Standing ? 0f : Pose.Speedbar);
                wt.localPosition = rest.Position;
                wt.localRotation = rest.Rotation;
            }
            else
            {
                wt.localPosition = CanopyLocalPosition;
                wt.localRotation = CanopyLocalRotation;
            }
            if (rescue && deflate > 0f)
            {
                wt.localScale = new Vector3(1f + 0.15f * deflate, 1f - 0.85f * deflate, 1f - 0.5f * deflate);
                wt.localPosition += Vector3.down * (3f * deflate);
            }
            else if (wt.localScale != Vector3.one) wt.localScale = Vector3.one;
            if (Pose.WingPacked || rescueHidden)
            {
                // Voile rangée : seul le pilote reste à l'écran (la voile est dans le sac).
                Pilot.ApplyPose(Pose, Vector3.up, Vector3.up);
                return;
            }
            if (_clothToReset)
            {
                Wing.Soft.Reset();
                _clothToReset = false;
            }
            long c0 = GliderTiming.Now();
            long m0 = System.GC.GetTotalMemory(false);
            GliderTiming.AllocPre += System.Math.Max(0L, m0 - pm0);
            // Suspentes : maillon et longueur au repos par attache, donnés au tissu (contrainte de distance maximale).
            float barLink = Pose.Standing ? 0f : Pose.Speedbar;
            Lines.ComputeLinks(Pilot, Wing, wt, barLink, Pose.WingLaidOut ? (WingShape.Pose?)null : Shape.RestPoseSpeedbar(barLink));
            deform.AttachAnchor = Lines.LinkAnchor;
            deform.AttachRest = Lines.LinkRest;
            Wing.UpdateShape(deform);
            long c1 = GliderTiming.Now();
            long m1 = System.GC.GetTotalMemory(false);
            GliderTiming.AllocCloth += System.Math.Max(0L, m1 - m0);
            // Voile au sol, pilote agenouillé face à elle (à plus de 90°) : la voile est vue retournée, ses côtés
            // gauche / droit sont donc échangés pour le suspentage (élévateur gauche = moitié gauche vue).
            // Ce basculement est un fondu (swapK) : pas de saut d'une image.
            float swapK = Pose.WingLaidOut ? Smooth(0.3f, 0.7f, Pose.Kneel) : 0f;
            // Directions des élévateurs depuis la position (non déportée) des mousquetons.
            // v32 : les mousquetons ne dépendent que de la pose (harnais, freins) ; ils sont lus de la pose précédente, au lieu
            // d'une première pose du pilote juste pour les obtenir. Une seule pose par image (le pilote coûte la moitié de la
            // voile) ; l'écart est de quelques millimètres. Première image après la construction : l'ancien calcul en deux temps.
            Vector3 dl, dr;
            if (_carabFresh)
            {
                RiserDirs(Pilot.CarabinerLeft, Pilot.CarabinerRight, swapK, out dl, out dr);
            }
            else
            {
                RiserDirs(Shape.CarabinerLeft, Shape.CarabinerRight, swapK, out dl, out dr);
                Pilot.ApplyPose(Pose, dl, dr);
                RiserDirs(Pilot.CarabinerLeft, Pilot.CarabinerRight, swapK, out dl, out dr);
                _carabFresh = true;
            }
            if (Pose.WingLaidOut)
            {
                // Au sol, les élévateurs pendent derrière les épaules, vers la voile.
                dl = Vector3.Slerp(Vector3.down, dl, 0.55f).normalized;
                dr = Vector3.Slerp(Vector3.down, dr, 0.55f).normalized;
            }
            Pilot.ApplyPose(Pose, dl, dr);
            long c2 = GliderTiming.Now();
            long m2 = System.GC.GetTotalMemory(false);
            GliderTiming.AllocPilot += System.Math.Max(0L, m2 - m1);
            float bar = Pose.Standing ? 0f : Pose.Speedbar;
            // Suspentes tendues en vol : chaque attache est tenue à sa longueur au repos (LineRig, contrainte de rendu).
            Lines.UpdateRig(Pilot, Wing, wt, bar, dl, dr, Pose.WingLaidOut,
                            Pose.WingLaidOut ? (Func<float, float, float>)GroundInRoot : null, swapK,
                            Pose.WingLaidOut ? (WingShape.Pose?)null : Shape.RestPoseSpeedbar(bar));
            GliderTiming.Add(c1 - c0, c2 - c1, GliderTiming.Now() - c2);
            GliderTiming.AllocLines += System.Math.Max(0L, System.GC.GetTotalMemory(false) - m2);
        }

        /// <summary>Directions mousqueton → voile, côtés non échangés et échangés mélangés selon swapK.</summary>
        void RiserDirs(Vector3 carabL, Vector3 carabR, float swapK, out Vector3 dl, out Vector3 dr)
        {
            var wt = Wing.transform;
            LineRig.RiserDirections(Wing, wt, carabL, carabR, false, out dl, out dr);
            if (swapK <= 0f) return;
            LineRig.RiserDirections(Wing, wt, carabL, carabR, true, out var dl1, out var dr1);
            dl = Vector3.Lerp(dl, dl1, swapK).normalized;
            dr = Vector3.Lerp(dr, dr1, swapK).normalized;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Hauteur du sol dans le repère du pilote (y), au point (x, z) de ce repère.
        /// Sans relief : hauteur des pieds (sol plat sous la pose de repos).</summary>
        float GroundInRoot(float x, float z)
        {
            if (GroundHeight == null) return Shape.FeetLocal.y;
            var w = _rootToWorld.MultiplyPoint3x4(new Vector3(x, 0f, z));
            return GroundHeight(w.x, w.z) - _rootToWorld.m13;
        }

        /// <summary>Repère du pilote → monde, lu une fois par image (Refresh) pour le relief des suspentes.</summary>
        Matrix4x4 _rootToWorld = Matrix4x4.identity;
    }
}
