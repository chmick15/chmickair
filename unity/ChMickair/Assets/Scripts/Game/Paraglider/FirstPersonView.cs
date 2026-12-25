using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Caméra 1re personne : aux yeux du pilote, liée à la sellette (roulis et tangage du
// pilote, sans stabilisation artificielle au-delà du réflexe de la tête), regard libre
// à la souris (bouton droit ou curseur verrouillé) ou au stick droit.
// Vue centrale seule (v14) : les cadrages latéraux gauche / droite sont supprimés (réf. client).
// Champ de vision : 100° HORIZONTAL par défaut (≈ 68° vertical en 16:9), réglable 75–120°. Pas de distorsion en
// barillet (v26 : l'effet fish-eye a été retiré des Réglages).
// La tête du pilote ne projette plus que son ombre quand cette vue est active.
namespace ChMickair.Game.Glider
{
    /// <summary>Cadrage de la 1re personne : seule la vue centrée existe (vues latérales retirées, retour client v15).</summary>
    public enum CameraSide
    {
        Centre = 0,
    }

    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Camera))]
    public sealed class FirstPersonView : MonoBehaviour
    {
        public ParagliderView Target;
        [Range(75f, 120f)] public float HorizontalFov = ChMickair.Sim.PilotPosture.DefaultFovDeg;
        public float MouseSensitivity = 0.12f;      // degrés par pixel
        public float StickSpeed = 140f;             // degrés par seconde
        public float MaxYaw = 150f, MinPitch = -75f, MaxPitch = 80f;
        public float Yaw, Pitch;
        /// <summary>Décalage de la caméra depuis les yeux du modèle (m, repère de la vue SANS le regard libre : tourner la tête pivote sur place) :
        /// 14 cm de recul, pour garder les élévateurs dans le cadre.</summary>
        public Vector3 EyeOffset = new Vector3(0f, ChMickair.Sim.PilotPosture.SeatedRig.OffsetY, ChMickair.Sim.PilotPosture.SeatedRig.OffsetZ);
        /// <summary>Cadrage en vol normal : inclinaison de la caméra par rapport à la tête (°, négatif = vers le haut).
        /// +18° : les deux poings tombent dans le bas du cadre, horizon visible au-dessus du centre. La voile reste hors cadre : on la regarde à la souris.
        /// Banc : BodyCaptures, rapport « FP mains » (position des poings dans le cadre).</summary>
        public float ViewTiltDownDeg = ChMickair.Sim.PilotPosture.SeatedRig.TiltDownDeg;
        /// <summary>Cadrage (sans effet depuis v14 : toujours centré). Conservé pour l'appelant du cycle V.</summary>
        public CameraSide Side = CameraSide.Centre;

        Camera _cam;

        /// <summary>Chantier 10 : posture du corps courante (lecture seule de la simulation : PilotPhaseNow, Acro, AcroDetect).</summary>
        public ChMickair.Sim.BodyPosture Posture { get; private set; } = ChMickair.Sim.BodyPosture.Seated;
        /// <summary>Banc seulement : force la posture (le pilote d'affichage des bancs n'a pas d'état de vol).</summary>
        public ChMickair.Sim.BodyPosture? PostureOverride;
        /// <summary>Vitesses bornées du changement de cadrage entre postures (lissage : pas de saut, pas de mal de mer).</summary>
        public const float RigOffsetRateMps = 0.6f, RigTiltRateDegS = 40f;
        Vector3 _rigOffset; float _rigTilt; bool _rigInit;
        float _hold; bool _holdInit;
        Vector3 _eyeLast, _eyeCarry; bool _eyeInit;

        /// <summary>Recale le cadrage sur la posture sans transition (changement de pilote, banc).</summary>
        public void SnapRig() { _rigInit = false; _holdInit = false; _eyeInit = false; _eyeCarry = Vector3.zero; }

        void OnEnable()
        {
            SnapRig();
            _cam = GetComponent<Camera>();
            _cam.nearClipPlane = 0.03f;
            ChMickair.Game.UI.GameSettings.SetNearShadows(true);
            SetHeadVisible(false);
        }

        /// <summary>Champ de vision de la marche et de la vue orbitale (68°) : rétabli quand la 1re personne en vol s'arrête (v20),
        /// sinon la marche gardait le champ de vision réglé pour le vol.</summary>
        public const float WalkFovDeg = 68f;

        void OnDisable()
        {
            ChMickair.Game.UI.GameSettings.SetNearShadows(false);
            SetHeadVisible(true);
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam != null) _cam.fieldOfView = WalkFovDeg;
        }

        object _hiddenFor;   // pilote dont la tête est actuellement masquée

        // La cible peut être affectée APRÈS l'activation (voile créée au décollage) :
        // on vérifie à chaque image que la tête du pilote courant est bien masquée,
        // sinon la caméra voit l'intérieur du casque.
        void EnsureHeadHidden()
        {
            if (Target != null && Target.Pilot != null && !ReferenceEquals(_hiddenFor, Target.Pilot)) SetHeadVisible(false);
        }

        void SetHeadVisible(bool visible)
        {
            if (Target == null || Target.Pilot == null) return;
            _hiddenFor = visible ? null : Target.Pilot;
            Target.Pilot.FirstPersonBody = !visible;
            foreach (var r in Target.Pilot.HeadRenderers)
                if (r != null) r.shadowCastingMode = visible ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }


        void Update()
        {
            if (!Application.isPlaying) return;
            ChMickair.Game.UI.GameSettings.SetNearShadows(true);   // suit un changement de préréglage
            var mouse = Mouse.current;
            // Regard à la souris sans clic : curseur verrouillé en jeu (bouton droit gardé en repli).
            if (mouse != null && (mouse.rightButton.isPressed || Cursor.lockState == CursorLockMode.Locked))
            {
                var d = mouse.delta.ReadValue();
                float k = MouseSensitivity * ChMickair.Game.UI.GameSettings.LookSensitivity;
                Yaw += d.x * k;
                Pitch += d.y * k;   // souris vers le haut = regard vers le haut (Pitch > 0 = cabré)
            }
            // v33 : stick droit et clavier de regard (pavé 2 4 6 8, Alt + flèches), à la sensibilité du stick (Réglages).
            var pad = Gamepad.current;
            Vector2 turn = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
            turn = Vector2.ClampMagnitude(turn + ChMickair.Game.Play.PlayInputReader.KeyLookRate(Keyboard.current), 1f);
            float padK = StickSpeed * Time.deltaTime * ChMickair.Game.UI.GameSettings.StickLookSensitivity;
            Yaw += turn.x * padK;
            Pitch += turn.y * padK;
            Yaw = Mathf.Clamp(Yaw, -MaxYaw, MaxYaw);
            Pitch = Mathf.Clamp(Pitch, MinPitch, MaxPitch);
            if (Target != null)
            {
                Target.Pose.LookYaw = Yaw;
                Target.Pose.LookPitch = Pitch;
            }
        }

        void LateUpdate() => Apply();

        /// <summary>Au sol (étalage, rangement, voile étalée) : œil du pilote DEBOUT (repère pilote, m), reculé d'une
        /// vingtaine de cm. Le pilote agenouillé ne baisse pas la caméra, et les élévateurs restent sur les côtés bas du cadre.</summary>
        public Vector3 GroundEyeLocal = new Vector3(0f, -0.95f + 1.62f, -0.22f);

        /// <summary>Mouvements de la tête (lecture : captures, essais).</summary>
        public readonly ChMickair.Sim.HeadMotion Head = new ChMickair.Sim.HeadMotion();
        ChMickair.Sim.Paraglider _headSim;
        System.Numerics.Vector3 _headVel, _headWind;
        double _headTime;

        void StepHead(Quaternion frame, float upDot)
        {
            var sim = Target.Sim;
            if (sim == null) { Head.Reset(); return; }
            float dt = (float)(sim.TimeS - _headTime);
            var vel = sim.Pilot.Velocity;
            var wind = sim.Atmosphere != null ? sim.Atmosphere.WindAt(sim.PilotWorldPosition(), (float)sim.TimeS) : System.Numerics.Vector3.Zero;
            if (!ReferenceEquals(_headSim, sim))
            {
                _headSim = sim; _headTime = sim.TimeS; _headVel = vel; _headWind = wind;
                Head.Reset();
                return;
            }
            if (dt <= 0f || dt > 0.3f)
            {
                // Horloge arrêtée ou remise à zéro (posé, nouvelle prise) : la tête finit son mouvement, sans nouveau choc.
                if (dt != 0f) { _headTime = sim.TimeS; _headVel = vel; _headWind = wind; }
                Head.Step(Time.deltaTime, System.Numerics.Vector3.Zero, 1f, 0f, 0f, 0f, ChMickair.Game.UI.GameSettings.HeadMotionActive);
                return;
            }
            var dv = Quaternion.Inverse(frame) * ChMickair.Game.Conv.ToUnity(vel - _headVel);
            float gust = (wind - _headWind).Length() / dt;
            _headTime = sim.TimeS; _headVel = vel; _headWind = wind;
            float free = 1f - Mathf.Clamp01((Mathf.Abs(Yaw) + Mathf.Abs(Pitch) * 0.5f) / 25f);
            free *= Mathf.Clamp01((upDot - 0.35f) / 0.35f);   // figures : le regard reste au corps
            Head.Step(dt, new System.Numerics.Vector3(dv.x, dv.y, dv.z), sim.GLoad, sim.TurnRateDeg, gust, free, ChMickair.Game.UI.GameSettings.HeadMotionActive);
        }

        /// <summary>Au sol : regard vers le centre de la voile étalée (Yaw / Pitch s'ajoutent à ce regard).</summary>
        public void Apply()
        {
            EnsureHeadHidden();
            if (Target == null || Target.Pilot == null) return;
            if (_cam == null) _cam = GetComponent<Camera>();
            // Voile étalée, étalage, rangement (pilote au sol) : œil debout, regard vers le centre de la voile.
            if (Target.Pose.WingLaidOut && Target.Wing != null)
            {
                var eye = Target.transform.TransformPoint(GroundEyeLocal);
                var mesh = Target.Wing.GetComponent<MeshFilter>().sharedMesh;
                var centre = Target.Wing.transform.TransformPoint(mesh.bounds.center);
                var look = Quaternion.LookRotation(centre - eye, Vector3.up) * Quaternion.Euler(-Pitch, Yaw, 0f);
                transform.SetPositionAndRotation(eye, look);
            }
            else if (Target.Pose.HoldRisers && Target.Wing != null)
            {
                // Gonflage : la voile se lève au-dessus du pilote, debout ; la caméra vise son centre (sans cela elle
                // reste à l'horizon et la voile sort du cadre). Le regard libre s'ajoute à ce cadrage.
                Target.Pilot.EyeWorld(out var headPos, out var headRot);
                var eye = headPos + headRot * EyeOffset;
                var mesh = Target.Wing.GetComponent<MeshFilter>().sharedMesh;
                var centre = Target.Wing.transform.TransformPoint(mesh.bounds.center);
                var look = Quaternion.LookRotation(centre - eye, Vector3.up) * Quaternion.Euler(-Pitch, Yaw, 0f);
                transform.SetPositionAndRotation(eye, look);
            }
            else
            {
                Target.Pilot.EyeWorld(out var pos, out var rot);
                // Le corps change de pose d'un coup (assis ↔ redressé) : la hauteur des yeux glisse (0,2 s). En avant et en arrière, la caméra reste à sa place : elle verrait le corps de dos.
                var eyeLocal = Target.Pilot.EyeLocal;
                if (_eyeInit && (eyeLocal - _eyeLast).sqrMagnitude > 0.04f * 0.04f) _eyeCarry.y = Mathf.Clamp(_eyeCarry.y + _eyeLast.y - eyeLocal.y, -0.15f, 0.15f);
                _eyeLast = eyeLocal; _eyeInit = true;
                _eyeCarry *= Mathf.Exp(-Mathf.Clamp(Time.deltaTime, 0f, 0.1f) / 0.2f);
                pos += Target.transform.rotation * _eyeCarry;
                // Posture du corps (assis / approche / dorsal en figure / debout) : cadrage cible, rejoint à vitesse bornée.
                float upDot = Target.Pilot.transform.up.y;
                Posture = PostureOverride ?? (Target.Sim != null ? ChMickair.Sim.PilotPosture.Of(Target.Sim, upDot) : ChMickair.Sim.BodyPosture.Seated);
                var rig = ChMickair.Sim.PilotPosture.RigFor(Posture);
                var seat = ChMickair.Sim.PilotPosture.SeatedRig;
                var tgtOff = EyeOffset + new Vector3(rig.OffsetX - seat.OffsetX, rig.OffsetY - seat.OffsetY, rig.OffsetZ - seat.OffsetZ);
                float tgtTilt = ViewTiltDownDeg + (rig.TiltDownDeg - seat.TiltDownDeg);
                if (Posture == ChMickair.Sim.BodyPosture.Seated || Posture == ChMickair.Sim.BodyPosture.Approach) tgtTilt += ChMickair.Sim.PilotPosture.BrakeLookDeg(Target.Pose.BrakeLeft, Target.Pose.BrakeRight);
                if (!_rigInit) { _rigOffset = tgtOff; _rigTilt = tgtTilt; _rigInit = true; }
                else
                {
                    float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);
                    _rigOffset = Vector3.MoveTowards(_rigOffset, tgtOff, RigOffsetRateMps * dt);
                    _rigTilt = ChMickair.Sim.PilotPosture.Approach(_rigTilt, tgtTilt, RigTiltRateDegS, dt);
                }
                var frame = (Target.Pilot.transform.parent != null ? Target.Pilot.transform.parent : Target.Pilot.transform).rotation * Target.Pilot.ViewBaseLocal;
                // Réflexe de la tête : le tangage de la sellette est en partie rattrapé (axe latéral de la vue sans le regard libre).
                float hold = ChMickair.Sim.PilotPosture.HeadPitchDeg(Mathf.Asin(Mathf.Clamp((frame * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg);
                if (upDot < 0f) hold = 0f;
                // La tête suit avec un petit retard (0,3 s) : jamais d'à-coup.
                _hold = _holdInit ? Mathf.Lerp(_hold, hold, 1f - Mathf.Exp(-Mathf.Clamp(Time.deltaTime, 0f, 0.1f) / 0.3f)) : hold;
                _holdInit = true;
                hold = _hold;
                var held = Quaternion.AngleAxis(hold, frame * Vector3.right);
                // Sensations (lot 2) : la tête suit le corps avec un petit retard, se tasse sous les G, anticipe le virage, frémit en air agité.
                StepHead(frame, upDot);
                var feel = frame * Quaternion.Euler(Head.PitchDeg, Head.YawDeg, Head.RollDeg) * Quaternion.Inverse(frame);
                transform.SetPositionAndRotation(pos + frame * (_rigOffset + new Vector3(Head.Offset.X, Head.Offset.Y, Head.Offset.Z)),
                                                 feel * held * rot * Quaternion.Euler(_rigTilt, 0f, 0f));
            }
            _cam.nearClipPlane = 0.03f;
            // Champ de vision : réglage des Réglages (GameSettings.FirstPersonFov, 75 à 120°) ; HorizontalFov n'est plus lu (sans effet).
            _cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(ChMickair.Game.UI.GameSettings.FirstPersonFov, Mathf.Max(0.1f, _cam.aspect));
        }
    }
}
