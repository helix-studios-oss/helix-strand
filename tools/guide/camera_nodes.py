"""Guide pages of the official Camera module (written to modules/camera/unity)."""
from common import *
from core_nodes import N
from core_topics import T

def shot(name): return {"object": name}

CAMERA_NODES = {
"camera.shot.change@1": N(
  ("Shows a shot: the camera blends to it and remembers the shot it leaves.", "Muestra una toma: la cámara pasa a ella y recuerda la toma que deja."),
  [("Cutscenes: change to a wide shot of the door that just opened, then revert.", "Cinemáticas: pasar a un plano general de la puerta que se abrió, y después volver."),
   ("Aiming: change to an over-the-shoulder shot while the right mouse button is held.", "Apuntar: pasar a una toma sobre el hombro mientras se mantiene el botón derecho."),
   ("Lock-on, dialogue close-ups, a security camera the player switches to.", "Fijar objetivo, primeros planos en un diálogo, una cámara de seguridad a la que cambia el jugador.")],
  [("Changing shots just because the player walks into a room: a **Strand Camera Zone** does it with no Events.", "Cambiar de toma solo porque el jugador entra a una sala: una **Strand Camera Zone** lo hace sin Events.")],
  tips=[("> *Blend*: Usual takes the shot's own blend in, a blend override of the Main Camera, or its default. Cut changes at once.", "> *Blend*: Usual toma la mezcla propia de la toma, un override de la Main Camera o su mezcla por defecto. Cut cambia al instante."),
        ("> The camera remembers up to 32 shots, so [[camera.shot.revert@1|Revert to previous shot]] can go back one by one.", "> La cámara recuerda hasta 32 tomas, así [[camera.shot.revert@1|Revert to previous shot]] puede volver de a una.")],
  related=["camera.shot.revert@1", "camera.event.on-shot-change@1", "topic:camera-shots", "demo:camera-tour"],
  examples=[ex(("Show the gate when it opens", "Mostrar el portón cuando se abre"), ("On the lever. Gate Shot is a Fixed Position Shot Camera that looks at the gate.", "En la palanca. Gate Shot es una Shot Camera Fixed Position que mira al portón."),
     ev(("Gate cutscene", "Cinemática del portón"), [n("core.event.on-command@1", command="open-gate")],
        [n("camera.shot.change@1", shot=shot("Gate Shot"), blend="ease-in-out", duration=1), wait(2.5),
         n("camera.shot.revert@1")]))]),
"camera.shot.revert@1": N(
  ("Goes back to the shot shown before the current one.", "Vuelve a la toma que se mostraba antes de la actual."),
  [("Ending a cutscene, letting go of the aim button, leaving a lock-on: the camera goes back to whatever it showed before.", "Terminar una cinemática, soltar el botón de apuntar, salir de un lock-on: la cámara vuelve a lo que mostraba antes.")],
  tips=[("> *Blend* sets how the camera goes back. Finishes as not done when there is no shot to go back to.", "> *Blend* define cómo vuelve la cámara. Termina como no cumplido si no hay toma a la que volver.")],
  related=["camera.shot.change@1", "topic:camera-shots"],
  examples=[ex(("Aim while the right button is held", "Apuntar mientras se mantiene el botón derecho"), ("On the player. Aim Shot is a Third Person Shot Camera with Side 0.7 and Distance 2.", "En el jugador. Aim Shot es una Shot Camera Third Person con Side 0.7 y Distance 2."),
     ev(("Aim", "Apuntar"), [n("input.button.on-press@1", binding="<Mouse>/rightButton")],
        [n("camera.shot.change@1", shot=shot("Aim Shot"), blend="ease-out", duration=0.2),
         while_([n("input.button.is-held@1", binding="<Mouse>/rightButton")], [frames()]),
         n("camera.shot.revert@1", blend="ease-in-out", duration=0.3)]))]),
"camera.shot.set-follow@1": N(
  ("Changes what a shot follows.", "Cambia lo que sigue una toma."),
  [("Following the car the player gets into, a thrown grenade for a moment, a new player after a respawn.", "Seguir el auto al que se sube el jugador, una granada lanzada por un momento, el nuevo jugador después de reaparecer.")],
  tips=[("> In the Inspector, a target set to *Player* finds the character the player controls (or the GameObject tagged Player).", "> En el Inspector, un objetivo en *Player* encuentra al personaje que controla el jugador (o al GameObject con tag Player).")],
  related=["camera.shot.set-look-at@1"]),
"camera.shot.set-look-at@1": N(
  ("Changes what a shot aims at, or keeps in view. Group shots add it to what they frame.", "Cambia a qué apunta una toma, o qué mantiene a la vista. Las tomas Group lo suman a lo que encuadran."),
  [("Lock-on: put the nearest enemy in a Lock-on shot and show it.", "Lock-on: poné al enemigo más cercano en una toma Lock-on y mostrala."),
   ("A Fixed Position or Follow Track shot that looks at whoever is talking.", "Una toma Fixed Position o Follow Track que mira a quien habla.")],
  related=["camera.shot.clear-look-at@1", "topic:camera-shots"],
  examples=[ex(("Lock on to an enemy", "Fijar a un enemigo"), ("On the player. Lock Shot is a Lock On Shot Camera; the enemy runs Lock on with itself as Target.", "En el jugador. Lock Shot es una Shot Camera Lock On; el enemigo corre Lock on con él mismo como Target."),
     ev(("Lock on", "Fijar"), [n("core.event.on-command@1", command="lock")],
        [n("camera.shot.set-look-at@1", shot=shot("Lock Shot"), target=TARGET), n("camera.shot.change@1", shot=shot("Lock Shot"))]))]),
"camera.shot.clear-look-at@1": N(
  ("Clears what a shot looks at.", "Borra a qué mira una toma."),
  [("Breaking a lock-on when the enemy dies: the Lock-on shot goes back behind the player.", "Cortar el lock-on cuando muere el enemigo: la toma Lock-on vuelve detrás del jugador.")],
  related=["camera.shot.set-look-at@1"]),
"camera.shot.orbit@1": N(
  ("Turns a Third Person, First Person or Anchor Peek shot to an angle, or by an angle.", "Gira una toma Third Person, First Person o Anchor Peek a un ángulo, o en un ángulo."),
  [("Recentering behind the player on a button; looking at something when a cutscene ends.", "Recentrar detrás del jugador con un botón; mirar algo cuando termina una cinemática.")],
  tips=[("> Yaw 0 looks along world +Z (blue axis); 90 along +X. Pitch is degrees below the horizon. On an Anchor Peek shot both are the peek away from its facing.", "> Yaw 0 mira a lo largo de +Z del mundo (eje azul); 90 a lo largo de +X. Pitch son grados debajo del horizonte. En una toma Anchor Peek los dos son cuánto se asoma desde su frente.")],
  related=["camera.shot.switch-shoulder@1"]),
"camera.shot.switch-shoulder@1": N(
  ("Puts an over-the-shoulder shot on the other shoulder.", "Pasa una toma sobre el hombro al otro hombro."),
  [("A button that swaps shoulders to look around a corner.", "Un botón que cambia de hombro para mirar detrás de una esquina.")],
  tips=[("> It changes the sign of the shot's *Side*. With Side 0 it does nothing.", "> Cambia el signo del *Side* de la toma. Con Side 0 no hace nada.")],
  related=["camera.shot.orbit@1", "topic:camera-shots"]),
"camera.shot.zoom@1": N(
  ("Changes a shot's field of view, at once or over time.", "Cambia el campo de visión de una toma, al instante o de a poco."),
  [("A sniper scope, a slow dramatic push-in, a wider view while running.", "Una mira telescópica, un acercamiento dramático lento, una vista más amplia al correr.")],
  [("A quick punch on a hit: [[camera.effect.kick@1|Kick camera]] with a field of view goes back by itself.", "Un golpe rápido al recibir daño: [[camera.effect.kick@1|Kick camera]] con campo de visión vuelve solo.")],
  tips=[("> Smaller numbers zoom in. The new value stays until another Change field of view.", "> Números más chicos acercan. El nuevo valor queda hasta otro Change field of view.")],
  related=["camera.shot.fov@1", "camera.shot.set-zoom-level@1", "camera.effect.kick@1"]),
"camera.shot.set-zoom-level@1": N(
  ("Moves a Third Person or Lock On camera in or out, between its closest distance (0) and its distance (1).", "Acerca o aleja una cámara Third Person o Lock On, entre su distancia mínima (0) y su distancia (1)."),
  [("A button that pulls the camera in for a tight corridor; resetting the zoom after a cutscene.", "Un botón que acerca la cámara en un pasillo angosto; reiniciar el zoom después de una cinemática.")],
  tips=[("> The player's scroll wheel moves the same level, when the shot's Zoom section allows it. The camera eases there over the shot's zoom smooth time.", "> La rueda del mouse del jugador mueve el mismo nivel, si la sección Zoom de la toma lo permite. La cámara llega suave según el tiempo de suavizado del zoom.")],
  related=["camera.shot.zoom@1", "topic:camera-shots"]),
"camera.effect.shake@1": N(
  ("Shakes the camera; shakes add up and fade out by themselves.", "Sacude la cámara; las sacudidas se suman y se apagan solas."),
  [("Explosions, heavy landings, an earthquake, taking damage.", "Explosiones, caídas fuertes, un terremoto, recibir daño.")],
  tips=[("> Presets: Light, Hit, Explosion, Rumble (long and slow). Custom uses Trauma (0 to 1), Amplitude (meters), Angle (degrees), Frequency and Decay (trauma lost per second).", "> Presets: Light, Hit, Explosion, Rumble (larga y lenta). Custom usa Trauma (0 a 1), Amplitude (metros), Angle (grados), Frequency y Decay (trauma que pierde por segundo)."),
        ("> The shake moves the real camera only; shots, blends and what the player aims at stay steady. The Main Camera's *Seed* makes the same shake every time.", "> La sacudida mueve solo la cámara real; las tomas, las mezclas y lo que apunta el jugador quedan quietos. El *Seed* de la Main Camera hace la misma sacudida siempre.")],
  related=["camera.effect.stop-shake@1", "camera.effect.kick@1", "topic:camera-effects"],
  examples=[ex(("Shake on a hard landing", "Sacudir al caer fuerte"), ("On a Strand Character.", "En un Strand Character."),
     ev(("Thud", "Golpe"), [n("character.event.on-land@1", height=3)], [n("camera.effect.shake@1", preset="hit")]))]),
"camera.effect.stop-shake@1": N(
  ("Ends any camera shake at once.", "Corta cualquier sacudida de la cámara al instante."),
  [("A cutscene or a menu that must start steady.", "Una cinemática o un menú que tiene que arrancar quieto.")],
  related=["camera.effect.shake@1"]),
"camera.effect.kick@1": N(
  ("A recoil: turns the camera up (and sideways), widens it, and eases back.", "Un retroceso: levanta la cámara (y la gira de costado), la abre y vuelve suave."),
  [("Gun recoil, a punch that connects, a jump pad.", "Retroceso de un arma, un golpe que conecta, una plataforma de salto.")],
  tips=[("> Kicks add up, so automatic fire climbs a little. *Recover* is how long it takes to settle.", "> Los kicks se suman, así que el fuego automático sube un poco. *Recover* es cuánto tarda en volver.")],
  related=["camera.effect.shake@1", "topic:camera-effects"],
  examples=[ex(("Recoil on every shot", "Retroceso en cada disparo"), ("On the player's gun (Shooter module).", "En el arma del jugador (módulo Shooter)."),
     ev(("Recoil", "Retroceso"), [n("shooter.event.on-fire@1")], [n("camera.effect.kick@1", pitch=1.5, fov=1.5, recover=0.2)]))]),
"camera.brain.set-default-blend@1": N(
  ("Changes how the camera blends to another shot when nothing else says.", "Cambia cómo pasa la cámara de una toma a otra cuando nada más lo dice."),
  [("Slower blends in a calm area, cuts during a fast fight.", "Mezclas más lentas en una zona tranquila, cortes durante una pelea rápida.")],
  related=["camera.shot.change@1"]),
"camera.shot.is-current@1": N(
  ("True while the camera shows a shot, or blends to it.", "Verdadera mientras la cámara muestra una toma, o va hacia ella."),
  [("Hiding the HUD while the cutscene shot is on screen.", "Ocultar el HUD mientras la toma de la cinemática está en pantalla."),
   ("A button that toggles a shot: revert when it is shown, change to it when it is not.", "Un botón que alterna una toma: volver si se está mostrando, pasar a ella si no.")],
  related=["camera.shot.change@1", "camera.brain.current@1"]),
"camera.brain.is-blending@1": N(
  ("True while the camera blends from one shot to another.", "Verdadera mientras la cámara pasa de una toma a otra."),
  [("Ignoring input during a blend.", "Ignorar el input durante una mezcla.")],
  related=["camera.event.on-blend-end@1"]),
"camera.brain.current@1": N(
  ("The name of the shot the camera shows; empty when there is none.", "El nombre de la toma que muestra la cámara; vacío si no hay ninguna."),
  [("Showing the camera's name on a debug label; saving which camera was active.", "Mostrar el nombre de la cámara en una etiqueta de depuración; guardar qué cámara estaba activa.")],
  related=["camera.shot.is-current@1"]),
"camera.shot.fov@1": N(
  ("A shot's field of view now, in degrees.", "El campo de visión actual de una toma, en grados."),
  [("Slowing the look speed while zoomed in.", "Bajar la velocidad de la mirada con el zoom puesto.")],
  related=["camera.shot.zoom@1"]),
"camera.event.on-shot-change@1": N(
  ("Fires on the camera's Events when it changes shot. Target is the new shot.", "Se dispara en los Events de la cámara cuando cambia de toma. Target es la toma nueva."),
  [("Letterbox bars for cutscene shots, a sound on each cut, telling the player which room camera is on.", "Barras de cine en las tomas de cinemática, un sonido en cada corte, avisar qué cámara de sala está activa.")],
  tips=[("> Put the Event on the object with the Strand Main Camera. Args: `from` and `to`, the shots' names.", "> Poné el Event en el objeto con la Strand Main Camera. Args: `from` y `to`, los nombres de las tomas.")],
  related=["camera.event.on-blend-end@1", "camera.shot.change@1"]),
"camera.event.on-blend-end@1": N(
  ("Fires on the camera's Events when a blend finishes. Target is the shot.", "Se dispara en los Events de la cámara cuando termina una mezcla. Target es la toma."),
  [("Starting a dialogue once the camera has arrived at the speakers.", "Arrancar un diálogo cuando la cámara llegó a los que hablan.")],
  related=["camera.event.on-shot-change@1", "camera.brain.is-blending@1"]),
"camera.event.on-activate@1": N(
  ("Fires on a shot's own Events when the camera changes to it (the main shot too, when the scene starts).", "Se dispara en los Events de la propia toma cuando la cámara pasa a ella (también la toma principal, cuando arranca la escena)."),
  [("Turning on a light, a sound or letterbox bars that belong to that camera.", "Prender una luz, un sonido o barras de cine que pertenecen a esa cámara.")],
  related=["camera.event.on-deactivate@1", "camera.shot.change@1"]),
"camera.event.on-deactivate@1": N(
  ("Fires on a shot's own Events when the camera changes to another shot.", "Se dispara en los Events de la propia toma cuando la cámara pasa a otra toma."),
  [("Undoing what When this shot is shown started.", "Deshacer lo que arrancó When this shot is shown.")],
  related=["camera.event.on-activate@1"]),
"camera.event.on-animation-end@1": N(
  ("Fires on an Animation shot's own Events when it reaches the end of its path (never when it loops).", "Se dispara en los Events de una toma Animation cuando llega al final de su recorrido (nunca si se repite)."),
  [("Ending a cutscene: go back to the player's camera when the dolly arrives.", "Terminar una cinemática: volver a la cámara del jugador cuando el dolly llega.")],
  related=["camera.shot.revert@1", "topic:camera-shots", "demo:camera-tour"],
  examples=[ex(("Give the camera back after a fly-over", "Devolver la cámara después de un vuelo"), ("On Gate Dolly, an Animation Shot Camera whose children are the points of its path.", "En Gate Dolly, una Shot Camera Animation cuyos hijos son los puntos del recorrido."),
     ev(("Give the camera back", "Devolver la cámara"), [n("camera.event.on-animation-end@1")], [n("camera.shot.revert@1", blend="ease-in-out", duration=1)]))]),
}

