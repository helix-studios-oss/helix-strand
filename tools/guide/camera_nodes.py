"""Guide pages of the official Camera module (written to modules/camera/unity)."""
from common import *
from core_nodes import N
from core_topics import T

def shot(name): return {"object": name}

CAMERA_NODES = {
"camera.shot.activate@1": N(
  ("Makes a shot live: the camera blends to it, unless a live shot has a higher priority.", "Pone una toma en vivo: la cámara pasa a ella, salvo que otra toma en vivo tenga más prioridad."),
  [("Cutscenes: show a wide shot of the door that just opened, then release it.", "Cinemáticas: mostrar un plano general de la puerta que se abrió, y después soltarlo."),
   ("Aiming: show an over-the-shoulder shot while the right mouse button is held.", "Apuntar: mostrar una toma sobre el hombro mientras se mantiene el botón derecho."),
   ("Lock-on, dialogue close-ups, a security camera the player switches to.", "Fijar objetivo, primeros planos en un diálogo, una cámara de seguridad a la que cambia el jugador.")],
  [("Switching shots just because the player walks into a room: a **Strand Camera Zone** does it with no Events.", "Cambiar de toma solo porque el jugador entra a una sala: una **Strand Camera Zone** lo hace sin Events.")],
  tips=[("> *Blend*: Usual takes the shot's own blend in, a blend override of the brain, or the brain's default. Cut changes at once.", "> *Blend*: Usual toma la mezcla propia de la toma, un override del brain o la mezcla por defecto del brain. Cut cambia al instante."),
        ("> Among shots of the same priority, the one shown last wins. Use [[camera.shot.set-priority@1|Set shot priority]] to put one above the rest for good.", "> Entre tomas con la misma prioridad gana la última que se mostró. Usá [[camera.shot.set-priority@1|Set shot priority]] para dejar una por encima del resto.")],
  related=["camera.shot.release@1", "camera.event.on-shot-change@1", "topic:camera-shots", "demo:camera-tour"],
  examples=[ex(("Show the gate when it opens", "Mostrar el portón cuando se abre"), ("On the lever. Gate Shot is a Fixed Strand Shot that looks at the gate.", "En la palanca. Gate Shot es una Strand Shot Fixed que mira al portón."),
     ev(("Gate cutscene", "Cinemática del portón"), [n("core.event.on-command@1", command="open-gate")],
        [n("camera.shot.activate@1", shot=shot("Gate Shot"), blend="ease-in-out", duration=1), wait(2.5),
         n("camera.shot.release@1", shot=shot("Gate Shot"))]))]),
"camera.shot.release@1": N(
  ("Makes a shot no longer live: the camera blends back to the live shot with the highest priority.", "Saca una toma de vivo: la cámara vuelve a la toma en vivo con más prioridad."),
  [("Ending a cutscene, letting go of the aim button, leaving a lock-on.", "Terminar una cinemática, soltar el botón de apuntar, salir de un lock-on.")],
  tips=[("> *Blend* sets how the camera leaves this shot. Finishes as not done when the shot was not live.", "> *Blend* define cómo sale la cámara de esta toma. Termina como no cumplido si la toma no estaba en vivo.")],
  related=["camera.shot.activate@1", "topic:camera-shots"],
  examples=[ex(("Aim while the right button is held", "Apuntar mientras se mantiene el botón derecho"), ("On the player. Aim Shot is an Orbit shot with Side 0.7, Distance 2 and priority 20.", "En el jugador. Aim Shot es una toma Orbit con Side 0.7, Distance 2 y prioridad 20."),
     ev(("Aim", "Apuntar"), [n("input.button.on-press@1", binding="<Mouse>/rightButton")],
        [n("camera.shot.activate@1", shot=shot("Aim Shot"), blend="ease-out", duration=0.2),
         while_([n("input.button.is-held@1", binding="<Mouse>/rightButton")], [frames()]),
         n("camera.shot.release@1", shot=shot("Aim Shot"), blend="ease-in-out", duration=0.3)]))]),
"camera.shot.set-priority@1": N(
  ("Changes a shot's priority. The camera changes shot when this makes another live shot the highest.", "Cambia la prioridad de una toma. La cámara cambia si eso hace que otra toma en vivo quede arriba."),
  [("A boss fight camera that must win over every zone while the fight lasts.", "La cámara de un jefe que tiene que ganarle a todas las zonas mientras dura la pelea.")],
  related=["camera.shot.activate@1"]),
"camera.shot.set-follow@1": N(
  ("Changes what a shot follows.", "Cambia lo que sigue una toma."),
  [("Following the car the player gets into, a thrown grenade for a moment, a new player after a respawn.", "Seguir el auto al que se sube el jugador, una granada lanzada por un momento, el nuevo jugador después de reaparecer.")],
  tips=[("> Shots with an empty Follow follow the GameObject tagged Player.", "> Las tomas con Follow vacío siguen al GameObject con tag Player.")],
  related=["camera.shot.set-look-at@1"]),
"camera.shot.set-look-at@1": N(
  ("Changes what a shot aims at, or keeps in view. Group shots add it to what they frame.", "Cambia a qué apunta una toma, o qué mantiene a la vista. Las tomas Group lo suman a lo que encuadran."),
  [("Lock-on: put the nearest enemy in a Lock-on shot and show it.", "Lock-on: poné al enemigo más cercano en una toma Lock-on y mostrala."),
   ("A Fixed or Track shot that looks at whoever is talking.", "Una toma Fixed o Track que mira a quien habla.")],
  related=["camera.shot.clear-look-at@1", "topic:camera-shots"],
  examples=[ex(("Lock on to an enemy", "Fijar a un enemigo"), ("On the player. Lock Shot is a Lock-on shot with priority 30; the enemy runs Lock on with itself as Target.", "En el jugador. Lock Shot es una toma Lock-on con prioridad 30; el enemigo corre Lock on con él mismo como Target."),
     ev(("Lock on", "Fijar"), [n("core.event.on-command@1", command="lock")],
        [n("camera.shot.set-look-at@1", shot=shot("Lock Shot"), target=TARGET), n("camera.shot.activate@1", shot=shot("Lock Shot"))]))]),
"camera.shot.clear-look-at@1": N(
  ("Clears what a shot looks at.", "Borra a qué mira una toma."),
  [("Breaking a lock-on when the enemy dies: the Lock-on shot goes back behind the player.", "Cortar el lock-on cuando muere el enemigo: la toma Lock-on vuelve detrás del jugador.")],
  related=["camera.shot.set-look-at@1"]),
"camera.shot.orbit@1": N(
  ("Turns an Orbit or First person shot to an angle, or by an angle.", "Gira una toma Orbit o First person a un ángulo, o en un ángulo."),
  [("Recentering behind the player on a button; looking at something when a cutscene ends.", "Recentrar detrás del jugador con un botón; mirar algo cuando termina una cinemática.")],
  tips=[("> Yaw 0 looks along world +Z (blue axis); 90 along +X. Pitch is degrees below the horizon.", "> Yaw 0 mira a lo largo de +Z del mundo (eje azul); 90 a lo largo de +X. Pitch son grados debajo del horizonte.")],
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
  tips=[("> Smaller numbers zoom in. The new value stays until another Zoom.", "> Números más chicos acercan. El nuevo valor queda hasta otro Zoom.")],
  related=["camera.shot.fov@1", "camera.effect.kick@1"]),
"camera.effect.shake@1": N(
  ("Shakes the camera; shakes add up and fade out by themselves.", "Sacude la cámara; las sacudidas se suman y se apagan solas."),
  [("Explosions, heavy landings, an earthquake, taking damage.", "Explosiones, caídas fuertes, un terremoto, recibir daño.")],
  tips=[("> Presets: Light, Hit, Explosion, Rumble (long and slow). Custom uses Trauma (0 to 1), Amplitude (meters), Angle (degrees), Frequency and Decay (trauma lost per second).", "> Presets: Light, Hit, Explosion, Rumble (larga y lenta). Custom usa Trauma (0 a 1), Amplitude (metros), Angle (grados), Frequency y Decay (trauma que pierde por segundo)."),
        ("> The shake moves the real camera only; shots, blends and what the player aims at stay steady. The brain's *Seed* makes the same shake every time.", "> La sacudida mueve solo la cámara real; las tomas, las mezclas y lo que apunta el jugador quedan quietos. El *Seed* del brain hace la misma sacudida siempre.")],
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
  ("Changes how the camera changes shot when nothing else says.", "Cambia cómo pasa la cámara de una toma a otra cuando nada más lo dice."),
  [("Slower blends in a calm area, cuts during a fast fight.", "Mezclas más lentas en una zona tranquila, cortes durante una pelea rápida.")],
  related=["camera.shot.activate@1"]),
"camera.shot.is-live@1": N(
  ("True while a shot is live (shown, or waiting under a higher priority shot).", "Verdadera mientras una toma está en vivo (mostrándose, o esperando debajo de una de más prioridad)."),
  [("A button that toggles a shot: release it when it is live, show it when it is not.", "Un botón que alterna una toma: soltarla si está en vivo, mostrarla si no.")],
  related=["camera.shot.is-current@1"]),
"camera.shot.is-current@1": N(
  ("True while the camera shows a shot, or blends to it.", "Verdadera mientras la cámara muestra una toma, o va hacia ella."),
  [("Hiding the HUD while the cutscene shot is on screen.", "Ocultar el HUD mientras la toma de la cinemática está en pantalla.")],
  related=["camera.shot.is-live@1", "camera.brain.current@1"]),
"camera.brain.is-blending@1": N(
  ("True while the camera blends from one shot to another.", "Verdadera mientras la cámara pasa de una toma a otra."),
  [("Ignoring input during a blend.", "Ignorar el input durante una mezcla.")],
  related=["camera.event.on-blend-end@1"]),
"camera.brain.current@1": N(
  ("The name of the shot the camera shows; empty when no shot is live.", "El nombre de la toma que muestra la cámara; vacío si ninguna está en vivo."),
  [("Showing the camera's name on a debug label; saving which camera was active.", "Mostrar el nombre de la cámara en una etiqueta de depuración; guardar qué cámara estaba activa.")],
  related=["camera.shot.is-current@1"]),
"camera.shot.fov@1": N(
  ("A shot's field of view now, in degrees.", "El campo de visión actual de una toma, en grados."),
  [("Slowing the look speed while zoomed in.", "Bajar la velocidad de la mirada con el zoom puesto.")],
  related=["camera.shot.zoom@1"]),
"camera.event.on-shot-change@1": N(
  ("Fires on the camera's Events when it changes shot. Target is the new shot.", "Se dispara en los Events de la cámara cuando cambia de toma. Target es la toma nueva."),
  [("Letterbox bars for cutscene shots, a sound on each cut, telling the player which room camera is on.", "Barras de cine en las tomas de cinemática, un sonido en cada corte, avisar qué cámara de sala está activa.")],
  tips=[("> Put the Event on the object with the Strand Camera Brain. Args: `from` and `to`, the shots' names.", "> Poné el Event en el objeto con el Strand Camera Brain. Args: `from` y `to`, los nombres de las tomas.")],
  related=["camera.event.on-blend-end@1", "camera.shot.activate@1"]),
"camera.event.on-blend-end@1": N(
  ("Fires on the camera's Events when a blend finishes. Target is the shot.", "Se dispara en los Events de la cámara cuando termina una mezcla. Target es la toma."),
  [("Starting a dialogue once the camera has arrived at the speakers.", "Arrancar un diálogo cuando la cámara llegó a los que hablan.")],
  related=["camera.event.on-shot-change@1", "camera.brain.is-blending@1"]),
"camera.event.on-live@1": N(
  ("Fires on a shot's own Events when it becomes live.", "Se dispara en los Events de la propia toma cuando pasa a estar en vivo."),
  [("Turning on a light or a sound that belongs to that camera.", "Prender una luz o un sonido que pertenece a esa cámara.")],
  related=["camera.event.on-not-live@1"]),
"camera.event.on-not-live@1": N(
  ("Fires on a shot's own Events when it stops being live.", "Se dispara en los Events de la propia toma cuando deja de estar en vivo."),
  [("Undoing what On live started.", "Deshacer lo que arrancó On live.")],
  related=["camera.event.on-live@1"]),
}

