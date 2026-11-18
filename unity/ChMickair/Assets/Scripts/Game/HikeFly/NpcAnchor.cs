using UnityEngine;

// Ancre d'un personnage dans la scène (posée par VillageBuilder) : identifiant de la simulation
// (lucie, marcel, anna). La figure est construite à l'exécution par NpcFigures.Build.
namespace ChMickair.Game.HikeFly
{
    public sealed class NpcAnchor : MonoBehaviour
    {
        public string Id;
    }
}
