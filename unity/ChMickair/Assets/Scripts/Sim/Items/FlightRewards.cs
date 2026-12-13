namespace ChMickair.Sim
{
    /// <summary>CHANTIER 11 : la paie au fil du vol (une pièce par 5 km, une par 150 m au-dessus du record) est REMPLACÉE par les
    /// paliers du bilan de vol (FlightRewardValues, FlightBilans), payés une fois après le posé : plus de double paiement.
    /// Ce compteur reste en jeu pour le bonus de posé précis (PrecisionBonus, une fois par terrain, hors plafond), pour le
    /// plafond partagé (FlightCapCoins = FlightRewardValues.CapCoins) et pour les estimations « ≈ N vols » de la boutique ;
    /// AddDistance / AddAltitude ne sont plus appelés par le jeu (gardés pour leurs tests).
    /// Ancien texte (v12, règles v17) : une pièce par tranche de 5 km parcourus au sol en vol, et une pièce
    /// par tranche de 150 m de gain d'altitude AU-DESSUS DU RECORD du vol courant (on ne repaye pas une ascendance déjà
    /// payée). Les pièces de vol sont plafonnées par vol (FlightCapCoins). Le bonus de posé précis (PrecisionCoins) est
    /// payé une seule fois par terrain : le drapeau est gardé par l'appelant (RegionRewards). Les restes sont gardés d'un
    /// appel à l'autre, sauf au nouveau vol (StartFlight).</summary>
    public sealed class FlightRewardMeter
    {
        public const float DistanceStepM = 5000f;
        public const float LiftStepM = 150f;
        /// <summary>Bonus d'atterrissage de précision : posé à moins de ce rayon du centre d'un terrain officiel (m).</summary>
        public const float PrecisionRadiusM = 10f;
        /// <summary>Pièces du bonus d'atterrissage de précision (une fois par terrain).</summary>
        public const int PrecisionCoins = 5;
        /// <summary>Plafond des pièces de vol pour un même vol (30 depuis le chantier 11 ; valeur dans FlightRewardValues).</summary>
        public const int FlightCapCoins = FlightRewardValues.CapCoins;

        float _distanceAcc, _liftAcc;
        float _peakAltM = float.NaN, _liftM;
        int _flightCoins;

        /// <summary>Pièces de vol gagnées depuis le début du vol courant (plafonnées).</summary>
        public int FlightCoins => _flightCoins;
        /// <summary>Vrai une fois le plafond du vol atteint : plus aucune pièce de vol jusqu'au vol suivant.</summary>
        public bool FlightCapReached => _flightCoins >= FlightCapCoins;
        /// <summary>Gain d'altitude total du vol, compté au-dessus du record (m).</summary>
        public float LiftM => _liftM;

        /// <summary>Nouveau vol (décollage depuis le sol) : compteurs, record et plafond repartent de zéro.</summary>
        public void StartFlight()
        {
            _distanceAcc = 0f;
            _liftAcc = 0f;
            _peakAltM = float.NaN;
            _liftM = 0f;
            _flightCoins = 0;
        }

        /// <summary>Ajoute une distance parcourue (m) ; renvoie le nombre de pièces gagnées (plafond compris).</summary>
        public int AddDistance(float m)
        {
            if (m <= 0f) return 0;
            _distanceAcc += m;
            int n = (int)(_distanceAcc / DistanceStepM);
            _distanceAcc -= n * DistanceStepM;
            return Pay(n);
        }

        /// <summary>Altitude absolue du pilote (m) : seule la part au-dessus du record du vol paie (une pièce par 150 m).
        /// Renvoie le nombre de pièces gagnées (plafond compris).</summary>
        public int AddAltitude(float altM)
        {
            float gain = RaiseRecord(altM);
            if (gain <= 0f) return 0;
            _liftM += gain;
            _liftAcc += gain;
            int n = (int)(_liftAcc / LiftStepM);
            _liftAcc -= n * LiftStepM;
            return Pay(n);
        }

        /// <summary>Gain moyen réaliste d'un vol typique (pièces) : environ 10 km au sol (2 pièces) et 450 m de gain au-dessus
        /// du record (3 pièces) ; sert à l'estimation « ≈ N vols en moyenne » sous les prix.</summary>
        public const int TypicalCoinsPerFlight = 5;

        /// <summary>Nombre de vols pour gagner `coins` pièces, au gain moyen d'un vol typique (TypicalCoinsPerFlight) :
        /// libellé « ≈ N vols en moyenne ». Au moins 1 pour une somme positive.</summary>
        public static int FlightsOnAverage(int coins) => coins <= 0 ? 0 : (coins + TypicalCoinsPerFlight - 1) / TypicalCoinsPerFlight;

        /// <summary>Nombre de vols pour gagner `coins` pièces si chaque vol atteint son plafond (FlightCapCoins) : « N au mieux ».</summary>
        public static int FlightsAtBest(int coins) => coins <= 0 ? 0 : (coins + FlightCapCoins - 1) / FlightCapCoins;

        /// <summary>Altitude vue sans rien payer (pilote hors vol payant : leçon, mission, compétition) : le record suit,
        /// si bien qu'une altitude gagnée pendant ce temps ne paie pas après coup.</summary>
        public void NoteAltitude(float altM) => RaiseRecord(altM);

        /// <summary>Bonus de posé précis : PrecisionCoins si le posé est dans le rayon, terrain pas encore payé ; sinon 0.
        /// Hors plafond de vol.</summary>
        public static int PrecisionBonus(float distanceToCentreM, bool alreadyPaidHere)
            => IsPrecise(distanceToCentreM) && !alreadyPaidHere ? PrecisionCoins : 0;

        /// <summary>Vrai si le posé est assez près du centre du terrain officiel pour le bonus de précision.</summary>
        public static bool IsPrecise(float distanceToCentreM) => distanceToCentreM < PrecisionRadiusM;

        /// <summary>Met le record à jour ; renvoie le gain au-dessus de l'ancien record (0 si rien de nouveau).
        /// Le premier point du vol fixe le record sans rien gagner.</summary>
        float RaiseRecord(float altM)
        {
            if (float.IsNaN(_peakAltM))
            {
                _peakAltM = altM;
                return 0f;
            }
            if (altM <= _peakAltM) return 0f;
            float gain = altM - _peakAltM;
            _peakAltM = altM;
            return gain;
        }

        int Pay(int n)
        {
            int room = FlightCapCoins - _flightCoins;
            if (n > room) n = room;
            if (n < 0) n = 0;
            _flightCoins += n;
            return n;
        }
    }
}
