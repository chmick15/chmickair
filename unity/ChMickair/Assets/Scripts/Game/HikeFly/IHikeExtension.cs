using ChMickair.Game.Play;
using ChMickair.Sim;

// Point d'accroche entre ValleyBootstrap (marche, caméra, visuels) et le Hike & Fly
// (HikeFlyGame : objets, PNJ, sac, navette, téléphérique). ValleyBootstrap appelle :
//   HikeFrame  — une fois par image, en marche, avant les entrées (elle peut consommer une touche) ;
//   WindowFrame — une fois par image, en vol, quand une fenêtre est ouverte (v24 : le moniteur, après une leçon au sol) ;
//   HikeTick   — à chaque pas de simulation, en marche (true = le déplacement est pris en charge) ;
//   Render     — à chaque image (visuels propres : minibus, cabines, objets) ;
//   FlightStep — à chaque pas de vol (v26 : survol du Pic du Cumulus pour Elena) ;
//   Modal      — une fenêtre occupe l'écran : le jeu est en pause (comme le menu Échap) ;
//   HidesHiker / MinCameraDistance — le randonneur est dans un véhicule ;
//   Travelling / CancelTravel — trajet en cours : « Aller à… », la carte et la reprise sont refusés pendant un trajet (v20) ;
//              CancelTravel remet l'état de trajet à zéro si une téléportation y parvient malgré tout ;
//   Prompt     — invite d'action (« E : parler à Lucie »…) ; "" si aucune ;
//   BikePrompt — invite du vélo (« K : monter sur le vélo »…), affichée à côté de l'invite de décollage (v24).
namespace ChMickair.Game
{
    public interface IHikeExtension
    {
        bool Modal { get; }
        void HikeFrame(float dt, ref PlayInput input);
        /// <summary>Fenêtre ouverte en vol (v24) : le focus y reste, Échap la ferme.</summary>
        void WindowFrame(ref PlayInput input);
        bool HikeTick(float dt);
        void Render(float dt);
        /// <summary>Un pas de vol (v26) : le pilote est lu à chaque pas, en vol seulement.</summary>
        void FlightStep(Paraglider pg);
        bool HidesHiker { get; }
        float MinCameraDistance { get; }
        /// <summary>Trajet en cours (navette, téléphérique, attente à quai) : pas de téléportation (v20).</summary>
        bool Travelling { get; }
        /// <summary>Remet à zéro l'état de trajet (navette arrêtée, attente à quai annulée) : défensif, appelé par une téléportation.</summary>
        void CancelTravel();
        string Prompt();
        /// <summary>Invite du vélo (K) : "" si le vélo n'est pas débloqué ou pendant un trajet (v24).</summary>
        string BikePrompt();
    }
}
