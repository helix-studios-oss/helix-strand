"""Guide pages of the official Locomotion module (written to modules/locomotion/unity)."""
from common import *
from core_nodes import N
from core_topics import T

LOCOMOTION_NODES = {
"locomotion.action.set-gait@1": N(
  ("Sets the gait a character keeps when the sprint input is not held: walk, run or sprint.", "Fija el paso que mantiene un personaje cuando no se aprieta correr: caminar, trotar o correr."),
  [("A guard that walks while it patrols and runs once it sees the player.", "Un guardia que camina mientras patrulla y corre cuando ve al jugador."),
   ("Walking inside a town, running outside.", "Caminar dentro de un pueblo, trotar afuera.")],
  tips=[("> Its overlay can still hold it to a walk (a heavy box). The speeds of each gait are in the Gaits section of Strand Locomotion.", "> Su overlay igual puede dejarlo caminando (una caja pesada). Las velocidades de cada paso están en la sección Gaits de Strand Locomotion.")],
  related=["locomotion.state.gait-is@1", "locomotion.event.on-gait-change@1", "topic:locomotion"],
  examples=[ex(("Walk in town", "Caminar en el pueblo"), ("On a trigger zone at the town gate.", "En una zona trigger en la entrada del pueblo."),
     ev(("Town", "Pueblo"), [n("unity.physics.on-trigger-enter@1")], [n("locomotion.action.set-gait@1", character={"object": "target"}, gait="walk")]))]),
"locomotion.action.set-rotation@1": N(
  ("Makes a character face where it goes, or where the camera looks.", "Hace que un personaje mire hacia donde va, o hacia donde mira la cámara."),
  [("A shooter section where the hero strafes; exploration where it turns freely.", "Una parte de tiros donde el héroe se mueve de costado; exploración donde gira libre.")],
  tips=[("> Facing the camera it walks sideways and backwards at the Strafe and Backward speeds, and still turns to where it goes when it sprints. Aiming faces the camera whatever this says.", "> Mirando a la cámara camina de costado y hacia atrás a las velocidades Strafe y Backward, y al correr igual gira hacia donde va. Apuntar mira a la cámara diga lo que diga esto.")],
  related=["locomotion.state.rotation-is@1", "locomotion.action.aim@1", "topic:locomotion"]),
"locomotion.action.aim@1": N(
  ("Makes a character aim: it faces the camera, turns fast and cannot sprint.", "Hace que un personaje apunte: mira a la cámara, gira rápido y no puede correr."),
  [("Aiming for a scripted shot; a companion that aims at what the player aims at.", "Apuntar en un disparo guionado; un compañero que apunta a lo que apunta el jugador.")],
  tips=[("> The player also aims while holding the Aiming input (right mouse button by default). Its overlay takes its aimed pose.", "> El jugador también apunta mientras mantiene el botón de Aiming (botón derecho del mouse por defecto). Su overlay toma la pose de apuntar.")],
  related=["locomotion.state.is-aiming@1", "locomotion.event.on-aim@1", "topic:locomotion"]),
"locomotion.action.set-overlay@1": N(
  ("Lays one of the character's overlays over its locomotion: a rifle held, a box carried, an injured arm.", "Pone uno de los overlays del personaje sobre su locomoción: un rifle en las manos, una caja cargada, un brazo herido."),
  [("Picking up a box: the arms hold it while the legs keep walking.", "Levantar una caja: los brazos la sostienen mientras las piernas siguen caminando."),
   ("Drawing a weapon; limping after a heavy hit.", "Sacar un arma; renguear después de un golpe fuerte.")],
  tips=[("> The one on goes out, then the new one comes in, so two are never mixed. Empty takes it off. Finishes as not done when the character has no overlay with that name.", "> El que está sale y después entra el nuevo, así nunca se mezclan dos. Vacío lo saca. Termina como no cumplido si el personaje no tiene un overlay con ese nombre.")],
  related=["locomotion.action.next-overlay@1", "locomotion.state.overlay-is@1", "locomotion.event.on-overlay-change@1", "topic:locomotion"],
  examples=[ex(("Holster and draw", "Guardar y sacar"), ("On the player, with Strand Locomotion and an overlay named Rifle.", "En el jugador, con Strand Locomotion y un overlay llamado Rifle."),
     ev(("Draw", "Sacar"), [on_press("<Keyboard>/1")], [n("locomotion.action.set-overlay@1", overlay="Rifle")]))]),
"locomotion.action.next-overlay@1": N(
  ("Goes to the next overlay of the character's list, or the one before, going round through none.", "Pasa al siguiente overlay de la lista del personaje, o al anterior, dando la vuelta por ninguno."),
  [("A button that cycles weapons held in the hands.", "Un botón que va cambiando el arma en las manos.")],
  tips=[("> The Overlays section has a Next Input that does this without any Event.", "> La sección Overlays tiene un Next Input que hace esto sin ningún Event.")],
  related=["locomotion.action.set-overlay@1"]),
"locomotion.state.gait-is@1": N(
  ("True while the character really moves at that gait.", "Verdadera mientras el personaje realmente se mueve a ese paso."),
  [("Louder footsteps while sprinting; stamina that drains only while sprinting.", "Pasos más fuertes al correr; stamina que baja solo mientras corre.")],
  tips=[("> It is the gait the speed reaches, never above what the rules allow: a sprint asked for while crouched is a run.", "> Es el paso que alcanza la velocidad, nunca más del que permiten las reglas: correr agachado es trotar.")],
  related=["locomotion.state.gait@1", "locomotion.event.on-gait-change@1"]),
"locomotion.state.rotation-is@1": N(
  ("True while the character faces where it goes, where the camera looks, or aims.", "Verdadera mientras el personaje mira hacia donde va, hacia donde mira la cámara, o apunta."),
  [("Showing a crosshair only while it faces the camera.", "Mostrar la mira solo mientras mira a la cámara.")],
  related=["locomotion.action.set-rotation@1", "locomotion.state.is-aiming@1"]),
"locomotion.state.is-aiming@1": N(
  ("True while the character aims.", "Verdadera mientras el personaje apunta."),
  [("Shooting only while aiming; zooming the camera in.", "Disparar solo apuntando; acercar la cámara.")],
  tips=[("> False during an action (a dodge) and in the air when Allow In Air is off, even with the input held.", "> Falsa durante una acción (una esquiva) y en el aire si Allow In Air está apagado, aunque se mantenga el botón.")],
  related=["locomotion.action.aim@1", "locomotion.event.on-aim@1"]),
"locomotion.state.overlay-is@1": N(
  ("True while the character has this overlay asked for. Empty: true when it has none.", "Verdadera mientras el personaje tiene pedido este overlay. Vacío: verdadera si no tiene ninguno."),
  [("Opening doors only with free hands.", "Abrir puertas solo con las manos libres.")],
  related=["locomotion.state.overlay@1", "locomotion.action.set-overlay@1"]),
"locomotion.state.gait@1": N(
  ("walk, run or sprint: the gait the character really moves at.", "walk, run o sprint: el paso al que realmente se mueve el personaje."),
  [("Showing the gait on a debug label; choosing a footstep sound.", "Mostrar el paso en un texto de prueba; elegir un sonido de pasos.")],
  related=["locomotion.state.gait-is@1"]),
"locomotion.state.overlay@1": N(
  ("The name of the overlay the character has asked for, or empty.", "El nombre del overlay que el personaje tiene pedido, o vacío."),
  [("Showing what the hero carries in the HUD.", "Mostrar en el HUD qué lleva el héroe.")],
  related=["locomotion.state.overlay-is@1"]),
"locomotion.event.on-gait-change@1": N(
  ("Fires on a character's own Events when the gait it really moves at changes.", "Se dispara en los Events del propio personaje cuando cambia el paso al que realmente se mueve."),
  [("Breathing sounds when it starts sprinting; dust when it stops.", "Sonido de respiración al empezar a correr; polvo al frenar.")],
  tips=[("> *gait* filters. Args: `gait`, `from` (walk, run or sprint).", "> *gait* filtra. Args: `gait`, `from` (walk, run o sprint).")],
  related=["locomotion.state.gait-is@1", "topic:locomotion"]),
"locomotion.event.on-aim@1": N(
  ("Fires on a character's own Events when it starts or stops aiming.", "Se dispara en los Events del propio personaje cuando empieza o deja de apuntar."),
  [("Showing and hiding a crosshair; moving the camera over the shoulder.", "Mostrar y esconder la mira; mover la cámara sobre el hombro.")],
  tips=[("> *when* filters: start or stop. Args: `aiming`.", "> *when* filtra: start o stop. Args: `aiming`.")],
  related=["locomotion.state.is-aiming@1", "locomotion.action.aim@1"]),
"locomotion.event.on-overlay-change@1": N(
  ("Fires on a character's own Events when another overlay is asked for.", "Se dispara en los Events del propio personaje cuando se pide otro overlay."),
  [("A sound when a weapon is drawn; a hint for what the new pose allows.", "Un sonido al sacar un arma; una ayuda con lo que permite la nueva pose.")],
  tips=[("> *overlay* filters. Args: `overlay` (empty for none), `from`.", "> *overlay* filtra. Args: `overlay` (vacío si es ninguno), `from`.")],
  related=["locomotion.action.set-overlay@1"]),
}

