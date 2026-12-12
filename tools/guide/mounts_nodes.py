"""Guide pages of the official Mounts module (written to modules/mounts/unity)."""
from common import *
from core_nodes import N
from core_topics import T

MOUNTS_NODES = {
"mounts.rider.get-on@1": N(
  ("A character gets on a mount from the nearest free side, along the way its animation takes; its body is the mount's until it gets off.", "Un personaje se sube a una montura por el lado libre más cercano, siguiendo el camino de su animación; su cuerpo es de la montura hasta que se baje."),
  [("A cutscene that puts the hero on a horse.", "Una cinemática que sube al héroe a un caballo."),
   ("A companion that mounts up when the player does.", "Un compañero que monta cuando monta el jugador.")],
  tips=[("> Leave *mount* empty for the nearest free mount within its *Reach*. Finishes as not done when no free mount is there, it is moving, no side has room, or the character is busy (riding, in the air, held by another module).", "> Dejá *mount* vacío para la montura libre más cercana dentro de su *Reach*. Termina como no cumplido si no hay una libre, se está moviendo, no hay lugar de ningún lado o el personaje está ocupado (montando, en el aire, tomado por otro módulo).")],
  related=["mounts.rider.get-off@1", "mounts.event.on-mount@1", "topic:mounts"],
  examples=[ex(("Ride on arrival", "Montar al llegar"), ("On the player: when it reaches the stable, it gets on the horse there.", "En el jugador: cuando llega al establo, se sube al caballo de ahí."),
     ev(("Mount up", "Montar"), [n("core.event.on-command@1", command="mount-up")], [n("mounts.rider.get-on@1", mount={"object": "Horse"})]))]),
"mounts.rider.get-off@1": N(
  ("A rider asks to get off: the mount stops first, then it steps down on the side it got on from (another one when there is no room there).", "Un jinete pide bajarse: la montura frena primero y después se baja por el lado por el que subió (otro si ahí no hay lugar)."),
  [("Getting off at a quest giver.", "Bajarse al llegar a quien da una misión."),
   ("A trigger zone that does not allow riding.", "Una zona donde no se puede montar.")],
  tips=[("> Finishes as not done when it rides nothing. If no side has room, *When it cannot get off* fires on the rider.", "> Termina como no cumplido si no monta nada. Si no hay lugar de ningún lado, se dispara *When it cannot get off* en el jinete.")],
  related=["mounts.rider.get-on@1", "mounts.event.on-dismount@1", "mounts.event.on-blocked@1"]),
"mounts.rider.call@1": N(
  ("A whistle: the mount neighs, then comes at a canter (a gallop from far away) and stops beside the character.", "Un silbido: la montura relincha, viene al galope corto (al galope si está lejos) y frena al lado del personaje."),
  [("Calling the horse from a menu.", "Llamar al caballo desde un menú."),
   ("A horse that comes when the hero leaves a building.", "Un caballo que viene cuando el héroe sale de un edificio.")],
  tips=[("> Leave *mount* empty for the nearest free mount within the rider's whistle range. It gives up when it makes no way for a while (something is in the way) or takes too long: watch *When a call changes*.", "> Dejá *mount* vacío para la montura libre más cercana dentro del alcance del silbido del jinete. Se rinde si no avanza un rato (algo en el camino) o tarda demasiado: mirá *When a call changes*.")],
  related=["mounts.event.on-call@1", "mounts.mount.is@1"]),
"mounts.rider.is@1": N(
  ("True while a character is on foot, getting on a mount, riding it or getting off.", "Verdadera mientras un personaje está a pie, subiéndose a una montura, montando o bajándose."),
  [("Hiding the weapon wheel while riding.", "Ocultar la rueda de armas mientras monta."),
   ("Not letting a door open for a rider.", "Que una puerta no se abra para un jinete.")],
  related=["mounts.rider.get-on@1", "mounts.mount.is@1"]),
"mounts.mount.jump@1": N(
  ("The mount jumps on its next step, ridden or not, if it is on the ground and rested from its last jump.", "La montura salta en su próximo paso, montada o no, si está en el suelo y descansó del último salto."),
  [("A scripted jump over a fallen tree.", "Un salto guionado sobre un árbol caído.")],
  tips=[("> Riders jump with their own jump button. The arc follows *Jump height* and *Gravity*, and its clip takes off and lands with the body.", "> Los jinetes saltan con su propio botón de salto. El arco sigue *Jump height* y *Gravity*, y su clip despega y aterriza con el cuerpo.")],
  related=["mounts.event.on-jump@1", "mounts.event.on-land@1"]),
"mounts.mount.gesture@1": N(
  ("A neigh or a shake of the head, if the mount is standing with nothing else to show.", "Un relincho o una sacudida de cabeza, si la montura está parada sin otra cosa que mostrar."),
  [("A horse that neighs when the player comes close.", "Un caballo que relincha cuando el jugador se acerca.")],
  tips=[("> Finishes as not done when it cannot now (moving, in the air, jumping).", "> Termina como no cumplido si ahora no puede (moviéndose, en el aire, saltando).")],
  related=["mounts.rider.call@1"]),
"mounts.mount.rest@1": N(
  ("Gives a mount all its breath back: it can gallop again at once.", "Le devuelve todo el aliento a una montura: puede galopar de nuevo enseguida."),
  [("A water trough that refreshes the horse.", "Un bebedero que refresca al caballo."),
   ("A stamina potion for the mount.", "Una poción de aguante para la montura.")],
  related=["mounts.mount.breath@1", "mounts.event.on-breath@1"]),
"mounts.mount.throw-off@1": N(
  ("Ends a ride at once: the rider is let go where it is, whatever it was doing, and falls limp when it has a ragdoll.", "Termina la monta de golpe: el jinete queda donde está, haga lo que haga, y cae flojo si tiene ragdoll."),
  [("A horse that bucks when hit.", "Un caballo que corcovea cuando lo golpean."),
   ("Knocked off by a low branch.", "Tirado por una rama baja.")],
  tips=[("> *When riding ends* fires with how = thrown. Finishes as not done when nobody rides it.", "> *When riding ends* se dispara con how = thrown. Termina como no cumplido si nadie la monta.")],
  related=["mounts.event.on-dismount@1", "ragdoll.action.fall@1"]),
"mounts.mount.is@1": N(
  ("True while a mount is free, ridden, coming to a call, in the air, galloping on its breath or out of breath.", "Verdadera mientras una montura está libre, montada, viniendo a un llamado, en el aire, galopando con su aliento o sin aliento."),
  [("A dust trail only while it gallops.", "Una estela de polvo solo mientras galopa."),
   ("A prompt that says the horse is tired.", "Un aviso de que el caballo está cansado.")],
  tips=[("> Out of breath it will not gallop until it gets *Recover to* back.", "> Sin aliento no galopa hasta recuperar *Recover to*.")],
  related=["mounts.mount.breath@1", "mounts.rider.is@1"]),
"mounts.mount.speed@1": N(
  ("How fast a mount goes along its heading, in m/s (negative backing up).", "Qué tan rápido va una montura hacia adelante, en m/s (negativo yendo marcha atrás)."),
  [("A speedometer for a race.", "Un velocímetro para una carrera."),
   ("Wind sound that grows with speed.", "Un sonido de viento que crece con la velocidad.")],
  related=["mounts.mount.gait@1"]),
"mounts.mount.gait@1": N(
  ("A mount's gait: idle, walk, trot, canter or gallop. It comes from its speed, with a little slack at each border.", "El andar de una montura: idle, walk, trot, canter o gallop. Sale de su velocidad, con un margen en cada borde."),
  [("Music that changes with the gait.", "Música que cambia con el andar.")],
  related=["mounts.event.on-gait@1", "mounts.mount.speed@1"]),
"mounts.mount.breath@1": N(
  ("How much breath a mount has for galloping, from 0 (none) to 1 (full).", "Cuánto aliento le queda a una montura para galopar, de 0 (nada) a 1 (lleno)."),
  [("A stamina bar for the horse on the HUD.", "Una barra de aguante del caballo en el HUD.")],
  related=["mounts.mount.rest@1", "mounts.event.on-breath@1"]),
"mounts.event.on-mount@1": N(
  ("Fires when a rider is seated on a mount, on the Events of both: Target is the other one.", "Se dispara cuando un jinete queda sentado en una montura, en los Events de los dos: Target es el otro."),
  [("Showing the riding HUD.", "Mostrar el HUD de montar."),
   ("Switching to a riding camera.", "Pasar a una cámara de montar.")],
  tips=[("> Args: `side` (left, right, back).", "> Args: `side` (left, right, back).")],
  related=["mounts.event.on-dismount@1", "mounts.rider.get-on@1"]),
"mounts.event.on-dismount@1": N(
  ("Fires when a rider is back on foot, on the Events of both the rider and the mount: Target is the other one.", "Se dispara cuando un jinete vuelve a estar a pie, en los Events del jinete y de la montura: Target es el otro."),
  [("Hiding the riding HUD.", "Ocultar el HUD de montar.")],
  tips=[("> Args: `how` (got-off, or thrown: the ride ended at once), `side`.", "> Args: `how` (got-off, o thrown: la monta terminó de golpe), `side`.")],
  related=["mounts.event.on-mount@1", "mounts.mount.throw-off@1"]),
"mounts.event.on-blocked@1": N(
  ("Fires on a rider's own Events when it asked to get off and there is no room on any side. Target is the mount.", "Se dispara en los Events del propio jinete cuando pidió bajarse y no hay lugar de ningún lado. Target es la montura."),
  [("A toast: no room to get off here.", "Un aviso: acá no hay lugar para bajarse.")],
  related=["mounts.rider.get-off@1"]),
"mounts.event.on-call@1": N(
  ("Fires on the Events of a called mount and of who called it (Target is the other one): when it starts coming, arrives, gives up or the call is cancelled.", "Se dispara en los Events de la montura llamada y de quien la llamó (Target es el otro): cuando empieza a venir, llega, se rinde o se cancela el llamado."),
  [("A toast: the horse is coming.", "Un aviso: el caballo está viniendo."),
   ("A marker on the map while it comes.", "Un marcador en el mapa mientras viene.")],
  tips=[("> Args: `state` (coming, arrived, gave-up, cancelled). Getting on a called mount cancels its call.", "> Args: `state` (coming, arrived, gave-up, cancelled). Subirse a una montura llamada cancela el llamado.")],
  related=["mounts.rider.call@1"]),
"mounts.event.on-gait@1": N(
  ("Fires on a mount's own Events when it changes gait. Target is its rider, if any.", "Se dispara en los Events de la propia montura cuando cambia de andar. Target es su jinete, si tiene."),
  [("A snort when it breaks into a gallop.", "Un resoplido cuando arranca a galopar."),
   ("Camera shake that grows with the gait.", "Sacudida de cámara que crece con el andar.")],
  tips=[("> Args: `gait`, `from`.", "> Args: `gait`, `from`.")],
  related=["mounts.mount.gait@1"]),
"mounts.event.on-jump@1": N(
  ("Fires on a mount's own Events when it leaves the ground in a jump. Target is its rider, if any.", "Se dispara en los Events de la propia montura cuando despega en un salto. Target es su jinete, si tiene."),
  [("A jump sound.", "Un sonido de salto.")],
  related=["mounts.event.on-land@1", "mounts.mount.jump@1"]),
"mounts.event.on-land@1": N(
  ("Fires on a mount's own Events when it lands from a jump or a fall. Target is its rider, if any.", "Se dispara en los Events de la propia montura cuando aterriza de un salto o una caída. Target es su jinete, si tiene."),
  [("Dust on landing.", "Polvo al aterrizar."),
   ("Throwing the rider off after a long fall.", "Tirar al jinete después de una caída larga.")],
  tips=[("> Args: `impact` (how fast it came down, m/s).", "> Args: `impact` (qué tan rápido bajó, m/s).")],
  related=["mounts.event.on-jump@1", "mounts.mount.throw-off@1"]),
"mounts.event.on-breath@1": N(
  ("Fires on a mount's own Events when galloping leaves it out of breath, or when it got enough back to gallop again. Target is its rider, if any.", "Se dispara en los Events de la propia montura cuando galopar la deja sin aliento, o cuando recuperó lo suficiente para galopar de nuevo. Target es su jinete, si tiene."),
  [("A toast: the horse is out of breath.", "Un aviso: el caballo se quedó sin aliento.")],
  tips=[("> Args: `event` (exhausted, recovered).", "> Args: `event` (exhausted, recovered).")],
  related=["mounts.mount.breath@1", "mounts.mount.rest@1"]),
}

