class_name WingSpec
extends RefCounted
## Fiche technique d'une voile (marque fictive, caractéristiques réalistes).
## Les « cibles » (target_*) sont les performances annoncées : un test
## automatique vérifie que la simulation les atteint (tests/test_flight.gd).

# --- Identité ---
var brand := ""
var model := ""
var size := ""
var certification := ""          ## EN-A … EN-D, CCC
var cells: int = 40

# --- Géométrie ---
var flat_area: float = 23.5      ## m²
var flat_span: float = 11.0      ## m
var projected_span: float = 8.8  ## m
var root_chord: float = 2.65     ## m
var line_length: float = 6.9     ## m, mousquetons → intrados au centre
var canopy_mass: float = 3.9     ## kg
var ptv_min: float = 75.0        ## Poids total volant (kg)
var ptv_max: float = 95.0

# --- Aérodynamique du profil (par panneau, en radians) ---
var cl_slope: float = 3.6        ## dCl/dα
var alpha_zero: float = -0.105  ## α de portance nulle (profil très cambré)
var alpha_stall: float = 0.29    ## Décrochage (≈ 16,6°)
var tip_loss: float = 0.20       ## Perte de portance en bout d'aile (tourbillons marginaux)
var cd0: float = 0.013           ## Traînée de profil
var cd_induced: float = 0.045    ## k : Cd += k·Cl²
var cd_stall: float = 0.45       ## Traînée en décrochage
var stall_lift_drop: float = 0.25  ## Part de portance perdue une fois décroché
var stall_recovery: float = 3.0    ## Moment qui ramène la voile en vol mains hautes
var brake_camber: float = 0.20   ## Cambrure ajoutée par 100 % de frein (rad d'α0)
var brake_drag: float = 0.05     ## Traînée ajoutée par 100 % de freinage symétrique
var brake_drag_asym: float = 0.10  ## … et par un frein tiré seul
## Efficacité « latérale » d'un frein seul (paramètre d'étalonnage) : sur une
## voile en arc, le côté freiné porte davantage, sa force pousse la voile de
## ce côté et fait pencher tout le système dans le virage.
var brake_asym_lift: float = 4.5
var brake_stall_shift: float = 0.05  ## Le décrochage arrive plus tôt freiné (rad)
var trim_pitch: float = -0.035    ## Calage voile / suspentes (rad, − = nez bas). Ce léger piqué
                                 ## fait « avancer » la voile seule : c'est lui qui la sort
                                 ## d'un décrochage parachutal quand on lève les mains.
var speedbar_pitch: float = 0.10 ## Calage retiré par l'accélérateur à fond (rad)
## Les freins tirent le bord de fuite : ils cambrent le profil ET raccourcissent
## l'arrière du suspentage, ce qui cabre la voile. Cabrage à 100 % (rad).
var brake_pitch: float = 0.17
var collapse_alpha: float = -0.06    ## Sous cet α local : fermeture
var reinflate_alpha: float = 0.0     ## Au-dessus : réouverture possible
var reinflate_rate: float = 1.4      ## Vitesse de réouverture (1/s à 10 m/s)

# --- Amortissements aérodynamiques de la voile (N·m par rad/s) ---
## Effets non captés par les 8 panneaux : déformation du tissu, air entraîné.
var pitch_damping: float = 60.0
var yaw_damping: float = 60.0
var roll_damping: float = 60.0

# --- Cibles annoncées (fiche constructeur) ---
var target_trim_kmh: float = 38.0
var target_top_kmh: float = 51.0
var target_min_sink: float = 1.1
var target_glide: float = 9.0


## La première voile du jeu : Windastur Bio, taille M — voile légère de
## Hike & Fly, EN-B « basse », esprit Windtech Bios M (marque fictive).
static func windastur_bio_m() -> WingSpec:
	var w := WingSpec.new()
	w.brand = "Windastur"
	w.model = "Bio"
	w.size = "M"
	w.certification = "EN-B"
	w.cells = 46
	return w


func display_name() -> String:
	return "%s %s %s" % [brand, model, size]


func mean_chord() -> float:
	return flat_area / flat_span


func flat_aspect_ratio() -> float:
	return flat_span * flat_span / flat_area
