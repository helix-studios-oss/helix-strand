from common import *
from core_nodes import N

TWEEN_NODES = {
"tween.transform.move-to@1": N(
  ("Moves an object to a position over a duration, with a curve.", "Mueve un objeto a una posición en un tiempo, con una curva."),
  [("Doors, elevators, cameras, menus that slide in: things that go to a known spot.", "Puertas, ascensores, cámaras, menús que entran deslizándose: cosas que van a un lugar conocido.")],
  [("Moving relative to where it is: Move by. Moving forever: Keep moving.", "Moverse relativo a donde está: Move by. Moverse para siempre: Keep moving.")],
  [("> *without waiting* lets the next steps run while it moves.", "> *without waiting* deja que los pasos siguientes corran mientras se mueve.")],
  ["tween.transform.move-by@1", "unity.transform.keep-moving@1", "term:ease"]),
"tween.transform.move-by@1": N(
  ("Moves an object by an offset from where it is. It adds to other movement, so several can run together.", "Mueve un objeto un desplazamiento desde donde está. Se suma a otros movimientos, así varios pueden correr juntos."),
  [("Jumps, bobbing, a door that opens up, a zigzag on top of a fall.", "Saltos, flotar, una puerta que sube, un zigzag encima de una caída.")],
  [("Reaching an exact spot: Move to.", "Llegar a un punto exacto: Move to.")],
  related=["tween.transform.move-to@1", "unity.transform.keep-moving@1"],
  examples=[ex(("Float", "Flotar"), ("Bobs up and down forever.", "Sube y baja para siempre."),
     ev(("Float", "Flotar"), [on_start()], [while_(None, [n("tween.transform.move-by@1", offset=[0, 0.25, 0], duration=1, ease="in-out-sine"),
                                                        n("tween.transform.move-by@1", offset=[0, -0.25, 0], duration=1, ease="in-out-sine")])]))]),
"tween.transform.rotate-to@1": N(("Rotates an object to Euler angles.", "Rota un objeto a ciertos ángulos."),
  [("Levers, a compass needle, turning to face a direction.", "Palancas, la aguja de una brújula, girar para mirar hacia un lado.")], [("Spinning: Rotate by.", "Girar sin parar: Rotate by.")], related=["tween.transform.rotate-by@1"]),
"tween.transform.rotate-by@1": N(("Rotates an object by Euler angles; several full turns work.", "Rota un objeto ciertos ángulos; varias vueltas completas funcionan."),
  [("Spinning coins, wheels, a flip, a shake.", "Monedas que giran, ruedas, una vuelta carnero, una sacudida.")], related=["tween.transform.rotate-to@1", "core.lifecycle.on-start@1"]),
"tween.transform.scale-to@1": N(("Changes an object's scale over time.", "Cambia la escala de un objeto en el tiempo."),
  [("Pop-in and pop-out, a heartbeat, a squash when landing, a button that grows on hover.", "Aparecer y desaparecer, un latido, aplastarse al caer, un botón que crece.")], related=["tween.renderer.fade@1"]),
"tween.renderer.color-to@1": N(("Tints a Renderer, SpriteRenderer or UI Graphic over time.", "Tiñe un Renderer, SpriteRenderer o Graphic de UI en el tiempo."),
  [("Hit flashes, a lamp that turns green, right and wrong answers.", "Destellos al recibir un golpe, una lámpara que se pone verde, respuestas correctas e incorrectas.")],
  [("An instant change: Set color.", "Un cambio instantáneo: Set color.")], related=["unity.renderer.set-color@1", "tween.renderer.fade@1"]),
"tween.renderer.fade@1": N(("Changes opacity: a CanvasGroup, a UI Graphic, a SpriteRenderer or a Renderer.", "Cambia la opacidad: un CanvasGroup, un Graphic de UI, un SpriteRenderer o un Renderer."),
  [("Fade panels in and out, blink while invulnerable, ghosts.", "Hacer aparecer y desaparecer paneles, titilar mientras sos invulnerable, fantasmas.")],
  tips=[("> 3D materials need a transparent surface to fade.", "> Los materiales 3D necesitan superficie transparente para desvanecerse.")], related=["tween.renderer.color-to@1"]),
"tween.control.stop@1": N(("Stops every tween of an object where it is.", "Frena todos los tweens de un objeto donde estén."),
  [("Before starting a different animation on the same object; freeze on game over.", "Antes de arrancar otra animación en el mismo objeto; congelar todo en el game over.")], related=["tween.control.is-tweening@1"]),
"tween.control.is-tweening@1": N(("True while a tween animates the object.", "Verdadera mientras un tween anima el objeto."),
  [("Don't start another animation on top; wait while it moves.", "No empezar otra animación encima; esperar mientras se mueve.")], related=["core.control.wait-while@1"]),
}