LOCOMOTION_TOPICS = [
T("locomotion", ("Gaits, strafing, aiming and overlays", "Pasos, strafe, apuntar y overlays"), "footprints", 47,
  ("Strand Locomotion gives a Strand Character walk, run and sprint, strafing, aiming and poses laid over the legs.", "Strand Locomotion le da a un Strand Character caminar, trotar y correr, strafe, apuntar y poses sobre las piernas."),
  [("## Gaits", "## Pasos"),
   ("Add **Strand Locomotion** next to a Strand Character. *Gaits* sets the gait it keeps (walk or run; the sprint input sprints) and the top speed of each, going forwards, sideways and backwards, standing, crouched and prone. A sprint needs room: it becomes a run while crouched, aiming, or going sideways facing the camera.",
    "Agregá **Strand Locomotion** junto a un Strand Character. *Gaits* fija el paso que mantiene (caminar o trotar; el botón de correr corre) y la velocidad máxima de cada uno, hacia adelante, de costado y hacia atrás, de pie, agachado y cuerpo a tierra. Correr tiene reglas: es trotar si está agachado, apuntando o yendo de costado mirando a la cámara."),
   ("## Rotation and aiming", "## Rotación y apuntar"),
   ("*Rotation* picks where it faces: where it goes, or where the camera looks (it then strafes and backs up). Holding the *Aiming* input faces the camera, turning fast, and forbids sprinting.",
    "*Rotation* elige hacia dónde mira: hacia donde va, o hacia donde mira la cámara (entonces se mueve de costado y hacia atrás). Mantener el botón de *Aiming* mira a la cámara, girando rápido, y no deja correr."),
   ("## Overlays", "## Overlays"),
   ("A **Locomotion Overlay** asset (Assets > Create > Strand > Locomotion Overlay) is a pose for the upper body laid over whatever the legs do: from a clip, region by region, and from hand targets solved with IK, with an object in the hand. List them in *Overlays* and switch with [[locomotion.action.set-overlay@1|Set overlay]]. A dodge, a climb or lying prone lets the overlay go; it comes back afterwards.",
    "Un asset **Locomotion Overlay** (Assets > Create > Strand > Locomotion Overlay) es una pose del torso que se pone sobre lo que hagan las piernas: desde un clip, por región, y con objetivos para las manos resueltos con IK, con un objeto en la mano. Listalos en *Overlays* y cambiá con [[locomotion.action.set-overlay@1|Set overlay]]. Una esquiva, trepar o estar cuerpo a tierra suelta el overlay; después vuelve.")],
  related=["locomotion.action.set-gait@1", "locomotion.action.aim@1", "locomotion.action.set-overlay@1", "topic:character-movement"]),
]
