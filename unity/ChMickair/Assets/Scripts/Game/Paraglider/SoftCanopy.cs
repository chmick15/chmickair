using System;
using UnityEngine;

// Voile souple : tissu en masses-ressorts (positions, XPBD) par-dessus la forme cible de la simulation.
//   - Points : une nervure (50 pour 49 cellules) × 10 points : bord d'attaque, 4 points d'extrados,
//     4 points d'intrados, bord de fuite (bords partagés) = 500 points.
//   - Forme cible : le maillage de WingMeshBuilder (pose, gonflage et fermetures par panneau, freins,
//     étalage). Un point est rappelé vers sa cible avec une raideur qui dépend de la PRESSION du rang
//     (gonflé = rigide, fermé = souple) : en vol gonflé le tissu suit la simulation ; quand la pression
//     baisse il se plie, retombe sous la gravité et se couche.
//   - Liaisons : longueurs de la forme cible (nervures, corde, épaisseur), elles aussi plus souples
//     quand la pression baisse ; le tissu ne s'étire donc qu'à pression basse.
//   - Relief : aucun point sous le sol (contact avec rayon `Radius`) ; obstacles proches par `ObstaclePush`.
//   - Repère : le tissu est simulé DANS le repère de la voile (pas de retard sur les mouvements du pilote) ;
//     seule la gravité est recalculée en repère local, et le contact avec le sol passe par le repère monde.
// Le maillage ne lit que le déplacement de chaque point (Offset) : voir WingMeshBuilder.ApplySoft.
namespace ChMickair.Game.Glider
{
    public sealed class SoftCanopy
    {
        public const int ChainPoints = 6;   // bord d'attaque, 4 points de corde par surface, bord de fuite
        public const int PerRib = 10;       // 0 bord d'attaque · 1-4 extrados · 5-8 intrados · 9 bord de fuite
        public const float SubstepS = 1f / 60f;   // un sous-pas par image à 60 IPS : la résolution implicite reste stable
        public const int MaxSubsteps = 4;
        /// <summary>Plafond de sous-pas par mise à jour (v28) : les voiles d'IA lointaines, mises à jour une image sur deux ou
        /// sur quatre, n'en font qu'un (le coût d'une mise à jour est proportionnel au nombre de sous-pas).</summary>
        public int SubstepCap = MaxSubsteps;
        public const int Iterations = 3;
        public const float MaxFrameS = 0.05f;

        // Pulsations (rad/s). Rappel vers la forme cible : rigide gonflé, lâche fermé (le tissu tombe).
        public float GoalHard = 170f, GoalSoft = 0.4f;
        // Voile étalée ou rangée au sol : le tissu suit la pose (étalage, paquet) ; le sol le retient.
        public float GoalLaid = 6f;
        // Liaisons (longueurs de la forme cible) : rigides gonflées, lâches fermées.
        public float EdgeHard = 260f, EdgeSoft = 2.5f;
        // Pression (fraction de gonflage) : début et fin de la transition rigide ↔ souple, pour chaque rappel.
        public float GoalLow = 0.45f, GoalHigh = 0.95f, EdgeLow = 0.30f, EdgeHigh = 0.90f;
        public float Gravity = 9.81f;
        public float MaxEdgeRatio = 1.2f;       // allongement maximal d'une arête (× sa longueur cible), garde-fou dur
        public float MaxPointSpeed = 20f;       // vitesse maximale d'un point du tissu (m/s)
        public const float MinEdgeRest = 0.01f; // longueur cible minimale d'une arête (m) : en dessous, l'arête est un pli serré
        public float Drag = 1.5f;               // amortissement de l'air (1/s)
        public float Radius = 0.03f;            // épaisseur du tissu (m), contact avec le sol et les obstacles
        public float ContactFriction = 0.5f;    // fraction de vitesse perdue à chaque sous-pas au contact
        public float TauDown = 0.12f, TauUp = 0.30f;   // constantes de temps de fermeture / regonflage (s)

