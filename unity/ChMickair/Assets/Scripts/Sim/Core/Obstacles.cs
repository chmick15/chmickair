using System.Numerics;

// Contrat partagé « on ne traverse rien » : les obstacles du monde (maisons,
// arbres, pylônes, câbles, rochers, personnages…) sont connus de la
// SIMULATION, pas seulement du moteur de rendu. La marche (Walker) et le vol
// (Paraglider) interrogent la même interface : comportement identique en
// natif, en Web et dans les tests.
namespace ChMickair.Sim
{
    public enum ObstacleKind { None, Building, Tree, Rock, Pylon, Cable, Person, Fence, Vehicle, Other }

    public struct Contact
    {
        public ObstacleKind Kind;
        public Vector3 Normal;   // vers l'extérieur de l'obstacle (unitaire)
        public float Depth;      // pénétration (m), > 0 si contact
        public string Id;        // identifiant de l'obstacle (ex. "house:saint_aile:12")
    }

    public interface IObstacles
    {
        /// <summary>Une sphère (centre, rayon) touche-t-elle un obstacle ? Renvoie le contact le plus profond.</summary>
        bool Overlap(Vector3 center, float radius, out Contact contact);

        /// <summary>Premier obstacle coupé par le segment [a, b] épaissi de `radius` ; t ∈ [0, 1].</summary>
        bool SweepSphere(Vector3 a, Vector3 b, float radius, out float t, out Contact contact);
    }

    /// <summary>Monde vide (tests, menus).</summary>
    public sealed class NoObstacles : IObstacles
    {
        public static readonly NoObstacles Instance = new NoObstacles();
        public bool Overlap(Vector3 center, float radius, out Contact contact) { contact = default; return false; }
        public bool SweepSphere(Vector3 a, Vector3 b, float radius, out float t, out Contact contact) { t = 1f; contact = default; return false; }
    }
}