MOUNTS_TOPICS = [
T("mounts", ("Mounts", "Monturas"), "carrot", 55,
  ("Strand Mounts lets characters ride horses (or wolves, or lizards): gaits by speed, breath for galloping, jumps, getting on and off along the animation, and whistles.", "Strand Mounts deja que los personajes monten caballos (o lobos, o lagartos): andares por velocidad, aliento para galopar, saltos, subir y bajar siguiendo la animación, y silbidos."),
  [("## Setting it up", "## Prepararlo"),
   ("**GameObject > Strand > Mounts > Mount** makes a stand-in mount with a saddle, stirrups and reins: swap its body for your model with an Animator and set *Gaits* to the speeds your walk, trot, canter and gallop clips move at. Then **GameObject > Strand > Character > Add Rider** on the player's Strand Character.",
    "**GameObject > Strand > Mounts > Mount** arma una montura de prueba con montura, estribos y riendas: cambiá su cuerpo por tu modelo con un Animator y poné en *Gaits* las velocidades a las que se mueven tus clips de paso, trote, galope corto y galope. Después **GameObject > Strand > Character > Add Rider** en el Strand Character del jugador."),
   ("## Animations", "## Animaciones"),
   ("The mount's Animator has one state per pose (MT_Move, MT_Jump, MT_JumpSlow, MT_Fall, MT_Land, MT_Neigh, MT_Shake, MT_Graze) and four floats (MT_Speed, MT_Turn, MT_Rate, MT_JumpTime); no transitions are needed. The rider's has the same under RD_, plus RD_Mount_Left/Right/Back, RD_Dismount_… and a bool RD_Riding. Press **Measure** on the Strand Rider: it plays the getting on and off clips and writes down the way the body takes, so the body goes where the legs go.",
    "El Animator de la montura tiene un estado por pose (MT_Move, MT_Jump, MT_JumpSlow, MT_Fall, MT_Land, MT_Neigh, MT_Shake, MT_Graze) y cuatro floats (MT_Speed, MT_Turn, MT_Rate, MT_JumpTime); no hacen falta transiciones. El del jinete tiene lo mismo con RD_, más RD_Mount_Left/Right/Back, RD_Dismount_… y un bool RD_Riding. Apretá **Measure** en el Strand Rider: reproduce los clips de subir y bajar y anota el camino del cuerpo, así el cuerpo va adonde van las piernas."),
   ("## Riding", "## Montar"),
   ("E gets on the nearest free mount and off again (it stops first). The stick drives it, sprint gallops while it has breath, jump jumps and crouch keeps it to a walk. U whistles for the nearest free mount.",
    "E se sube a la montura libre más cercana y se baja (frena primero). El stick la maneja, sprint galopa mientras tenga aliento, saltar salta y agacharse la mantiene al paso. U silba a la montura libre más cercana.")],
  related=["mounts.rider.get-on@1", "mounts.rider.call@1", "mounts.mount.is@1"]),
]