        public readonly int Ribs;
        public readonly int Points;
        readonly int[] _ea, _eb;
        readonly int _thickStart;               // liaisons d'épaisseur (extrados ↔ intrados) : à partir de cet indice
        readonly Vector3[] _q, _p, _v, _t, _off;
        readonly float[] _pSm;                  // par nervure : pression lissée
        readonly float[] _wGoal, _kGoal;        // par point : pulsation de rappel et k = ω²h²
        readonly float[] _eRest, _eAt, _eLambda;
        readonly bool[] _contact;
        readonly float[] _g0;                   // relief monde sous chaque point, pour le sous-pas en cours
        Matrix4x4 _frame;                       // repère de la voile à la dernière image (local → monde)
        bool _started;

        /// <summary>Points de la chaîne de corde : nœud par rang, pour un extrados (0) ou un intrados (1).</summary>
        public static int Slot(int chain, bool lower)
        {
            if (chain == 0) return 0;
            if (chain == ChainPoints - 1) return PerRib - 1;
            return lower ? chain + 4 : chain;
        }

        public SoftCanopy(int ribs, float[] chainX)
        {
            Ribs = ribs;
            Points = ribs * PerRib;
            _q = new Vector3[Points]; _p = new Vector3[Points]; _v = new Vector3[Points];
            _t = new Vector3[Points]; _off = new Vector3[Points];
            _pSm = new float[ribs];
            _wGoal = new float[Points]; _kGoal = new float[Points];
            _contact = new bool[Points];
            _g0 = new float[Points];

            // Liaisons : nervures (même place, rang voisin), corde (chaîne de chaque surface), épaisseur.
            var ea = new System.Collections.Generic.List<int>();
            var eb = new System.Collections.Generic.List<int>();
            for (int r = 0; r < ribs - 1; r++)
                for (int m = 0; m < PerRib; m++) { ea.Add(r * PerRib + m); eb.Add((r + 1) * PerRib + m); }
            for (int r = 0; r < ribs; r++)
            {
                int[] up = { 0, 1, 2, 3, 4, 9 }, lo = { 0, 5, 6, 7, 8, 9 };
                for (int k = 0; k < 5; k++)
                {
                    ea.Add(r * PerRib + up[k]); eb.Add(r * PerRib + up[k + 1]);
                    ea.Add(r * PerRib + lo[k]); eb.Add(r * PerRib + lo[k + 1]);
                }
                for (int c = 1; c <= 4; c++) { ea.Add(r * PerRib + c); eb.Add(r * PerRib + c + 4); }
            }
            _thickStart = (ribs - 1) * PerRib + ribs * 10;   // après les nervures et les cordes
            _ea = ea.ToArray(); _eb = eb.ToArray();
            _eRest = new float[_ea.Length]; _eAt = new float[_ea.Length]; _eLambda = new float[_ea.Length];
        }

        /// <summary>Pondération d'un point du maillage sur les points du tissu : 4 indices et 4 poids (somme 1) écrits à
        /// partir de idx[at] / w[at]. rib = position en nervures (0 … ribs-1, fractionnaire), x = fraction de corde,
        /// lower = intrados. Interpolation bilinéaire : nervure puis segment de la chaîne de corde.</summary>
        public static void WeightsAt(float rib, float x, float[] chainX, bool lower, int ribs, int[] idx, float[] w, int at)
        {
            rib = Mathf.Clamp(rib, 0f, ribs - 1f);
            int r0 = Mathf.Min((int)rib, ribs - 2);
            float fr = rib - r0;
            int c = 0;
            while (c < ChainPoints - 2 && x > chainX[c + 1]) c++;
            float fc = Mathf.Clamp01((x - chainX[c]) / (chainX[c + 1] - chainX[c]));
            int sa = Slot(c, lower), sb = Slot(c + 1, lower);
            idx[at] = r0 * PerRib + sa; w[at] = (1f - fr) * (1f - fc);
            idx[at + 1] = r0 * PerRib + sb; w[at + 1] = (1f - fr) * fc;
            idx[at + 2] = (r0 + 1) * PerRib + sa; w[at + 2] = fr * (1f - fc);
            idx[at + 3] = (r0 + 1) * PerRib + sb; w[at + 3] = fr * fc;
        }

        /// <summary>Déplacement de chaque point depuis sa forme cible (repère de la voile).</summary>
        public Vector3[] Offsets => _off;

        /// <summary>Position simulée d'un point du tissu (repère de la voile), après la dernière image.</summary>
        public Vector3 Position(int i) => _q[i];

