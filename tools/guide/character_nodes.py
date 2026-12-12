"""Guide pages of the official Character module (written to modules/character/unity)."""
from common import *
from core_nodes import N
from core_topics import T

TARGET = {"object": "target"}
SPAWN = {"object": "#0"}

def sound(): return n("audio.sound.play@1")
def on_enter(): return n("unity.physics.on-trigger-enter@1", tag="Player")

CHARACTER_NODES = {
# ---------------------------------------------------------------- control
"character.control.set-player@1": N(
  ("Gives the player control of a character, or takes it away.", "Le da al jugador el control de un personaje, o se lo saca."),
  [("Cutscenes and dialogues: take control away, walk the character somewhere, give it back.", "Cinemáticas y diálogos: sacar el control, llevar al personaje caminando a algún lado, devolverlo."),
   ("Death and menus: the character stops answering to the stick.", "Muerte y menús: el personaje deja de responder al stick.")],
  tips=[("> Without control it does not stop falling: gravity and Instructions still move it.", "> Sin control no deja de caer: la gravedad y las Instructions lo siguen moviendo.")],
  related=["character.action.walk-to@1", "character.control.is-player@1", "topic:character-movement"]),
"character.control.is-player@1": N(
  ("True while the player's input moves the character.", "Verdadera mientras el input del jugador mueve al personaje."),
  [("Ignoring buttons during cutscenes: only attack if the player is in control.", "Ignorar botones durante cinemáticas: atacar solo si el jugador tiene el control.")],
  related=["character.control.set-player@1"]),
# ---------------------------------------------------------------- actions
"character.action.jump@1": N(
  ("Makes a character jump, if it can: from the ground, just after walking off a ledge, or in the air with an air jump left.", "Hace saltar a un personaje, si puede: desde el piso, justo después de salirse de un borde, o en el aire si le queda un salto aéreo."),
  [("Characters that the player does not control: an enemy that hops, a frog.", "Personajes que no controla el jugador: un enemigo que salta, una rana."),
   ("A jump button different from the character's jump input.", "Un botón de salto distinto del input de salto del personaje.")],
  [("The player's own jump: the Strand Character already jumps with its jump input (Space or the gamepad's south button).", "El salto del propio jugador: el Strand Character ya salta con su input de salto (Espacio o el botón sur del gamepad).")],
  tips=[("> Finishes as not done when it cannot jump. *height* 0 uses the character's jump height.", "> Termina como no cumplido cuando no puede saltar. *height* 0 usa la altura de salto del personaje.")],
  related=["character.settings.jump@1", "character.event.on-jump@1", "character.action.launch@1"]),
"character.action.dash@1": N(
  ("Moves a character fast in a straight line for a moment, without gravity, then goes on.", "Mueve a un personaje rápido en línea recta por un momento, sin gravedad, y sigue."),
  [("A dash or a dodge roll on a button.", "Un dash o una esquiva en un botón."),
   ("An enemy that lunges forward.", "Un enemigo que se abalanza hacia adelante.")],
  tips=[("> *Where the player points* dashes toward the stick, or forward when it is centered. Walls stop it.", "> *Where the player points* sale hacia donde apunta el stick, o hacia adelante si está centrado. Las paredes lo frenan."),
        ("> Gate it with Conditions (a cooldown variable, Is on the ground) so it cannot be spammed.", "> Limitalo con Conditions (una variable de enfriamiento, Is on the ground) para que no se pueda abusar.")],
  related=["character.action.push@1"],
  examples=[ex(("Dash on Q", "Dash con la tecla Q"), ("On the player. The run's Wait makes it a cooldown: pressing again while it runs is ignored.", "En el jugador. El Wait de la ejecución hace de enfriamiento: apretar de nuevo mientras corre se ignora."),
     ev(("Dash", "Dash"), [n("input.button.on-press@1", binding="<Keyboard>/q")], [n("character.action.dash@1", distance=4, seconds=0.2, direction="input"), n("core.control.wait-seconds@1", seconds=0.5)]))]),
"character.action.launch@1": N(
  ("Throws a character up into the air.", "Lanza a un personaje por el aire."),
  [("Jump pads, springs, geysers, a cannon.", "Trampolines, resortes, géiseres, un cañón.")],
  tips=[("> It gets its air jumps back, and the player cannot steer for a quarter of a second.", "> Recupera sus saltos aéreos, y el jugador no puede dirigirlo por un cuarto de segundo.")],
  related=["character.action.jump@1", "character.action.push@1", "demo:cloud-climb"],
  examples=[ex(("Jump pad", "Trampolín"), ("On a pad with a trigger collider.", "En un trampolín con un collider trigger."),
     ev(("Bounce", "Rebotar"), [on_enter()], [n("character.action.launch@1", character=TARGET, height=6)]))]),
"character.action.push@1": N(
  ("Knocks a character back, away from an object.", "Empuja a un personaje hacia atrás, lejos de un objeto."),
  [("Getting hit by an enemy, an explosion, a bumper.", "Recibir un golpe de un enemigo, una explosión, un paragolpes.")],
  tips=[("> *from* is what pushes; the character flies away from it and a bit up.", "> *from* es lo que empuja; el personaje sale despedido lejos de eso y un poco para arriba.")],
  related=["character.action.launch@1"],
  examples=[ex(("Spiky bumper", "Paragolpes con pinchos"), ("On a bumper with a trigger collider: pushes the player away from itself.", "En un paragolpes con collider trigger: empuja al jugador lejos de sí mismo."),
     ev(("Bump", "Rebotar"), [on_enter()], [n("character.action.push@1", character=TARGET, force=10, up=4)]))]),
"character.action.teleport@1": N(
  ("Moves a character somewhere at once, facing where that object faces, and stops it.", "Mueve a un personaje a algún lado al instante, mirando hacia donde mira ese objeto, y lo frena."),
  [("Respawning at a checkpoint after a fall.", "Reaparecer en un checkpoint después de una caída."),
   ("Doors and portals to another part of the level.", "Puertas y portales a otra parte del nivel.")],
  related=["character.action.walk-to@1", "demo:cloud-climb"],
  examples=[ex(("Fall back to the checkpoint", "Volver al checkpoint al caerse"), ("On a big trigger below the level (a kill zone).", "En un trigger grande debajo del nivel (una zona de muerte)."),
     ev(("Fell", "Se cayó"), [on_enter()], [n("character.action.teleport@1", character=TARGET, to=SPAWN)]))]),
"character.action.walk-to@1": N(
  ("Walks a character to an object and waits until it arrives: in a straight line, or around walls along the NavMesh when its Driver is NavMesh Agent.", "Lleva caminando a un personaje hasta un objeto y espera a que llegue: en línea recta, o rodeando paredes por el NavMesh cuando su Driver es NavMesh Agent."),
  [("Cutscenes: walk the hero to the door, then open it.", "Cinemáticas: llevar al héroe hasta la puerta y después abrirla."),
   ("Simple followers that walk to a point.", "Seguidores simples que caminan hasta un punto.")],
  [("Enemies that chase, patrol and give up: use Behavior's Move to and its states.", "Enemigos que persiguen, patrullan y se rinden: usá Move to de Behavior y sus estados.")],
  tips=[("> It works even while the player controls the character: the walk wins until it ends. Finishes as not done when it gets stuck for 2 seconds.", "> Funciona aunque el jugador controle al personaje: la caminata manda hasta que termina. Termina como no cumplido si se traba 2 segundos.")],
  related=["character.control.set-player@1", "character.action.teleport@1"]),
"character.action.crouch@1": N(
  ("Makes a character crouch, lower and slower, or stand up again.", "Hace que un personaje se agache, más bajo y más lento, o que se pare de nuevo."),
  [("Crouch zones, sneaking sections, scripted characters that hide.", "Zonas para agacharse, partes de sigilo, personajes que se esconden.")],
  tips=[("> The player's crouch input (C, Ctrl or the gamepad's east button) crouches too. Under a low ceiling it stays crouched until there is room.", "> El input de agacharse del jugador (C, Ctrl o el botón este del gamepad) también lo agacha. Bajo un techo bajo sigue agachado hasta que hay lugar.")],
  related=["character.state.is-crouching@1"]),
"character.action.ragdoll@1": N(
  ("Makes a character fall limp with its ragdoll, keeping the speed it had, until Recover from ragdoll.", "Hace que un personaje caiga flojo con su ragdoll, manteniendo la velocidad que traía, hasta Recover from ragdoll."),
  [("Knockouts: a big hit, an explosion, a trap that throws the player.", "Knockouts: un golpe fuerte, una explosión, una trampa que tira al jugador."),
   ("Deaths: the enemy drops where it was hit.", "Muertes: el enemigo cae donde lo golpearon.")],
  [("Characters without bones: build the ragdoll first with the Build button of the Ragdoll section (it needs a humanoid Animator).", "Personajes sin huesos: primero armá el ragdoll con el botón Build de la sección Ragdoll (necesita un Animator humanoide).")],
  tips=[("> Finishes as not done when the character has no ragdoll or another module holds it (a ladder, a climb).", "> Termina como no cumplido cuando el personaje no tiene ragdoll u otro módulo lo tiene tomado (una escalera, una trepada)."),
        ("> While limp the Player slot does not move it and the camera keeps following its body.", "> Mientras está flojo, el slot Player no lo mueve y la cámara sigue a su cuerpo.")],
  examples=[ex(("Knocked out by a boulder", "Noqueado por una roca"), ("On the boulder, with a trigger collider.", "En la roca, con collider trigger."),
     ev(("Hit", "Golpe"), [on_enter()], [n("character.action.ragdoll@1", character=TARGET), wait(2), n("character.action.recover@1", character=TARGET)]))],
  related=["character.action.recover@1", "character.state.is-ragdoll@1"]),
"character.action.recover@1": N(
  ("Stands a limp character up where its body lies and gives it back its movement.", "Levanta a un personaje flojo donde quedó su cuerpo y le devuelve el movimiento."),
  [("Getting up after a knockout, a few seconds after Start ragdoll.", "Levantarse después de un knockout, unos segundos después de Start ragdoll.")],
  tips=[("> Finishes as not done when the character was not limp.", "> Termina como no cumplido cuando el personaje no estaba flojo.")],
  related=["character.action.ragdoll@1", "character.state.is-ragdoll@1"]),
# ---------------------------------------------------------------- actions of the Action Sets
"character.action.do@1": N(
  ("Makes a character do one of the actions of its Action Sets: a dodge, a roll, a slide, a gesture, a stance, a stroll.", "Hace que un personaje haga una de las acciones de sus Action Sets: esquivar, rodar, deslizarse, un gesto, una postura, caminar lento."),
  [("Characters the player does not control: an enemy that dodges, a guard that waves.", "Personajes que no controla el jugador: un enemigo que esquiva, un guardia que saluda."),
   ("Scripted moments: the hero opens the chest (a Gesture with a moment where the lid opens).", "Momentos armados: el héroe abre el cofre (un Gesture con un momento en que se abre la tapa).")],
  [("The player's own actions: each action already has an Input; the character does it when the button is pressed.", "Las acciones del propio jugador: cada acción ya tiene su Input; el personaje la hace al apretar el botón.")],
  tips=[("> Add actions in the Actions section of the Strand Character, or in an Action Set asset (Assets > Create > Strand > Character Action Set) shared by many characters.", "> Las acciones se agregan en la sección Actions del Strand Character, o en un asset Action Set (Assets > Create > Strand > Character Action Set) que comparten muchos personajes."),
        ("> Finishes as not done when the character has no action with that id or cannot do it now: in the air, on cooldown, prone, already busy.", "> Termina como no cumplido cuando el personaje no tiene una acción con ese id o no puede hacerla ahora: en el aire, en enfriamiento, cuerpo a tierra, ocupado.")],
  related=["character.event.on-action-start@1", "character.event.on-action-moment@1", "character.state.is-doing@1", "character.action.stop@1"],
  examples=[ex(("Open the chest", "Abrir el cofre"), ("On the chest. The hero's Gesture \"open\" has a moment \"lid\" at 0.6 s; the chest listens for it.", "En el cofre. El Gesture \"open\" del héroe tiene un momento \"lid\" a los 0,6 s; el cofre lo escucha."),
     ev(("Open", "Abrir"), [n("unity.physics.on-trigger-enter@1", tag="Player")], [n("character.action.face@1", character=TARGET), n("character.action.do@1", character=TARGET, action="open")]))]),
"character.action.stop@1": N(
  ("Cuts short the timed action a character is doing.", "Corta la acción con duración que está haciendo un personaje."),
  [("A hit interrupts a gesture; a cutscene starts in the middle of a slide.", "Un golpe interrumpe un gesto; una cinemática empieza en medio de un deslizamiento.")],
  tips=[("> When an action ends fires with completed = false. The Animator goes back to what it was playing.", "> When an action ends se dispara con completed = false. El Animator vuelve a lo que estaba reproduciendo.")],
  related=["character.action.do@1", "character.event.on-action-end@1"]),
"character.action.play@1": N(
  ("Plays a one-off animation on a character, as an action named after the animation, and waits for it.", "Reproduce una animación suelta en un personaje, como una acción con el nombre de la animación, y la espera."),
  [("Cutscenes and NPCs: point, bow, look around, without adding a Gesture to a set.", "Cinemáticas y NPCs: señalar, hacer una reverencia, mirar alrededor, sin agregar un Gesture a un set.")],
  [("Gestures with moments or the player's buttons: add a Gesture action instead.", "Gestos con momentos o con botón del jugador: mejor agregá una acción Gesture.")],
  tips=[("> *face* turns the character to that object first. *Stand still* off lets it walk (an upper-body animation on its own Animator layer).", "> *face* gira primero al personaje hacia ese objeto. Con *Stand still* apagado puede caminar (una animación de torso en su propia capa del Animator).")],
  related=["character.action.do@1", "character.action.face@1"]),
"character.action.stance@1": N(
  ("Makes a character stand, crouch or lie prone, and stay so without holding any input.", "Hace que un personaje se pare, se agache o se tire cuerpo a tierra, y quede así sin mantener ningún input."),
  [("Hiding spots and crawl spaces; NPCs that sit down low or lie in wait.", "Escondites y pasadizos bajos; NPCs que se agachan o esperan tirados.")],
  tips=[("> Prone is low and slow and cannot jump: the jump input gets it up to a crouch. Standing up needs room above the head.", "> Cuerpo a tierra es bajo y lento y no puede saltar: el input de salto lo levanta a agachado. Pararse necesita lugar sobre la cabeza.")],
  related=["character.state.is-prone@1", "character.state.stance@1", "character.action.crouch@1"]),
"character.action.face@1": N(
  ("Turns a character in place toward an object, and keeps it facing there while it stands.", "Gira a un personaje en el lugar hacia un objeto, y lo deja mirando hacia ahí mientras está quieto."),
  [("Taking a position: Walk to the counter, then Face the shopkeeper.", "Posicionarse: Walk to hasta el mostrador y después Face al vendedor."),
   ("Turning to whoever speaks in a dialogue.", "Girarse hacia quien habla en un diálogo.")],
  tips=[("> It turns at the character's turn speed. Moving lets it turn freely again.", "> Gira a la velocidad de giro del personaje. Al moverse vuelve a girar libremente.")],
  related=["character.action.walk-to@1", "character.action.look-at@1"]),
"character.action.look-at@1": N(
  ("Turns a character's head and chest toward an object, over its animation.", "Gira la cabeza y el pecho de un personaje hacia un objeto, encima de su animación."),
  [("NPCs that follow the player with their eyes; a guard that looks at a noise.", "NPCs que siguen al jugador con la mirada; un guardia que mira hacia un ruido.")],
  tips=[("> Needs a humanoid model with IK Pass on its Animator layer. *Look* off goes back to the IK Look At setting.", "> Necesita un modelo humanoide con IK Pass en su capa del Animator. Con *Look* apagado vuelve a lo que diga IK Look At.")],
  related=["character.action.face@1"]),
# ---------------------------------------------------------------- settings
"character.settings.speeds@1": N(
  ("Changes how fast a character walks and runs.", "Cambia qué tan rápido camina y corre un personaje."),
  [("Mud, snow, water: slower. Potions and boosts: faster.", "Barro, nieve, agua: más lento. Pociones y mejoras: más rápido.")],
  related=["character.settings.jump@1", "character.state.speed@1"]),
"character.settings.jump@1": N(
  ("Changes how high a character jumps and how many times it can jump in the air.", "Cambia qué tan alto salta un personaje y cuántas veces puede saltar en el aire."),
  [("Unlocking a double jump (air jumps 1) with a pickup.", "Desbloquear el doble salto (air jumps 1) con un objeto."),
   ("Heavy armor that jumps lower.", "Una armadura pesada que salta menos.")],
  related=["character.action.jump@1", "character.event.on-jump@1", "demo:cloud-climb"],
  examples=[ex(("Double jump feather", "Pluma de doble salto"), ("On a pickup with a trigger collider.", "En un objeto para agarrar con collider trigger."),
     ev(("Take", "Agarrar"), [on_enter()], [n("character.settings.jump@1", character=TARGET, height=1.5, airJumps=1), n("unity.gameobject.destroy@1")]))]),
"character.settings.gravity@1": N(
  ("Changes the gravity of a character.", "Cambia la gravedad de un personaje."),
  [("Low gravity zones, the moon, floaty underwater sections.", "Zonas de baja gravedad, la luna, partes bajo el agua más flotantes.")],
  tips=[("> The default 25 feels snappier than real gravity (9.8). Jumps keep their height: they just take longer.", "> El 25 de fábrica se siente más ágil que la gravedad real (9,8). Los saltos mantienen su altura: solo tardan más.")],
  related=["character.settings.jump@1"]),
# ---------------------------------------------------------------- state
"character.state.is-doing@1": N(
  ("True while the character does an action: a timed one running, or a stance or stroll it is in.", "Verdadera mientras el personaje hace una acción: una con duración en curso, o una postura o caminata lenta en la que está."),
  [("No attacking in the middle of a roll; quieter footsteps while strolling.", "No atacar en medio de una rodada; pasos más silenciosos mientras camina lento.")],
  related=["character.action.do@1", "character.state.action@1"]),
"character.state.is-prone@1": N(
  ("True while the character lies prone.", "Verdadera mientras el personaje está cuerpo a tierra."),
  [("Stealth: prone characters are hard to see.", "Sigilo: un personaje cuerpo a tierra es difícil de ver.")],
  related=["character.action.stance@1"]),
"character.state.is-invulnerable@1": N(
  ("True inside the invulnerable window of the action the character does, such as the middle of a dodge.", "Verdadera dentro de la ventana de invulnerabilidad de la acción que hace el personaje, como el medio de una esquiva."),
  [("Dodging through hits: skip the damage while it is true.", "Esquivar golpes: no aplicar el daño mientras sea verdadera.")],
  related=["character.action.do@1"]),
"character.state.is-idle@1": N(
  ("True while the character has stood still on the ground, doing nothing, for at least some seconds.", "Verdadera mientras el personaje está quieto en el piso, sin hacer nada, hace al menos unos segundos."),
  [("Showing a hint after a while; a sleepy animation.", "Mostrar una ayuda después de un rato; una animación de sueño.")],
  tips=[("> For gestures that play by themselves, use Idle Gestures in the Actions section.", "> Para gestos que se hacen solos, usá Idle Gestures en la sección Actions.")],
  related=["character.state.is-moving@1"]),
"character.state.action@1": N(
  ("The id of the timed action the character does, or empty.", "El id de la acción con duración que hace el personaje, o vacío."),
  [("Showing what the character does in a debug label.", "Mostrar qué hace el personaje en una etiqueta de depuración.")],
  related=["character.state.is-doing@1"]),
"character.state.stance@1": N(
  ("The stance of the character: standing, crouched or prone.", "La postura del personaje: standing, crouched o prone."),
  [("Saving it, or choosing an animation by stance.", "Guardarla, o elegir una animación según la postura.")],
  related=["character.action.stance@1"]),
"character.state.is-grounded@1": N(
  ("True while the character stands on something.", "Verdadera mientras el personaje está parado sobre algo."),
  [("Ground-only actions: attacks, dashes, interacting.", "Acciones solo desde el piso: ataques, dashes, interactuar.")],
  related=["character.state.is-falling@1", "character.event.on-land@1"]),
"character.state.is-crouching@1": N(
  ("True while the character crouches.", "Verdadera mientras el personaje está agachado."),
  [("Stealth: guards do not notice crouching players as far away.", "Sigilo: los guardias no notan tan de lejos a un jugador agachado.")],
  related=["character.action.crouch@1"]),
"character.state.is-ragdoll@1": N(
  ("True while the character lies limp with its ragdoll.", "Verdadera mientras el personaje está tirado y flojo con su ragdoll."),
  [("Ignoring attacks and buttons while knocked out.", "Ignorar ataques y botones mientras está noqueado.")],
  related=["character.action.ragdoll@1", "character.action.recover@1"]),
"character.state.is-running@1": N(
  ("True while the character runs.", "Verdadera mientras el personaje corre."),
  [("Stamina that drains while running; noise that guards hear.", "Energía que se gasta al correr; ruido que escuchan los guardias.")],
  related=["character.settings.speeds@1"]),
"character.state.is-moving@1": N(
  ("True while the character moves sideways.", "Verdadera mientras el personaje se mueve de costado."),
  [("Idle checks: do something after standing still for a while.", "Chequeos de quietud: hacer algo después de estar un rato quieto.")],
  related=["character.state.speed@1"]),
"character.state.is-falling@1": N(
  ("True while the character is in the air and going down.", "Verdadera mientras el personaje está en el aire y bajando."),
  [("Stomps: hurting enemies only when landing on them from above.", "Pisotones: lastimar enemigos solo al caerles encima.")],
  related=["character.state.is-grounded@1"]),
"character.state.speed@1": N(
  ("How fast the character moves sideways, in meters per second.", "Qué tan rápido se mueve el personaje de costado, en metros por segundo."),
  [("Effects that scale with speed: wind lines, camera shake, the pitch of a sound.", "Efectos que crecen con la velocidad: líneas de viento, vibración de cámara, el tono de un sonido.")],
  related=["character.state.velocity@1"]),
"character.state.velocity@1": N(
  ("The character's velocity, Y up.", "La velocidad del personaje, con Y para arriba."),
  [("Reading how fast it falls, or aiming something where it is going.", "Leer qué tan rápido cae, o apuntar algo hacia donde va.")],
  related=["character.state.speed@1"]),
# ---------------------------------------------------------------- events
"character.event.on-jump@1": N(
  ("Fires on a character's own Events when it jumps.", "Se dispara en los Events del propio personaje cuando salta."),
  [("Jump sounds and dust; counting jumps for an achievement.", "Sonidos y polvo de salto; contar saltos para un logro.")],
  tips=[("> Args: `air` is true for an air jump, so a double jump can sound different.", "> Args: `air` es true en un salto aéreo, así el doble salto puede sonar distinto.")],
  related=["character.event.on-land@1", "topic:jumps-and-landings"]),
"character.event.on-land@1": N(
  ("Fires on a character's own Events when it lands, with the height it fell.", "Se dispara en los Events del propio personaje cuando aterriza, con la altura de la caída."),
  [("Landing sounds and dust; fall damage from high falls.", "Sonidos y polvo al aterrizar; daño por caídas altas.")],
  tips=[("> *Fell at least* filters small hops: 4 only fires after falls of 4 meters or more. Args: `height`, `speed`.", "> *Fell at least* filtra los saltitos: con 4 solo se dispara después de caer 4 metros o más. Args: `height`, `speed`.")],
  related=["character.event.on-jump@1", "character.state.is-grounded@1", "topic:jumps-and-landings"],
  examples=[ex(("Hard landing", "Aterrizaje fuerte"), ("On the player: a thud after high falls.", "En el jugador: un golpe después de caídas altas."),
     ev(("Thud", "Golpe"), [n("character.event.on-land@1", height=4)], [sound()]))]),
"character.event.on-leave-ground@1": N(
  ("Fires on a character's own Events when it leaves the ground, jumping or not.", "Se dispara en los Events del propio personaje cuando deja el piso, saltando o no."),
  [("Starting a fall timer; switching to an in-air pose.", "Empezar un temporizador de caída; pasar a una pose de aire.")],
  tips=[("> Args: `jumped` is false when it walked off a ledge.", "> Args: `jumped` es false cuando se salió de un borde caminando.")],
  related=["character.event.on-land@1"]),
"character.event.on-step@1": N(
  ("Fires on a character's own Events at each footstep on the ground.", "Se dispara en los Events del propio personaje en cada paso sobre el piso."),
  [("Footstep sounds, dust puffs, noise for guards (Behavior's Make a noise).", "Sonidos de pasos, polvo, ruido para los guardias (Make a noise de Behavior).")],
  tips=[("> Steps come every *Step Length* meters (the Motion slot's Body section, 1.6 by default), so running steps come faster. Args: `foot` (left or right), `speed`.", "> Los pasos llegan cada *Step Length* metros (sección Body del slot Motion, 1,6 de fábrica), así que corriendo llegan más seguido. Args: `foot` (left o right), `speed`.")],
  related=["character.event.on-jump@1", "topic:jumps-and-landings"],
  examples=[ex(("Footsteps", "Pasos"), ("On the player, with an Audio Source.", "En el jugador, con un Audio Source."),
     ev(("Step", "Paso"), [n("character.event.on-step@1")], [sound()]))]),
"character.event.on-action-start@1": N(
  ("Fires on a character's own Events when it starts an action of its Action Sets.", "Se dispara en los Events del propio personaje cuando empieza una acción de sus Action Sets."),
  [("Sounds, dust and particles of a dodge or a roll; spending stamina.", "Sonidos, polvo y partículas de una esquiva o una rodada; gastar energía.")],
  tips=[("> The action's own Animation plays by itself; use this for everything else. Args: `action`.", "> La Animation de la acción se reproduce sola; usá esto para todo lo demás. Args: `action`.")],
  related=["character.event.on-action-end@1", "character.action.do@1"]),
"character.event.on-action-end@1": N(
  ("Fires on a character's own Events when an action ends.", "Se dispara en los Events del propio personaje cuando termina una acción."),
  [("Giving control back after a gesture; a cooldown icon.", "Devolver el control después de un gesto; un icono de enfriamiento.")],
  tips=[("> Args: `action`, `completed` (false when it was stopped or interrupted).", "> Args: `action`, `completed` (false cuando se cortó o se interrumpió).")],
  related=["character.event.on-action-start@1", "character.action.stop@1"]),
"character.event.on-action-moment@1": N(
  ("Fires on a character's own Events at a named moment of a timed action.", "Se dispara en los Events del propio personaje en un momento con nombre de una acción con duración."),
  [("The lid opens when the hands reach it; the item is taken when the hand gets to the ground; a footstep in a roll.", "La tapa se abre cuando llegan las manos; el objeto se agarra cuando la mano llega al piso; un paso en una rodada.")],
  tips=[("> Add moments to a Gesture (name and seconds). Args: `action`, `moment`.", "> Los momentos se agregan en un Gesture (nombre y segundos). Args: `action`, `moment`.")],
  related=["character.action.do@1", "character.event.on-action-start@1"]),
}

