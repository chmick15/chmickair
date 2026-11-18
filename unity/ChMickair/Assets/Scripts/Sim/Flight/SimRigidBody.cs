using System.Numerics;

// Corps rigide pour la dynamique de vol (intégration XPBD, voir Paraglider.cs).
//
// Modèle de vol v2 : la masse INERTIELLE peut être ANISOTROPE. Une voile de
// 4 kg met en mouvement des dizaines de kilos d'air quand elle accélère selon
// sa normale (« masse apparente », Lissaman & Brown 1993) mais presque rien
// selon sa corde. On l'exprime par une matrice diagonale dans le repère du
// corps : M = m·1 + diag(AddedMass), et de même pour l'inertie de rotation.
// La masse PESANTE (GravityMass) ne contient que la matière : l'air enfermé
// et l'air entraîné ne pèsent rien (leur poids est compensé par la poussée
// d'Archimède).
//
// Positions exprimées dans un repère LOCAL proche du parapente (« origine
// flottante ») : les Vector3 sont en flottants 32 bits ; à 12 km de
// l'origine du monde leur précision tombe à ~1 mm, ce qui rendrait les
// vitesses calculées par différence de positions inutilisables.
//
// Conventions : y vers le haut, −z vers l'avant.
// Quaternion * Quaternion = produit de Hamilton ; q * v = Vector3.Transform(v, q).
namespace ChMickair.Sim
{
    public sealed class SimRigidBody
    {
        public float Mass = 1f;            // Masse inertielle isotrope (kg) : matière + air enfermé
        public float GravityMass = 1f;     // Masse pesante (kg) : la matière seule
        public Vector3 Inertia = Vector3.One;  // Moments d'inertie principaux (kg·m²), repère du corps
        /// <summary>Masse apparente (kg) selon les axes x, y, z du corps (s'ajoute à Mass).</summary>
        public Vector3 AddedMass = Vector3.Zero;
        /// <summary>Inertie apparente (kg·m²) autour des axes x, y, z du corps.</summary>
        public Vector3 AddedInertia = Vector3.Zero;

        public Vector3 Position;           // Centre de masse (repère local de simulation)
        public Quaternion Orientation = Quaternion.Identity;
        public Vector3 Velocity;           // m/s
        public Vector3 AngularVelocity;    // rad/s, repère monde

        public Vector3 Force;              // Accumulateurs (remis à zéro à chaque sous-pas)
        public Vector3 Torque;

        public Vector3 PrevPosition;
        public Quaternion PrevOrientation = Quaternion.Identity;

        // Inverses mis en cache (recalculés par UpdateMassCache quand masses ou densité changent).
        Vector3 _invMass = Vector3.One;
        Vector3 _invInertia = Vector3.One;
        Vector3 _inertiaTotal = Vector3.One;

        /// <summary>À appeler après toute modification de Mass, Inertia, AddedMass ou AddedInertia.</summary>
        public void UpdateMassCache()
        {
            _invMass = new Vector3(1f / (Mass + AddedMass.X), 1f / (Mass + AddedMass.Y), 1f / (Mass + AddedMass.Z));
            _inertiaTotal = Inertia + AddedInertia;
            _invInertia = new Vector3(1f / _inertiaTotal.X, 1f / _inertiaTotal.Y, 1f / _inertiaTotal.Z);
        }

        public Vector3 InertiaTotal => _inertiaTotal;

        /// <summary>Axes du corps en repère monde.</summary>
        public Vector3 AxisX => Vector3.Transform(Vector3.UnitX, Orientation);
        public Vector3 AxisY => Vector3.Transform(Vector3.UnitY, Orientation);
        public Vector3 AxisZ => Vector3.Transform(Vector3.UnitZ, Orientation);

        public Vector3 ToWorld(Vector3 localPoint) => Position + Vector3.Transform(localPoint, Orientation);

        public Vector3 DirToWorld(Vector3 localDir) => Vector3.Transform(localDir, Orientation);

        public Vector3 PointVelocity(Vector3 worldPoint)
            => Velocity + Vector3.Cross(AngularVelocity, worldPoint - Position);