AUDIO_NODES = {
"audio.sound.play@1": N(
  ("Plays a sound on a channel, in 2D or from an object in 3D.", "Reproduce un sonido en un canal, en 2D o desde un objeto en 3D."),
  [("Effects: shots, hits, pickups, clicks, right and wrong answers.", "Efectos: disparos, golpes, objetos, clicks, respuestas correctas e incorrectas.")],
  [("Background music: Play music handles fades and loops.", "Música de fondo: Play music maneja fundidos y loops.")],
  [("> Small pitch changes (0.9 to 1.1) keep repeated sounds from feeling robotic.", "> Cambios chicos de pitch (0,9 a 1,1) hacen que un sonido repetido no suene robótico.")],
  ["audio.music.play@1", "audio.channel.set-volume@1"]),
"audio.music.play@1": N(("Plays music with a fade; new music replaces the old one.", "Reproduce música con un fundido; la nueva reemplaza a la anterior."),
  [("Level music, a boss theme, the menu song.", "La música del nivel, el tema del jefe, la canción del menú.")], related=["audio.music.stop@1", "audio.music.is-playing@1"]),
"audio.music.stop@1": N(("Stops the music with a fade.", "Corta la música con un fundido."), [("Game over, cutscenes, silence before a boss.", "Game over, escenas, silencio antes de un jefe.")], related=["audio.music.play@1"]),
"audio.channel.set-volume@1": N(("Sets the volume of a channel, or master for all.", "Pone el volumen de un canal, o master para todos."),
  [("Options menus, ducking music during dialogue.", "Menús de opciones, bajar la música durante un diálogo.")], related=["topic:recipe-options-volume"]),
"audio.channel.stop@1": N(("Stops the sounds of a channel, with an optional fade.", "Corta los sonidos de un canal, con un fundido opcional."),
  [("Pause menus, scene changes, cutting voices.", "Menús de pausa, cambios de escena, cortar voces.")], related=["audio.channel.set-volume@1"]),
"audio.music.is-playing@1": N(("True when music (or that clip) is playing.", "Verdadera cuando suena música (o ese clip)."),
  [("Start exploration music only if nothing plays.", "Arrancar la música de exploración solo si no suena nada.")], related=["audio.music.play@1"]),
}

