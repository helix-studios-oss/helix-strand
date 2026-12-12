"""Guide pages of the official Traversal module (written to modules/traversal/unity)."""
from common import *
from core_nodes import N
from core_topics import T

TARGET = {"object": "target"}

TRAVERSAL_NODES = {
"traversal.action.grab@1": N(
  ("Makes a character hold on to a climbable, a ledge or a zip line.", "Hace que un personaje se agarre de algo trepable, un borde o una tirolesa."),
  [("Grabbing on a button instead of by touch: turn off *Auto Grab* on the climbable and grab it from an Event.", "Agarrarse con un botón en vez de al tocar: apagá *Auto Grab* en lo trepable y agarralo desde un Event."),
   ("Cutscenes that put a character on a ladder.", "Cinemáticas que ponen a un personaje en una escalera.")],
  tips=[("> It grabs at the point nearest to the character. Finishes as not done when the object has no Strand Climbable, Ledge or Zip Line.", "> Se agarra en el punto más cercano al personaje. Termina como no cumplido si el objeto no tiene Strand Climbable, Ledge ni Zip Line.")],
  related=["traversal.action.let-go@1", "traversal.event.on-start@1", "topic:climbing-and-ledges", "demo:cloud-climb"]),
"traversal.action.let-go@1": N(
  ("Makes a character let go of what it climbs, hangs from or rides.", "Hace que un personaje se suelte de lo que trepa, cuelga o recorre."),
  [("Getting hit while climbing; a rope that breaks.", "Recibir un golpe mientras trepa; una soga que se corta.")],
  tips=[("> The player lets go with jump (and down or crouch on ledges and lines) without any Event.", "> El jugador se suelta con el salto (y abajo o agacharse en bordes y tirolesas) sin ningún Event.")],
  related=["traversal.action.grab@1", "traversal.event.on-end@1"]),
"traversal.state.is@1": N(
  ("True while a character climbs, hangs from a ledge or rides a zip line.", "Verdadera mientras un personaje trepa, cuelga de un borde o va en tirolesa."),
  [("No attacks or dashes while climbing.", "Nada de ataques ni dashes mientras trepa.")],
  related=["traversal.state.current@1"]),
"traversal.state.current@1": N(
  ("What the character is traversing: climb, hang or zipline, or empty.", "Qué está atravesando el personaje: climb, hang o zipline, o vacío."),
  [("Showing a hint for the controls of each one.", "Mostrar una ayuda con los controles de cada uno.")],
  related=["traversal.state.is@1"]),
"traversal.event.on-start@1": N(
  ("Fires on a character's own Events when it grabs something. Target is what it grabbed.", "Se dispara en los Events del propio personaje cuando se agarra de algo. Target es lo que agarró."),
  [("Grab sounds, the zip line's whirr, a hint on screen.", "Sonidos de agarre, el zumbido de la tirolesa, una ayuda en pantalla.")],
  tips=[("> *kind* filters: climb, hang or zipline. Args: `kind`.", "> *kind* filtra: climb, hang o zipline. Args: `kind`.")],
  related=["traversal.event.on-end@1", "topic:climbing-and-ledges", "demo:cloud-climb"],
  examples=[ex(("Zip line sound", "Sonido de tirolesa"), ("On the player, with an Audio Source.", "En el jugador, con un Audio Source."),
     ev(("Whirr", "Zumbido"), [n("traversal.event.on-start@1", kind="zipline")], [n("audio.sound.play@1")]))]),
"traversal.event.on-end@1": N(
  ("Fires on a character's own Events when it lets go. Target is what it let go of.", "Se dispara en los Events del propio personaje cuando se suelta. Target es lo que soltó."),
  [("Stopping a sound; counting ladders climbed; a checkpoint at the top.", "Cortar un sonido; contar escaleras trepadas; un checkpoint arriba.")],
  tips=[("> Args: `kind` and `how`: top (climbed out), bottom, jump, drop, end (of a zip line), let-go (the Instruction) or gone.", "> Args: `kind` y `how`: top (salió arriba), bottom, jump, drop, end (de la tirolesa), let-go (la Instruction) o gone.")],
  related=["traversal.event.on-start@1"]),
"traversal.action.parkour@1": N(
  ("Makes a character do the parkour move its jump or crouch button would do toward where it faces.", "Hace que un personaje haga el movimiento de parkour que haría su botón de saltar o agacharse hacia donde mira."),
  [("A guard that vaults the fence when it chases the player.", "Un guardia que salta la valla cuando persigue al jugador."),
   ("A companion that jumps down from a wall after the player.", "Un compañero que salta desde un muro detrás del jugador.")],
  tips=[("> Jump: vault, climb onto, or jump up to a ledge. Crouch: slide under, lower itself to hang from the edge, or jump down. The character needs a Strand Parkour. Finishes as not done when there is nothing to do there or it is not on the ground.", "> Saltar: saltar por encima, trepar arriba o saltar a un borde. Agacharse: deslizarse por debajo, bajar a colgarse del borde o saltar abajo. El personaje necesita un Strand Parkour. Termina como no cumplido si no hay nada que hacer ahí o no está en el suelo.")],
  related=["traversal.state.parkour-is@1", "traversal.event.on-parkour@1", "topic:parkour"]),
"traversal.state.parkour-is@1": N(
  ("True while a character does a parkour move (that one, when set).", "Verdadera mientras un personaje hace un movimiento de parkour (ese, si se indica)."),
  [("No shooting while vaulting.", "No disparar mientras salta por encima.")],
  related=["traversal.state.parkour@1"]),
"traversal.state.parkour@1": N(
  ("The parkour move the character is doing: vault, vault-over, slide, step-up, climb-up, ledge-grab, drop-to-ledge or jump-down. Empty otherwise.", "El movimiento de parkour que hace el personaje: vault, vault-over, slide, step-up, climb-up, ledge-grab, drop-to-ledge o jump-down. Vacío si ninguno."),
  [("Showing the move on a debug label.", "Mostrar el movimiento en un texto de prueba.")],
  related=["traversal.state.parkour-is@1"]),
"traversal.event.on-parkour@1": N(
  ("Fires on a character's own Events when a parkour move starts or ends.", "Se dispara en los Events del propio personaje cuando empieza o termina un movimiento de parkour."),
  [("A grunt on a vault; dust when a slide ends; a style score.", "Un quejido al saltar; polvo al terminar un deslizamiento; un puntaje de estilo.")],
  tips=[("> *move* and *when* filter. Args: `move`, `when` (start or end).", "> *move* y *when* filtran. Args: `move`, `when` (start o end).")],
  related=["traversal.action.parkour@1", "topic:parkour"],
  examples=[ex(("Vault sound", "Sonido de salto"), ("On the player, with an Audio Source.", "En el jugador, con un Audio Source."),
     ev(("Vault", "Salto"), [n("traversal.event.on-parkour@1", move="vault", when="start")], [n("audio.sound.play@1")]))]),
}

