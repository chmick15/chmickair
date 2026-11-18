using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Caméra 1re personne : aux yeux du pilote, liée à la sellette (roulis et tangage du
// pilote, sans stabilisation artificielle au-delà du réflexe de la tête), regard libre
// à la souris (bouton droit ou curseur verrouillé) ou au stick droit.
// Vue centrale seule (v14) : les cadrages latéraux gauche / droite sont supprimés (réf. client).
// Champ de vision : 110° HORIZONTAL par défaut (≈ 75° vertical en 16:9), réglable 75–120°, et une légère
// distorsion en barillet (LensDistortion URP, volume global activé seulement pendant cette vue).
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
        [Range(75f, 120f)] public float HorizontalFov = 110f;
        public float MouseSensitivity = 0.12f;      // degrés par pixel
        public float StickSpeed = 140f;             // degrés par seconde
        public float MaxYaw = 150f, MinPitch = -75f, MaxPitch = 80f;
        public float Yaw, Pitch;
        /// <summary>Décalage de la caméra dans le repère de la tête (m), depuis l'œil : léger recul
        /// (≈ 26 cm) : élévateurs visibles en V de chaque côté, mains et cockpit dans le bas du cadre.</summary>
        public Vector3 EyeOffset = new Vector3(0f, 0.05f, -0.26f);
        /// <summary>Cadrage en vol normal : inclinaison de la caméra par rapport à la tête (°, négatif = vers le haut).
        /// +8° (v15) : les deux poings à hauteur du menton tombent dans le bas du cadre, horizon visible au-dessus du
        /// centre. (−15° : poings hors cadre, bras invisibles.) La voile reste hors cadre : on la regarde à la souris.
        /// Banc : BodyCaptures, rapport « FP mains » (position des poings dans le cadre).</summary>
        public float ViewTiltDownDeg = 8f;
        /// <summary>Distorsion en barillet à réglage maximal (intensité du LensDistortion URP, −1 à 1). Le réglage
        /// « Effet fish-eye » des Réglages (GameSettings.FisheyeStrength, 0 à 1) la module : 0,5 par défaut → 0,25 (réf. 44).</summary>
        public float FisheyeAmount = 0.5f;
        /// <summary>Cadrage (sans effet depuis v14 : toujours centré). Conservé pour l'appelant du cycle V.</summary>
        public CameraSide Side = CameraSide.Centre;

        Camera _cam;
        Volume _fisheye;

        void OnEnable()
        {
            _cam = GetComponent<Camera>();
            _cam.nearClipPlane = 0.03f;
            SetHeadVisible(false);
            EnsureFisheye();
        }

        /// <summary>Champ de vision de la marche et de la vue orbitale (68°) : rétabli quand la 1re personne en vol s'arrête (v20),
        /// sinon la marche gardait le champ de vision réglé pour le vol.</summary>
        public const float WalkFovDeg = 68f;

        void OnDisable()
        {
            SetHeadVisible(true);
            if (_fisheye != null) _fisheye.weight = 0f;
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
            foreach (var r in Target.Pilot.HeadRenderers)
                if (r != null) r.shadowCastingMode = visible ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

        /// <summary>Volume global qui porte la distorsion en barillet. Créé une fois, poids 1 pendant cette vue seulement.</summary>
        void EnsureFisheye()
        {
            if (_fisheye != null) return;
            var go = new GameObject("FisheyeFP");
            go.transform.SetParent(transform, false);
            _fisheye = go.AddComponent<Volume>();
            _fisheye.isGlobal = true;
            _fisheye.priority = 100f;
            _fisheye.weight = 0f;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            _lens = prof.Add<LensDistortion>(true);
            _lens.intensity.Override(0f);
            _lens.scale.Override(1f);
            _fisheye.sharedProfile = prof;
        }

        LensDistortion _lens;

        void Update()
        {
            if (!Application.isPlaying) return;
            var mouse = Mouse.current;
            // Regard à la souris sans clic : curseur verrouillé en jeu (bouton droit gardé en repli).
            if (mouse != null && (mouse.rightButton.isPressed || Cursor.lockState == CursorLockMode.Locked))
            {
                var d = mouse.delta.ReadValue();
                float k = MouseSensitivity * ChMickair.Game.UI.GameSettings.LookSensitivity;
                Yaw += d.x * k;
                Pitch += d.y * k;   // souris vers le haut = regard vers le haut (Pitch > 0 = cabré)
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                var s = pad.rightStick.ReadValue();
                Yaw += s.x * StickSpeed * Time.deltaTime;
                Pitch += s.y * StickSpeed * Time.deltaTime;
            }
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

        /// <summary>Au sol : regard vers le centre de la voile étalée (Yaw / Pitch s'ajoutent à ce regard).</summary>
        public void Apply()
        {
            EnsureHeadHidden();
            if (Target == null || Target.Pilot == null) return;
            if (_cam == null) _cam = GetComponent<Camera>();
            EnsureFisheye();
            float fish = FisheyeAmount * ChMickair.Game.UI.GameSettings.FisheyeStrength;
            _fisheye.weight = fish > 0f ? 1f : 0f;
            _lens.intensity.Override(fish);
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
                transform.SetPositionAndRotation(pos + rot * EyeOffset, rot * Quaternion.Euler(ViewTiltDownDeg, 0f, 0f));
            }
            _cam.nearClipPlane = 0.03f;
            // Champ de vision : réglage des Réglages (GameSettings.FirstPersonFov, 75 à 120°) ; HorizontalFov n'est plus lu (sans effet).
            _cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(ChMickair.Game.UI.GameSettings.FirstPersonFov, Mathf.Max(0.1f, _cam.aspect));
        }
    }
}
