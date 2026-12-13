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
//   VehicleView — le véhicule (navette, cabine) : la caméra est à l'extérieur et le suit (v29) ;
//   Travelling / CancelTravel — trajet en cours : « Aller à… », la carte et la reprise sont refusés pendant un trajet (v20) ;
//              CancelTravel remet l'état de trajet à zéro si une téléportation y parvient malgré tout ;
//   Prompt     — invite d'action (« E : parler à Lucie »…) ; "" si aucune ;
//   PhotoPressed — touche O (v32) : cadrage de l'appareil photo (défis photo), à pied comme en vol ;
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
        /// <summary>Véhicule en cours (navette, cabine) : cible de la caméra extérieure et cap de sa marche (v29). False à pied.</summary>
        bool VehicleView(out UnityEngine.Vector3 target, out float headingDeg, out bool aloft);
        float MinCameraDistance { get; }
        /// <summary>Trajet en cours (navette, téléphérique, attente à quai) : pas de téléportation (v20).</summary>
        bool Travelling { get; }
        /// <summary>Remet à zéro l'état de trajet (navette arrêtée, attente à quai annulée) : défensif, appelé par une téléportation.</summary>
        void CancelTravel();
        string Prompt();
        /// <summary>Invite du vélo (K) : "" si le vélo n'est pas débloqué ou pendant un trajet (v24). Porte aussi l'invite du bus
        /// magique (v30) : monter, ou descendre quand on est au volant.</summary>
        string BikePrompt();
        /// <summary>Au volant du bus magique (v30) : pas de décollage, pas de marche ; la caméra suit le bus.</summary>
        bool InMagicBus { get; }
        /// <summary>Touche O (v32) : l'appareil photo, à pied comme en vol ; la caméra donne le cadrage (position, direction).</summary>
        void PhotoPressed(UnityEngine.Vector3 camPos, UnityEngine.Vector3 camForward);
    }
}