        // Suspentes : attache = Σ w·p sur 4 points du tissu (poids `_linkW`, indices `_linkIdx`, 4 par suspente). Le maillon
        // (`_linkM`, repère de la voile) et la longueur au repos (`_linkL`) viennent de l'image ; L ≤ 0 : pas de contrainte.
        int[] _linkIdx = new int[0];
        float[] _linkW = new float[0];
        Vector3[] _linkM = new Vector3[0];
        float[] _linkL = new float[0];

        /// <summary>Poids des attaches sur le tissu : 4 indices et 4 poids par suspente (ordre de WingMeshBuilder.Attachments).</summary>
        public void SetLinkWeights(int[] idx, float[] w)
        {
            _linkIdx = idx;
            _linkW = w;
        }

        /// <summary>Suspentes de l'image : maillon (repère de la voile) et longueur au repos par attache (null : pas de
        /// contrainte). Contrainte de distance MAXIMALE, unilatérale : l'attache ne s'écarte pas du maillon de plus que la
        /// longueur au repos ; elle est résolue à chaque itération avec le tissu.</summary>
        public void SetLinks(Vector3[] anchor, float[] rest)
        {
            _linkM = anchor ?? new Vector3[0];
            _linkL = rest ?? new float[0];
        }

        void ProjectLinks()
        {
            int n = Mathf.Min(_linkL.Length, _linkM.Length);
            for (int l = 0; l < n; l++)
            {
                float L = _linkL[l];
                if (L <= 0f) continue;
                int b = 4 * l;
                var a = Vector3.zero;
                float ws = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float wk = _linkW[b + k];
                    a += _p[_linkIdx[b + k]] * wk;
                    ws += wk * wk;
                }
                var d = a - _linkM[l];
                float len = d.magnitude;
                float C = len - L;
                if (C <= 0f || len < 1e-6f || ws <= 0f) continue;
                var nrm = d / len;
                float lambda = C / ws;
                for (int k = 0; k < 4; k++) _p[_linkIdx[b + k]] -= nrm * (_linkW[b + k] * lambda);
            }
        }

        /// <summary>Allongement maximal d'une arête du tissu, par rapport à sa longueur cible (1 = au repos). Contrôle du
        /// banc : un tissu qui se déchire ou s'étire dépasse 1,3.</summary>
        public float MaxStretch { get; private set; } = 1f;

        /// <summary>Oublie l'état : le tissu repart de la forme cible (chargement, téléportation, nouvelle voile).</summary>
        public void Reset() => _started = false;

        /// <summary>Formes cibles de tous les points (repère de la voile). Au premier appel, le tissu prend cette forme.</summary>
        public void SetTargets(Vector3[] targets)
        {
            Array.Copy(targets, _t, Points);
            if (!_started)
                for (int i = 0; i < Points; i++) { _q[i] = _t[i]; _p[i] = _t[i]; _v[i] = Vector3.zero; }
        }