        public void AddForceAt(Vector3 f, Vector3 worldPoint)
        {
            Force += f;
            Torque += Vector3.Cross(worldPoint - Position, f);
        }

        /// <summary>M⁻¹ · v (masse anisotrope), v et le résultat en repère monde.</summary>
        public Vector3 InvMassWorld(Vector3 v)
        {
            var inv = Quaternion.Conjugate(Orientation);
            var local = Vector3.Transform(v, inv) * _invMass;
            return Vector3.Transform(local, Orientation);
        }

        /// <summary>M · v (masse apparente seule, sans la masse propre), repère monde.</summary>
        public Vector3 AddedMassWorld(Vector3 v)
        {
            var inv = Quaternion.Conjugate(Orientation);
            var local = Vector3.Transform(v, inv) * AddedMass;
            return Vector3.Transform(local, Orientation);
        }

        /// <summary>I⁻¹ · v (inertie totale), avec v et le résultat en repère monde.</summary>
        public Vector3 InvInertiaWorld(Vector3 v)
        {
            var local = Vector3.Transform(v, Quaternion.Conjugate(Orientation)) * _invInertia;
            return Vector3.Transform(local, Orientation);
        }

        /// <summary>Étape 1 du sous-pas XPBD : intégrer les forces et prédire la position.</summary>
        public void Integrate(float h)
        {
            PrevPosition = Position;
            PrevOrientation = Orientation;
            Velocity += InvMassWorld(Force) * h;
            Position += Velocity * h;
            // Équation d'Euler : (I + I_a)·ω' = τ − ω × (I·ω). Le terme gyroscopique ne porte
            // que sur l'inertie PROPRE : les termes de Kirchhoff de la masse apparente
            // (fluide) sont omis, comme en translation (voir Paraglider, chapitre v2 du dossier).
            var inv = Quaternion.Conjugate(Orientation);
            var wLocal = Vector3.Transform(AngularVelocity, inv);
            var iw = Inertia * wLocal;
            var tLocal = Vector3.Transform(Torque, inv) - Vector3.Cross(wLocal, iw);
            wLocal += tLocal * _invInertia * h;
            AngularVelocity = Vector3.Transform(wLocal, Orientation);
            Rotate(AngularVelocity * h);
            Force = Vector3.Zero;
            Torque = Vector3.Zero;
        }

        /// <summary>Étape 3 du sous-pas XPBD : déduire les vitesses des déplacements corrigés.</summary>
        public void UpdateVelocities(float h)
        {
            Velocity = (Position - PrevPosition) / h;
            var dq = Orientation * Quaternion.Conjugate(PrevOrientation);
            var w = new Vector3(dq.X, dq.Y, dq.Z) * (2f / h);
            AngularVelocity = dq.W >= 0f ? w : -w;
        }

        /// <summary>Petite rotation d'angle-vecteur `rot` (rad) en repère monde.</summary>
        void Rotate(Vector3 rot)
        {
            var dq = new Quaternion(rot.X, rot.Y, rot.Z, 0f) * Orientation;
            Orientation = Quaternion.Normalize(new Quaternion(
                Orientation.X + 0.5f * dq.X, Orientation.Y + 0.5f * dq.Y,
                Orientation.Z + 0.5f * dq.Z, Orientation.W + 0.5f * dq.W));
        }

        /// <summary>Correction de position (impulsion de position `p`) appliquée au point `r`
        /// (bras de levier en repère monde, depuis le centre de masse).</summary>
        public void ApplyCorrection(Vector3 p, Vector3 r, float sign)
        {
            Position += InvMassWorld(p) * sign;
            Rotate(InvInertiaWorld(Vector3.Cross(r, p)) * sign);
        }

        /// <summary>« Masse généralisée inverse » dans la direction n au point de bras r.</summary>
        public float GeneralizedInvMass(Vector3 r, Vector3 n)
        {
            var rn = Vector3.Cross(r, n);
            return Vector3.Dot(n, InvMassWorld(n)) + Vector3.Dot(rn, InvInertiaWorld(rn));
        }

        public void ShiftOrigin(Vector3 offset)
        {
            Position -= offset;
            PrevPosition -= offset;
        }
    }
}
