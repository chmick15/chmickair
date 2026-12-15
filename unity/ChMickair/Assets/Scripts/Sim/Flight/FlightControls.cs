// Traduit clavier / manette en commandes du parapente (partie PURE de
// game/src/world/flight/flight_controls.gd : la lecture des touches reste
// dans l'adaptateur Unity, qui remplit un FlightInput à chaque image).
//
// Clavier : les touches sont « progressives » — tenir une touche de frein enfonce
// le frein peu à peu, le relâcher le fait remonter. Une seule touche ne va pas
// au-delà de 90 % du frein de décrochage de la voile (virage stabilisé) ; 100 % s'obtient en tenant Maj en plus
// (BrakeFullKey). Les gâchettes de manette donnent directement la position.
namespace ChMickair.Sim
{
    /// <summary>État brut des commandes pour une image (touches + axes 0..1).</summary>
    public struct FlightInput
    {
        public bool BrakeLeftKey, BrakeRightKey, BrakesBothKey, SpeedbarKey, BigEarsKey;
        /// <summary>Maj tenue : une touche de frein monte jusqu'à 100 % (sinon plafond clavier).</summary>
        public bool BrakeFullKey;
        public float BrakeLeftAxis, BrakeRightAxis;   // gâchettes (0..1)
        public float ShiftLeft, ShiftRight;           // sellette / épaules (0..1)
        public float MoveForward;                     // course au sol (0..1)
        /// <summary>v33 : plafond du frein symétrique (S) au clavier, 0,2 à 1 (molette par paliers). 0 : 60 % (défaut).</summary>
        public float SymBrakeCap;
        /// <summary>v33 : plafond de l'accélérateur au clavier, 0,2 à 1 (Alt + molette). 0 : 100 % (défaut).</summary>
        public float SpeedbarCap;
    }

    public sealed class FlightControls
    {
        // Rampes clavier (chapitre 15.9 du dossier) : frein 0 → 100 % en 0,6 s, retour en 0,4 s
        // (vitesse de main d'un pilote au clavier). Accélérateur : 0 → 100 % en 1,4 s, retour en 0,7 s.
        // Sellette : 0 → 100 % en 0,6 s, retour en 0,4 s (la bascule réelle du poids reste lente, Paraglider).
        public const float PullRate = 1f / 0.6f;     // course de frein par seconde en tenant la touche
        public const float ReleaseRate = 1f / 0.4f;  // course de frein par seconde en relâchant
        public const float ShiftPullRate = 1f / 0.6f;
        public const float ShiftReleaseRate = 1f / 0.4f;
        /// <summary>Plafond de repli du frein par une seule touche (chapitre 15.12) : 60 %. Depuis le chantier voiles (M1), le
        /// plafond réel est celui de la voile portée : WingStall.KeyCap = 0,9 × frein de décrochage. 100 % seulement avec Maj
        /// tenue (BrakeFullKey).</summary>
        public const float KeyBrakeMax = 0.6f;

        float _kbLeft, _kbRight, _kbBar, _kbShift;

        public void Apply(Paraglider pg, float delta, bool accessible, in FlightInput input)
        {
            bool both = input.BrakesBothKey;
            // v33 : S (les deux freins) va jusqu'à son plafond réglé à la molette ; une touche seule garde le plafond de 60 %.
            // M1 : sans Maj, le plafond est PHYSIQUE, propre à la voile portée (0,9 × frein de décrochage) ; le réglage du joueur (S) ne le dépasse jamais.
            // Une touche seule freine UN côté : plafond plus bas (SideKeyCap) car un seul frein tenu décroche en rotation plus tôt.
            float wingCap = pg.Spec != null ? WingStall.KeyCap(pg.Spec) : KeyBrakeMax;
            float sideCap = pg.Spec != null ? WingStall.SideKeyCap(pg.Spec) : KeyBrakeMax;
            float capKey = input.BrakeFullKey ? 1f : sideCap;
            float capSym = input.BrakeFullKey ? 1f : System.MathF.Min(wingCap, input.SymBrakeCap > 0f ? input.SymBrakeCap : KeyBrakeMax);
            float targetL = System.MathF.Max(input.BrakeLeftKey ? capKey : 0f, both ? capSym : 0f);
            float targetR = System.MathF.Max(input.BrakeRightKey ? capKey : 0f, both ? capSym : 0f);
            _kbLeft = RampTo(_kbLeft, targetL, delta);
            _kbRight = RampTo(_kbRight, targetR, delta);
            // Au sol = gonflage, voile au-dessus de la tête, ou pieds posés en vol (atterrissage) :
            // Z/Haut est alors la course, et non l'accélérateur.
            bool onGround = pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Ground
                            || pg.CurrentState == Paraglider.State.Settling
                            || (pg.CurrentState == Paraglider.State.Flying && pg.FeetOnGround);
            bool barKey = input.SpeedbarKey && !onGround;
            // v33 : l'accélérateur monte vers son plafond réglé (Alt + molette), 100 % par défaut.
            float barCap = input.SpeedbarCap > 0f ? input.SpeedbarCap : 1f;
            _kbBar = SimMath.MoveToward(_kbBar, barKey ? barCap : 0f, delta * (barKey ? 0.7f : 1.5f));
            // Sellette : la commande suit la touche en 0,6 s (éloignement de zéro) ou revient en 0,4 s.
            float shiftTarget = SimMath.Clamp(input.ShiftRight - input.ShiftLeft, -1f, 1f);
            bool shiftAway = System.MathF.Abs(shiftTarget) > System.MathF.Abs(_kbShift);
            _kbShift = SimMath.MoveToward(_kbShift, shiftTarget, delta * (shiftAway ? ShiftPullRate : ShiftReleaseRate));
            float bl = System.MathF.Max(_kbLeft, input.BrakeLeftAxis);
            float br = System.MathF.Max(_kbRight, input.BrakeRightAxis);
            if (accessible)
            {
                // Mode accessible : les freins s'arrêtent avant le décrochage.
                bl = System.MathF.Min(bl, 0.55f);
                br = System.MathF.Min(br, 0.55f);
            }
            pg.CmdBrakeLeft = bl;
            pg.CmdBrakeRight = br;
            pg.CmdSpeedbar = _kbBar;
            float shift = _kbShift;
            pg.WeightShift = shift;
            pg.BigEars = input.BigEarsKey && !onGround;
            // Au sol : Z/Haut = courir ET tirer les A (la voile monte pendant la course) ;
            // sellette (touches physiques Q/E) = déplacer le poids, et tourner les épaules.
            pg.RunInput = onGround ? input.MoveForward : 0f;
            pg.RaiseInput = pg.CurrentState == Paraglider.State.Inflating ? input.MoveForward : 0f;
            pg.SteerInput = onGround ? shift : 0f;
        }

        /// <summary>Frein clavier : rampe vers `target` (le plafond tenu, ou 0 au relâché). Monter suit PullRate ;
        /// descendre (Maj relâchée, ou touche lâchée) suit ReleaseRate.</summary>
        static float RampTo(float v, float target, float delta)
        {
            return SimMath.MoveToward(v, target, delta * (target > v ? PullRate : ReleaseRate));
        }
    }
}