CAMERA_TOPICS = [
T("camera-shots", ("Main Camera and Shot Cameras", "Main Camera y Shot Cameras"), "video", 49,
  ("Put a Strand Main Camera on the camera and Strand Shot Cameras in the scene, all set up in the Inspector; Events change shots and go back.", "Poné una Strand Main Camera en la cámara y Strand Shot Cameras en la escena, todo configurado en el Inspector; los Events cambian de toma y vuelven."),
  [("## The Main Camera", "## La Main Camera"),
   ("Add **Strand Main Camera** to the Camera (or use *GameObject > Strand > Camera > Main Camera*). It shows the main shot when the scene starts, blends to the shots Events change to, and adds shake and kick. Its Inspector has three sections: *Transition* (the default blend and blend overrides from one shot to another), *Clipping* (the layers shots avoid and *Hide Obstacles*) and *Shake* (the seed).",
    "Agregá **Strand Main Camera** a la Camera (o usá *GameObject > Strand > Camera > Main Camera*). Muestra la toma principal cuando arranca la escena, pasa a las tomas que cambian los Events y suma sacudida y kick. Su Inspector tiene tres secciones: *Transition* (la mezcla por defecto y overrides de una toma a otra), *Clipping* (las capas que esquivan las tomas y *Hide Obstacles*) y *Shake* (el seed)."),
   ("## Shot Cameras", "## Shot Cameras"),
   ("Use *GameObject > Strand > Camera* to create a ready-made shot, or add **Strand Shot Camera** to an empty GameObject and pick its **Shot Type** from the searchable list:\n- **Third Person**: orbits around the player; the mouse or a stick turns it and the scroll wheel zooms. A *Side* of 0.5 to 1 makes it over-the-shoulder.\n- **First Person**: at the player's eyes, with head bobbing, leaning and a handheld drift.\n- **Follow Target**: behind and above a target, turning with it.\n- **Fixed Position**: stays where the object is, looking along it or turning to a target.\n- **Lock On**: behind the player, keeping an enemy in view.\n- **Follow Track**: slides along its child objects to stay close to the player.\n- **Group**: frames several targets, backing off to fit them all.\n- **Anchor Peek**: stays at a point and lets the player peek around, springing back.\n- **Animation**: moves along its child objects over a duration, like a dolly in a cutscene.",
    "Usá *GameObject > Strand > Camera* para crear una toma lista, o agregá **Strand Shot Camera** a un GameObject vacío y elegí su **Shot Type** de la lista con buscador:\n- **Third Person**: orbita alrededor del jugador; el mouse o un stick la giran y la rueda hace zoom. Con *Side* de 0.5 a 1 es sobre el hombro.\n- **First Person**: en los ojos del jugador, con balanceo de cabeza, inclinación y un temblor de cámara en mano.\n- **Follow Target**: detrás y arriba de un objetivo, girando con él.\n- **Fixed Position**: queda donde está el objeto, mirando hacia adelante o girando hacia un objetivo.\n- **Lock On**: detrás del jugador, manteniendo a la vista a un enemigo.\n- **Follow Track**: se desliza por sus hijos para quedar cerca del jugador.\n- **Group**: encuadra varios objetivos y se aleja hasta que entran todos.\n- **Anchor Peek**: queda en un punto y deja que el jugador se asome, volviendo solo.\n- **Animation**: recorre sus hijos en un tiempo, como un dolly en una cinemática."),
   ("Each type is made of sections (Third Person, Look, Zoom, Align, Head Bobbing...). Numbers with a small button can be a constant or read a global or local variable every frame: bind *Sensitivity* to an options menu, or *Distance* to a variable your Events change. Targets are *Player*, *Self* or an object.",
    "Cada tipo está hecho de secciones (Third Person, Look, Zoom, Align, Head Bobbing...). Los números con un botoncito pueden ser una constante o leer una variable global o local en cada frame: atá *Sensitivity* a un menú de opciones, o *Distance* a una variable que cambian tus Events. Los objetivos son *Player*, *Self* o un objeto."),
   ("Mark one shot as *Main Shot*: the camera starts there (without one, the first shot is the main one). Change to others with [[camera.shot.change@1|Change shot]] and go back with [[camera.shot.revert@1|Revert to previous shot]], or with a **Strand Camera Zone**: a trigger volume that changes to its shot while the player is inside and goes back when they leave.",
    "Marcá una toma como *Main Shot*: la cámara arranca ahí (sin ninguna, la primera es la principal). Pasá a otras con [[camera.shot.change@1|Change shot]] y volvé con [[camera.shot.revert@1|Revert to previous shot]], o con una **Strand Camera Zone**: un volumen trigger que pasa a su toma mientras el jugador está adentro y vuelve cuando sale."),
   ("> Third Person, Follow Target and Lock On shots move in front of walls between the player and the camera, then ease back out (the *Clipping* section). A Strand Follow Camera from the Character module counts as a Third Person main shot, so older scenes keep working.",
    "> Las tomas Third Person, Follow Target y Lock On se ponen delante de las paredes que quedan entre el jugador y la cámara, y después vuelven suave (la sección *Clipping*). Una Strand Follow Camera del módulo Character cuenta como una toma Third Person principal, así las escenas viejas siguen andando.")],
  related=["camera.shot.change@1", "camera.shot.revert@1", "camera.event.on-shot-change@1", "topic:camera-effects", "demo:camera-tour"]),
T("camera-effects", ("Shake, kick and zoom", "Sacudida, kick y zoom"), "vibrate", 50,
  ("Make hits and explosions felt: shake the camera, kick it back, change its field of view.", "Hacé que se sientan los golpes y las explosiones: sacudí la cámara, dale un retroceso, cambiá su campo de visión."),
  [("[[camera.effect.shake@1|Shake camera]] adds *trauma*, which fades by itself; the camera moves by trauma squared, so small shakes stay subtle and big ones feel big. [[camera.effect.kick@1|Kick camera]] turns the camera up and widens it for an instant, like recoil. [[camera.shot.zoom@1|Change field of view]] changes a shot's field of view and keeps it; [[camera.shot.set-zoom-level@1|Set zoom]] moves a third person camera in or out.",
    "[[camera.effect.shake@1|Shake camera]] suma *trauma*, que se apaga solo; la cámara se mueve según el trauma al cuadrado, así las sacudidas chicas son sutiles y las grandes se sienten grandes. [[camera.effect.kick@1|Kick camera]] levanta y abre la cámara por un instante, como un retroceso. [[camera.shot.zoom@1|Change field of view]] cambia el campo de visión de una toma y lo deja así; [[camera.shot.set-zoom-level@1|Set zoom]] acerca o aleja una cámara en tercera persona."),
   ("> Shake and kick only move the real camera, never the shots: blends and aiming stay steady.", "> La sacudida y el kick solo mueven la cámara real, nunca las tomas: las mezclas y la puntería quedan firmes.")],
  related=["camera.effect.shake@1", "camera.effect.kick@1", "camera.shot.zoom@1", "topic:camera-shots"]),
]