CAMERA_TOPICS = [
T("camera-shots", ("Camera shots and the brain", "Tomas de cámara y el brain"), "video", 49,
  ("Put a Strand Camera Brain on the camera and Strand Shots in the scene; the brain shows the live shot with the highest priority.", "Poné un Strand Camera Brain en la cámara y Strand Shots en la escena; el brain muestra la toma en vivo con más prioridad."),
  [("## The brain", "## El brain"),
   ("Add **Strand Camera Brain** to the Camera. Every frame it picks the *live* shot with the highest priority (equal priorities: the one made live last), blends to it when it changes, then adds shake and kick. Its Inspector has the default blend, blend overrides from one shot to another, the look input for orbit cameras, the layers shots avoid, *Hide Obstacles* and the shake seed.",
    "Agregá **Strand Camera Brain** a la Camera. En cada frame elige la toma *en vivo* con más prioridad (a igual prioridad, la última que se puso en vivo), mezcla hacia ella cuando cambia y después suma sacudida y kick. Su Inspector tiene la mezcla por defecto, overrides de mezcla de una toma a otra, el input de mirada para cámaras orbit, las capas que esquivan las tomas, *Hide Obstacles* y el seed de la sacudida."),
   ("## Shots", "## Tomas"),
   ("Add **Strand Shot** to an empty GameObject and choose its kind:\n- **Follow**: behind and above the player, turning with them.\n- **Orbit**: around the player; the mouse or the right stick turns it. Give it a *Side* of 0.5 to 1 for an over-the-shoulder camera.\n- **First person**: at the player's eyes.\n- **Lock-on**: behind the player, keeping *Look At* (an enemy) in view.\n- **Fixed**: stays where the object is, looking along it or at *Look At*.\n- **Track**: stays put and turns to follow the player.\n- **Rail**: slides along its child objects to stay close to the player.\n- **Group**: frames several targets, backing off to fit them all.",
    "Agregá **Strand Shot** a un GameObject vacío y elegí el tipo:\n- **Follow**: detrás y arriba del jugador, girando con él.\n- **Orbit**: alrededor del jugador; el mouse o el stick derecho la giran. Con *Side* de 0.5 a 1 es una cámara sobre el hombro.\n- **First person**: en los ojos del jugador.\n- **Lock-on**: detrás del jugador, manteniendo a la vista *Look At* (un enemigo).\n- **Fixed**: queda donde está el objeto, mirando hacia adelante o a *Look At*.\n- **Track**: queda quieta y gira para seguir al jugador.\n- **Rail**: se desliza por sus hijos para quedar cerca del jugador.\n- **Group**: encuadra varios objetivos y se aleja hasta que entran todos."),
   ("Turn on *Start Live* for the camera the game starts with (priority 0 is a good base). Show and release the others with [[camera.shot.activate@1|Show shot]] and [[camera.shot.release@1|Release shot]], or with a **Strand Camera Zone**: a trigger volume that shows its shot while the player is inside.",
    "Prendé *Start Live* en la cámara con la que arranca el juego (prioridad 0 es una buena base). Mostrá y soltá las otras con [[camera.shot.activate@1|Show shot]] y [[camera.shot.release@1|Release shot]], o con una **Strand Camera Zone**: un volumen trigger que muestra su toma mientras el jugador está adentro."),
   ("> Follow, Orbit and Lock-on shots move in front of walls between the player and the camera, then ease back out. A Strand Follow Camera from the Character module counts as an Orbit shot with priority 0, so older scenes keep working.",
    "> Las tomas Follow, Orbit y Lock-on se ponen delante de las paredes que quedan entre el jugador y la cámara, y después vuelven suave. Una Strand Follow Camera del módulo Character cuenta como una toma Orbit con prioridad 0, así las escenas viejas siguen andando.")],
  related=["camera.shot.activate@1", "camera.event.on-shot-change@1", "topic:camera-effects", "demo:camera-tour"]),
T("camera-effects", ("Shake, kick and zoom", "Sacudida, kick y zoom"), "vibrate", 50,
  ("Make hits and explosions felt: shake the camera, kick it back, change its field of view.", "Hacé que se sientan los golpes y las explosiones: sacudí la cámara, dale un retroceso, cambiá su campo de visión."),
  [("[[camera.effect.shake@1|Shake camera]] adds *trauma*, which fades by itself; the camera moves by trauma squared, so small shakes stay subtle and big ones feel big. [[camera.effect.kick@1|Kick camera]] turns the camera up and widens it for an instant, like recoil. [[camera.shot.zoom@1|Zoom]] changes a shot's field of view and keeps it.",
    "[[camera.effect.shake@1|Shake camera]] suma *trauma*, que se apaga solo; la cámara se mueve según el trauma al cuadrado, así las sacudidas chicas son sutiles y las grandes se sienten grandes. [[camera.effect.kick@1|Kick camera]] levanta y abre la cámara por un instante, como un retroceso. [[camera.shot.zoom@1|Zoom]] cambia el campo de visión de una toma y lo deja así."),
   ("> Shake and kick only move the real camera, never the shots: blends and aiming stay steady.", "> La sacudida y el kick solo mueven la cámara real, nunca las tomas: las mezclas y la puntería quedan firmes.")],
  related=["camera.effect.shake@1", "camera.effect.kick@1", "camera.shot.zoom@1", "topic:camera-shots"]),
]
