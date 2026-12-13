using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChMickair.Game.Audio;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Shop;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChMickair.Game.UI
{
    // Partie « MainMenu.Missions.cs » de MainMenu (découpage du lot 0 : aucun changement de comportement).
    public sealed partial class MainMenu
    {
        /// <summary>Onglet « Missions » (école et missions) : le menu de jeu s'y abonne pour lancer ou arrêter une tâche.</summary>
        public MissionsMenu Missions => _missions;
    }
}