        /// <summary>Lance le calcul d'une image. dt = temps écoulé (0 : état conservé, pas d'avance).
        /// frame = repère de la voile → monde ; ground = relief monde (x, z) → y ; obstacle = poussée monde
        /// (point, rayon) → déplacement (nul si libre) ; ribInflation = gonflage par nervure (0 fermé … 1 gonflé).</summary>
        public void Step(float dt, Matrix4x4 frame, Func<float, float, float> ground, Func<Vector3, float, Vector3> obstacle,
                         float[] ribInflation, bool laidOut)
        {
            if (!_started)
            {
                _started = true;
                for (int i = 0; i < Points; i++) { _q[i] = _t[i]; _p[i] = _t[i]; _v[i] = Vector3.zero; }
                for (int r = 0; r < Ribs; r++) _pSm[r] = laidOut ? 0f : ribInflation[r];
            }
            else
            {
                // Le repère de la voile peut sauter d'une image à l'autre (vol → étalage, pose de repos → pose au sol) :
                // le tissu garde alors sa place dans le MONDE (pas de saut), il est transporté par le changement de repère.
                var delta = frame.inverse * _frame;
                if (!IsIdentity(delta))
                    for (int i = 0; i < Points; i++)
                    {
                        _q[i] = delta.MultiplyPoint3x4(_q[i]);
                        _v[i] = delta.MultiplyVector(_v[i]);
                    }
            }
            _frame = frame;
            for (int i = 0; i < Points; i++) _off[i] = _q[i] - _t[i];
            if (dt <= 0f) return;
            if (dt > MaxFrameS) dt = MaxFrameS;   // à-coup de cadence : pas plus long, pour rester stable

            // Pression lissée par nervure : la fermeture gagne du temps, le regonflage en prend un peu plus.
            float aDown = 1f - Mathf.Exp(-dt / TauDown), aUp = 1f - Mathf.Exp(-dt / TauUp);
            for (int r = 0; r < Ribs; r++)
            {
                float target = laidOut ? 0f : Mathf.Clamp01(ribInflation[r]);
                _pSm[r] += (target - _pSm[r]) * (target < _pSm[r] ? aDown : aUp);
            }
            for (int i = 0; i < Points; i++)
            {
                float rp = _pSm[i / PerRib];
                float s = Smooth(GoalLow, GoalHigh, rp);
                _wGoal[i] = laidOut ? GoalLaid : Mathf.Lerp(GoalSoft, GoalHard, s);
            }
            for (int e = 0; e < _ea.Length; e++)
            {
                _eRest[e] = (_t[_eb[e]] - _t[_ea[e]]).magnitude;
                float pe = 0.5f * (_pSm[_ea[e] / PerRib] + _pSm[_eb[e] / PerRib]);
                float we = Mathf.Lerp(EdgeSoft, EdgeHard, Smooth(EdgeLow, EdgeHigh, pe));
                _eAt[e] = 1f / (we * we);   // compliance (m/N, masse unitaire)
            }

            int n = Mathf.Clamp(Mathf.CeilToInt(dt / SubstepS), 1, Mathf.Clamp(SubstepCap, 1, MaxSubsteps));
            float h = dt / n, h2 = h * h;
            for (int i = 0; i < Points; i++)
            {
                float w = _wGoal[i];
                _kGoal[i] = w * w * h2;
            }
            // Repère local : gravité et « haut » du monde exprimés dans la voile (ligne Y de la transposée).
            Vector3 up = new Vector3(frame.m10, frame.m11, frame.m12).normalized;
            Vector3 g = -Gravity * up;
            float damp = 1f / (1f + Drag * h);
            for (int s = 0; s < n; s++)
            {
                for (int i = 0; i < Points; i++)
                {
                    var v = (_v[i] + g * h) * damp;
                    _v[i] = v;
                    _p[i] = _q[i] + v * h;
                    _contact[i] = false;
                }
                for (int e = 0; e < _eLambda.Length; e++) _eLambda[e] = 0f;
                // Relief sous chaque point, lu une fois par sous-pas (le point ne se déplace que de quelques cm).
                if (ground != null)
                    for (int i = 0; i < Points; i++)
                    {
                        var p = _p[i];
                        float wx = frame.m00 * p.x + frame.m01 * p.y + frame.m02 * p.z + frame.m03;
                        float wz = frame.m20 * p.x + frame.m21 * p.y + frame.m22 * p.z + frame.m23;
                        _g0[i] = ground(wx, wz);
                    }
                // Posée ou étalée, le tissu est lâche et le sol le retient : deux itérations suffisent.
                int iters = laidOut ? Iterations - 1 : Iterations;
                for (int it = 0; it < iters; it++)
                {
                    for (int i = 0; i < Points; i++)
                    {
                        float k = _kGoal[i];
                        _p[i] += (_t[i] - _p[i]) * (k / (1f + k));
                    }
                    for (int e = 0; e < _ea.Length; e++)
                    {
                        int a = _ea[e], b = _eb[e];
                        var d = _p[b] - _p[a];
                        float len = d.magnitude;
                        if (len < 1e-6f) continue;
                        float C = len - _eRest[e];
                        // Épaisseur : le tissu s'écrase (replié, posé) mais ne s'étire pas au-delà de sa cible.
                        if (e >= _thickStart && C < 0f) continue;
                        float at = _eAt[e] / h2;
                        float dl = (-C - at * _eLambda[e]) / (2f + at);
                        _eLambda[e] += dl;
                        var nrm = d / len;
                        _p[a] -= nrm * dl;
                        _p[b] += nrm * dl;
                    }
                    ProjectLinks();
                    for (int i = 0; i < Points; i++)
                    {
                        var p = _p[i];
                        float wx = frame.m00 * p.x + frame.m01 * p.y + frame.m02 * p.z + frame.m03;
                        float wy = frame.m10 * p.x + frame.m11 * p.y + frame.m12 * p.z + frame.m13;
                        float wz = frame.m20 * p.x + frame.m21 * p.y + frame.m22 * p.z + frame.m23;
                        float g0 = ground != null ? _g0[i] : float.NegativeInfinity;
                        if (ground != null && wy < g0 + Radius)
                        {
                            _p[i] = p + up * (g0 + Radius - wy);
                            _contact[i] = true;
                        }
                        // Obstacles : seulement les points bas (sol, buissons, bâtiments bas) et une seule fois par sous-pas.
                        bool low = ground == null || wy - g0 < 3f;
                        if (obstacle != null && it == 0 && low)
                        {
                            var wp = frame.MultiplyPoint3x4(_p[i]);
                            var push = obstacle(wp, Radius);
                            if (push.sqrMagnitude > 0f)
                            {
                                // poussée monde → repère voile : Rᵀ · push
                                var lp = new Vector3(
                                    frame.m00 * push.x + frame.m10 * push.y + frame.m20 * push.z,
                                    frame.m01 * push.x + frame.m11 * push.y + frame.m21 * push.z,
                                    frame.m02 * push.x + frame.m12 * push.y + frame.m22 * push.z);
                                _p[i] += lp;
                                _contact[i] = true;
                            }
                        }
                    }
                }
                // Garde-fou : aucune arête ne dépasse MaxEdgeRatio × sa longueur cible (choc, téléportation de l'ancrage,
                // cible qui saute) : le tissu ne peut ni se déchirer ni étirer un triangle, même quand le solveur souple
                // n'a pas convergé en 3 itérations.
                for (int pass = 0; pass < 8; pass++)   // une passe ne suffit pas : déplacer un point rallonge ses voisines
                    for (int e = 0; e < _ea.Length; e++)
                    {
                        int a = _ea[e], b = _eb[e];
                        var d = _p[b] - _p[a];
                        float len = d.magnitude;
                        float maxLen = MaxEdgeRatio * Mathf.Max(_eRest[e], MinEdgeRest);
                        if (len <= maxLen || len < 1e-6f) continue;
                        var corr = d * (0.5f * (len - maxLen) / len);
                        _p[a] += corr;
                        _p[b] -= corr;
                    }
                // Suspentes en dernier : la limite d'attache doit tenir après les arêtes (la garde des arêtes la rouvre sinon).
                for (int pass = 0; pass < 4; pass++) ProjectLinks();
                for (int i = 0; i < Points; i++)
                {
                    var v = (_p[i] - _q[i]) / h;
                    if (v.sqrMagnitude > MaxPointSpeed * MaxPointSpeed) v *= MaxPointSpeed / v.magnitude;
                    if (_contact[i]) v *= 1f - ContactFriction;
                    _v[i] = v;
                    _q[i] = _p[i];
                }
            }
            float stretch = 1f;
            for (int e = 0; e < _ea.Length; e++)
            {
                if (_eRest[e] < MinEdgeRest) continue;   // arêtes dégénérées (sac, pli serré) : pas de rapport
                stretch = Mathf.Max(stretch, (_q[_eb[e]] - _q[_ea[e]]).magnitude / _eRest[e]);
            }
            MaxStretch = stretch;
            for (int i = 0; i < Points; i++) _off[i] = _q[i] - _t[i];
        }

        static bool IsIdentity(Matrix4x4 m)
        {
            const float e = 1e-6f;
            return Mathf.Abs(m.m03) < e && Mathf.Abs(m.m13) < e && Mathf.Abs(m.m23) < e
                && Mathf.Abs(m.m00 - 1f) < e && Mathf.Abs(m.m11 - 1f) < e && Mathf.Abs(m.m22 - 1f) < e
                && Mathf.Abs(m.m01) < e && Mathf.Abs(m.m02) < e && Mathf.Abs(m.m10) < e && Mathf.Abs(m.m12) < e
                && Mathf.Abs(m.m20) < e && Mathf.Abs(m.m21) < e;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