def topic(id_, title, icon, order, summary, body, related): return T(id_, title, icon, order, summary, body, related=related)

TRAVERSAL_TOPICS = [
topic("climbing-and-ledges", ("Ladders, ledges and zip lines", "Escaleras, bordes y tirolesas"), "mountain", 48,
  ("Mark what can be climbed, hung from or ridden; Strand Characters do the rest.", "Marcá lo que se puede trepar, colgar o recorrer; los Strand Characters hacen el resto."),
  [("## Climbables", "## Trepables"),
   ("Add **Strand Climbable** to an object at the bottom of a ladder or a climbing wall: its up axis is the way up, its blue axis points out toward the climber, *Height* is how high it goes and *Width* lets the character move sideways. Walking into it climbs it; at the top the character climbs out onto what it leans on.",
    "Agregá **Strand Climbable** a un objeto al pie de una escalera o una pared para trepar: su eje para arriba es la subida, su eje azul apunta hacia el que trepa, *Height* es cuánto sube y *Width* deja moverse de costado. Caminar hacia ella la trepa; arriba el personaje sale sobre lo que la sostiene."),
   ("## Ledges", "## Bordes"),
   ("Add **Strand Ledge** on the edge of a platform, blue axis out over the drop. A character falling past it grabs it and hangs: left and right shimmy, up or jump climbs up, down or crouch drops.",
    "Agregá **Strand Ledge** en el borde de una plataforma, con el eje azul hacia afuera, sobre el vacío. Un personaje que cae al lado lo agarra y queda colgado: izquierda y derecha se mueven de costado, arriba o saltar sube, abajo o agacharse se suelta."),
   ("## Zip lines", "## Tirolesas"),
   ("Add **Strand Zip Line** at the start and point *End* to where it ends. Jump into it to ride it to the end; jump again to let go with a hop.",
    "Agregá **Strand Zip Line** al principio y apuntá *End* a donde termina. Saltá hacia ella para ir hasta el final; saltá de nuevo para soltarte con un salto."),
   ("> [[traversal.event.on-start@1|When it grabs]] and [[traversal.event.on-end@1|When it lets go]] fire on the character's own Events for sounds and effects. Turn off *Auto Grab* to grab only with [[traversal.action.grab@1|Grab]].",
    "> [[traversal.event.on-start@1|When it grabs]] y [[traversal.event.on-end@1|When it lets go]] se disparan en los Events del propio personaje para sonidos y efectos. Apagá *Auto Grab* para agarrarse solo con [[traversal.action.grab@1|Grab]].")],
  ["traversal.action.grab@1", "traversal.event.on-start@1", "topic:character-movement"]),
topic("parkour", ("Parkour", "Parkour"), "person-standing", 48,
  ("Strand Parkour lets a Strand Character vault, climb onto blocks, slide under bars and jump to ledges.", "Strand Parkour deja que un Strand Character salte obstáculos, trepe bloques, se deslice por debajo y salte a bordes."),
  [("## The buttons", "## Los botones"),
   ("Add **Strand Parkour** next to a Strand Character. Jump in front of a low obstacle vaults it (a long vault when it is deep), in front of a block steps or climbs onto it, and under a **Strand Ledge** jumps up and hangs from it. Crouch while running at a bar slides under it; at an edge it lowers the character to hang from the Strand Ledge there, or jumps down. Sprinting at a low obstacle or a bar does it by itself.",
    "Agregá **Strand Parkour** junto a un Strand Character. Saltar frente a un obstáculo bajo lo salta (un salto largo si es profundo), frente a un bloque sube o trepa, y debajo de un **Strand Ledge** salta y se cuelga. Agacharse corriendo hacia una barra se desliza por debajo; en un borde baja a colgarse del Strand Ledge que haya, o salta abajo. Corriendo a fondo contra un obstáculo bajo o una barra lo hace solo."),
   ("## Sizes and hints", "## Medidas y pistas"),
   ("Probes in front of the character measure the obstacle: how high, how deep, what is behind it. *Sizes* sets the limits of each move. Put **Strand Parkour Surface** on an obstacle to decide for it: vault it, slide under it, only climb it, or no parkour.",
    "Unas sondas frente al personaje miden el obstáculo: qué alto, qué profundo, qué hay detrás. *Sizes* fija los límites de cada movimiento. Poné **Strand Parkour Surface** en un obstáculo para decidir por él: saltarlo, deslizarse por debajo, solo treparlo, o nada de parkour."),
   ("> *Animation* names the Animator state each move plays. [[traversal.event.on-parkour@1|When it does parkour]] fires when a move starts and ends.",
    "> *Animation* nombra el estado del Animator que reproduce cada movimiento. [[traversal.event.on-parkour@1|When it does parkour]] se dispara cuando un movimiento empieza y termina.")],
  ["traversal.action.parkour@1", "topic:climbing-and-ledges", "topic:character-movement"]),
]