def topic(id_, title, icon, order, summary, body, related): return T(id_, title, icon, order, summary, body, related=related)

CHARACTER_TOPICS = [
topic("character-movement", ("Characters that move", "Personajes que se mueven"), "person-standing", 46,
  ("Add a Strand Character and the player can walk, run, jump and crouch. Instructions do the rest.", "Agregá un Strand Character y el jugador puede caminar, correr, saltar y agacharse. Las Instructions hacen el resto."),
  [("## The Strand Character", "## El Strand Character"),
   ("Use **GameObject > Strand > Character > Player**, or add **Strand Character** to a GameObject (it adds a Character Controller). With *Is Player* on, WASD or the left stick walk relative to the camera, Shift runs, Space jumps and C crouches.",
    "Usá **GameObject > Strand > Character > Player**, o agregá **Strand Character** a un GameObject (agrega un Character Controller). Con *Is Player* prendido, WASD o el stick izquierdo caminan respecto de la cámara, Shift corre, Espacio salta y C agacha."),
   ("## Slots", "## Slots"),
   ("Everything is set up in the Inspector, in five slots where you pick a type from a list. *Player*: how the player's input moves it (directional, tank, point & click, follow the pointer). *Motion*: speeds, jumps, gravity and body size; each number can be a constant or read a Strand variable. *Driver*: what moves it (Character Controller, or NavMesh Agent to walk around walls). *Rotation*: where it faces (where it moves, the camera, a target, the pointer). *Animation*: the Animator parameters it writes. Below them, *IK* (look at, feet on the ground), *Footsteps* and *Ragdoll*.",
    "Todo se arma en el Inspector, en cinco slots donde elegís un tipo de una lista. *Player*: cómo lo mueve el input del jugador (direccional, tanque, point & click, seguir el puntero). *Motion*: velocidades, saltos, gravedad y tamaño del cuerpo; cada número puede ser fijo o leer una variable de Strand. *Driver*: qué lo mueve (Character Controller, o NavMesh Agent para rodear paredes). *Rotation*: hacia dónde mira (hacia donde se mueve, la cámara, un objetivo, el puntero). *Animation*: los parámetros del Animator que escribe. Debajo, *IK* (mirar a algo, pies en el piso), *Footsteps* y *Ragdoll*."),
   ("## A camera that follows", "## Una cámara que sigue"),
   ("Add **Strand Follow Camera** to the camera. It follows the player from behind, orbits with the right mouse button or the right stick, and moves in when a wall is in the way.",
    "Agregá **Strand Follow Camera** a la cámara. Sigue al jugador desde atrás, gira con el botón derecho del mouse o el stick derecho, y se acerca cuando una pared se interpone."),
   ("## Instructions", "## Instructions"),
   ("[[character.action.jump@1|Jump]], [[character.action.dash@1|Dash]], [[character.action.launch@1|Launch]], [[character.action.push@1|Push]], [[character.action.teleport@1|Teleport]] and [[character.action.walk-to@1|Walk to]] move it from any Event; [[character.settings.speeds@1|Set speeds]], [[character.settings.jump@1|Set jump]] and [[character.settings.gravity@1|Set gravity]] change how it moves. [[character.control.set-player@1|Set player control]] hands it to cutscenes and back, and [[character.action.ragdoll@1|Start ragdoll]] knocks it out.",
    "[[character.action.jump@1|Jump]], [[character.action.dash@1|Dash]], [[character.action.launch@1|Launch]], [[character.action.push@1|Push]], [[character.action.teleport@1|Teleport]] y [[character.action.walk-to@1|Walk to]] lo mueven desde cualquier Event; [[character.settings.speeds@1|Set speeds]], [[character.settings.jump@1|Set jump]] y [[character.settings.gravity@1|Set gravity]] cambian cómo se mueve. [[character.control.set-player@1|Set player control]] se lo pasa a las cinemáticas y lo devuelve, y [[character.action.ragdoll@1|Start ragdoll]] lo noquea."),
   ("> It rides moving platforms by itself: anything it stands on carries it.", "> Se sube solo a plataformas móviles: lo que pisa lo lleva."),
   ("## Actions", "## Acciones"),
   ("The *Actions* section adds what the character can do besides walking: Dodge, Roll, Slide, Gesture (an animation with named moments), Stance (crouch or prone as a toggle) and Walk Toggle. Each has an id, an input and an animation. Put them in **Action Sets** (Assets > Create > Strand > Character Action Set) to share them; *Idle Gestures* plays gestures after standing still. [[character.action.do@1|Do action]] starts one from any Event, and [[character.event.on-action-moment@1|When an action reaches a moment]] syncs things to the animation.",
    "La sección *Actions* suma lo que el personaje puede hacer además de caminar: Dodge, Roll, Slide, Gesture (una animación con momentos con nombre), Stance (agacharse o cuerpo a tierra como interruptor) y Walk Toggle. Cada una tiene un id, un input y una animación. Ponelas en **Action Sets** (Assets > Create > Strand > Character Action Set) para compartirlas; *Idle Gestures* hace gestos después de estar quieto. [[character.action.do@1|Do action]] las inicia desde cualquier Event, y [[character.event.on-action-moment@1|When an action reaches a moment]] sincroniza cosas con la animación.")],
  ["character.action.jump@1", "character.action.walk-to@1", "character.action.do@1", "character.control.set-player@1"]),
topic("jumps-and-landings", ("Jumps, landings and steps", "Saltos, aterrizajes y pasos"), "arrow-big-up", 47,
  ("Jumps forgive late and early presses; the character's own Events hear its jumps, landings and steps.", "Los saltos perdonan los botones tarde y temprano; los Events del propio personaje escuchan sus saltos, aterrizajes y pasos."),
  [("## Jumps that feel good", "## Saltos que se sienten bien"),
   ("Holding jump goes to the full *Jump Height*; a tap goes about half. *Coyote Time* still lets the player jump just after walking off a ledge, and *Jump Buffer* remembers a press just before landing. *Air Jumps* 1 is a double jump.",
    "Mantener el salto llega a la *Jump Height* completa; un toque llega a la mitad. *Coyote Time* deja saltar justo después de salirse de un borde, y *Jump Buffer* recuerda un botón apretado justo antes de aterrizar. *Air Jumps* 1 es doble salto."),
   ("## Feedback", "## Respuesta"),
   ("Put Events on the character with [[character.event.on-jump@1|When it jumps]], [[character.event.on-land@1|When it lands]] and [[character.event.on-step@1|When it takes a step]] for sounds, dust and fall damage.",
    "Poné Events en el personaje con [[character.event.on-jump@1|When it jumps]], [[character.event.on-land@1|When it lands]] y [[character.event.on-step@1|When it takes a step]] para sonidos, polvo y daño por caída."),
   ("> These Triggers only fire on the character's own Events, so each character can sound different.", "> Estos Triggers solo se disparan en los Events del propio personaje, así cada personaje puede sonar distinto.")],
  ["character.event.on-land@1", "character.settings.jump@1"]),
]