INPUT_NODES = {
"input.button.on-press@1": N(
  ("Fires when a key or button goes down: keyboard, mouse, gamepad or an Input Action.", "Se dispara cuando se aprieta una tecla o botón: teclado, mouse, joystick o una Input Action."),
  [("Jump, interact, shoot, pause, answer with 1-4.", "Saltar, interactuar, disparar, pausar, contestar con 1-4.")],
  [("Continuous movement: Move with input, or Is held inside a loop.", "Movimiento continuo: Move with input, o Is held dentro de un bucle.")],
  [("> Several bindings with `|`: `<Keyboard>/space|<Gamepad>/buttonSouth`.", "> Varios bindings con `|`: `<Keyboard>/space|<Gamepad>/buttonSouth`.")],
  ["input.button.on-release@1", "input.button.is-held@1", "term:binding"]),
"input.button.on-release@1": N(("Fires when a key or button goes up.", "Se dispara cuando se suelta una tecla o botón."),
  [("Charged shots (release to fire), stop sprinting.", "Disparos cargados (soltar para disparar), dejar de correr.")], related=["input.button.on-press@1"]),
"input.button.is-held@1": N(("True while a key or button is held down.", "Verdadera mientras se mantiene apretada una tecla o botón."),
  [("Auto-fire in a While, run while Shift is held.", "Disparo automático en un While, correr mientras mantenés Shift.")], related=["core.control.while@1", "input.button.on-press@1"]),
"input.axis.vector@1": N(("A direction from WASD, arrows, a stick or an action, each axis from -1 to 1.", "Una dirección desde WASD, flechas, un stick o una acción, cada eje de -1 a 1."),
  [("Aim, steer, custom movement math.", "Apuntar, dirigir, cuentas de movimiento propias.")], [("Plain player movement: Move with input does it all.", "Movimiento simple del jugador: Move with input hace todo.")], related=["input.move.with-input@1"]),
"input.move.with-input@1": N(
  ("Moves an object with a direction input every frame until the run ends; can keep it on screen. With a Character Controller it stops at walls.", "Mueve un objeto con una dirección de entrada en cada frame hasta que termina la ejecución; puede mantenerlo en pantalla. Con un Character Controller se frena en las paredes."),
  [("The ship of a shooter, a top-down character, a paddle, a cursor.", "La nave de un shooter, un personaje visto desde arriba, una paleta, un cursor.")],
  [("Physics characters that jump and collide: use a CharacterController or Rigidbody script.", "Personajes con física que saltan y chocan: usá un CharacterController o un script con Rigidbody.")],
  [("> Put it last in an On start Event: it never ends by itself.", "> Ponela al final de un Event On start: no termina sola.")],
  ["unity.transform.keep-moving@1", "input.axis.vector@1"],
  [ex(("A ship that stays on screen", "Una nave que no sale de la pantalla"), ("Arrows or WASD, on the XY plane.", "Flechas o WASD, en el plano XY."),
     ev(("Fly", "Volar"), [on_start()], [n("input.move.with-input@1", speed=7, onScreen=True)]))]),
"input.pointer.position@1": N(("The mouse or touch position in screen pixels.", "La posición del mouse o del toque en píxeles de pantalla."),
  [("Cursors, aiming, drag effects.", "Cursores, apuntar, efectos al arrastrar.")], related=["input.axis.vector@1"]),
}

SAVE_NODES = {
"save.game.save@1": N(("Writes global variables and every Save State object to a slot.", "Escribe las variables globales y cada objeto con Save State en un slot."),
  [("Checkpoints, a Save button, autosave when a level ends, a best score.", "Checkpoints, un botón Guardar, autoguardado al terminar un nivel, el mejor puntaje.")],
  [("Saving every frame: save at moments that matter.", "Guardar en cada frame: guardá en momentos que importan.")], related=["save.game.load@1", "topic:save-games"]),
"save.game.load@1": N(("Restores a slot. Finishes with ok = false when there is no save, so an Else right below can handle it.", "Restaura un slot. Termina con ok = false cuando no hay partida, así un Else justo debajo lo maneja."),
  [("Continue buttons, load at start to restore settings and best scores.", "Botones Continuar, cargar al empezar para recuperar opciones y mejores puntajes.")], related=["save.game.exists@1", "core.control.else@1", "save.game.on-load@1"]),
"save.game.delete@1": N(("Deletes the save file of a slot.", "Borra el archivo de partida de un slot."), [("New game, reset progress from an options menu.", "Partida nueva, borrar el progreso desde un menú de opciones.")], related=["save.game.exists@1"]),
"save.game.exists@1": N(("True when the slot has a save file.", "Verdadera cuando el slot tiene una partida guardada."), [("Show or hide Continue.", "Mostrar u ocultar Continuar.")], related=["save.game.load@1"]),
"save.game.on-load@1": N(("Fires after Load game restores a save.", "Se dispara después de que Load game restaura una partida."),
  [("Refresh the HUD, restart the right music, show \"Game loaded\".", "Refrescar el HUD, poner la música correcta, mostrar \"Partida cargada\".")], related=["save.game.load@1"]),
}
