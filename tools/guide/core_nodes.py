from common import *

def N(summary, use, avoid=None, tips=None, related=None, examples=None):
    d = {"summary": summary, "use": use}
    if avoid: d["avoid"] = avoid
    if tips: d["tips"] = tips
    if related: d["related"] = related
    if examples: d["examples"] = examples
    return d

CORE_NODES = {
"core.lifecycle.on-start@1": N(
  ("Fires once, when the Event starts: when the scene loads, or when its object is enabled.", "Se dispara una vez, cuando arranca el Event: al cargar la escena, o cuando se activa su objeto."),
  [("Set starting values, show a welcome message, start music.", "Poner valores iniciales, mostrar un mensaje de bienvenida, arrancar la música."),
   ("Start something that lasts the whole game: a While loop that spins, floats or patrols.", "Arrancar algo que dura todo el juego: un While que gira, flota o patrulla."),
   ("Make a spawned prefab move on its own: bullets, falling enemies.", "Hacer que un prefab creado se mueva solo: balas, enemigos que caen.")],
  [("Waiting for another object's On start to finish: add Wait frames 1 first.", "Esperar a que termine el On start de otro objeto: poné antes un Wait frames 1.")],
  related=["core.lifecycle.on-tick@1", "core.control.while@1", "core.control.wait-frames@1"],
  examples=[ex(("Spin forever", "Girar para siempre"), ("A coin or a pickup that turns all the time.", "Una moneda o un objeto que gira todo el tiempo."),
     ev(("Spin", "Girar"), [on_start()], [while_(None, [n("tween.transform.rotate-by@1", angles=[0, 360, 0], duration=2, ease="linear")])]))]),
"core.lifecycle.on-tick@1": N(
  ("Fires at the end of every frame.", "Se dispara al final de cada frame."),
  [("Something truly continuous with a short list: an arrow that points at the player, a simple follow camera.", "Algo de verdad continuo con una lista corta: una flecha que apunta al jugador, una cámara simple que sigue.")],
  [("Reacting to a change: use On variable change, which only runs when the value changes.", "Reaccionar a un cambio: usá On variable change, que solo corre cuando cambia el valor."),
   ("Movement: use Keep moving or Move with input, which run every frame on their own.", "Movimiento: usá Keep moving o Move with input, que corren solos en cada frame.")],
  [("> Instructions that wait don't make sense here: the next tick is ignored while the Event runs (reentry Ignore).", "> Las Instructions que esperan no tienen sentido acá: el próximo tick se ignora mientras el Event corre (reentrada Ignore).")],
  ["core.variables.on-change@1", "unity.transform.keep-moving@1"]),
"core.event.on-command@1": N(
  ("Fires when this Event receives a command with that name, from Send command, a UI button or C#.", "Se dispara cuando este Event recibe un comando con ese nombre, desde Send command, un botón de UI o C#."),
  [("One Event asks another to do something: the game tells every question \"ask\".", "Un Event le pide a otro que haga algo: el juego les dice \"ask\" a todas las preguntas."),
   ("A UI Button's On Click calls StrandEvent.SendCommand with the name.", "El On Click de un Button llama a StrandEvent.SendCommand con el nombre."),
   ("Split a long Event in pieces you can call from several places.", "Partir un Event largo en piezas que podés llamar desde varios lados.")],
  [("Reacting to a value: use On variable change.", "Reaccionar a un valor: usá On variable change.")],
  [("> The sender becomes this run's Target.", "> El que manda se vuelve el Target de esta ejecución.")],
  ["unity.event.send-command@1", "unity.ui.on-click@1", "topic:commands"],
  [ex(("Flash when told", "Parpadear cuando te avisan"), ("Any Event can send `flash` to this object.", "Cualquier Event le puede mandar `flash` a este objeto."),
     ev(("Flash", "Parpadear"), [on_command("flash")],
        [repeat(3, [n("tween.renderer.fade@1", alpha=0.2, duration=0.1), n("tween.renderer.fade@1", alpha=1, duration=0.1)])]))]),
"core.variables.on-change@1": N(
  ("Fires the frame after a variable changes. The run parameters `value` and `previous` hold the new and old values.", "Se dispara el frame después de que cambia una variable. Los parámetros `value` y `previous` tienen el valor nuevo y el viejo."),
  [("Update the HUD: score, lives, timer.", "Actualizar el HUD: puntaje, vidas, timer."),
   ("Play a sound or an effect when something changes: a life is lost, a level goes up.", "Hacer un sonido o un efecto cuando algo cambia: se pierde una vida, sube el nivel."),
   ("Connect objects that don't know each other: the coin changes `coins`, the label shows it.", "Conectar objetos que no se conocen: la moneda cambia `coins`, el texto lo muestra.")],
  [("Something that must happen in the same frame as the change: put it in the Event that changes the variable.", "Algo que tiene que pasar en el mismo frame que el cambio: ponelo en el Event que cambia la variable.")],
  [("> Add On start as a second Trigger to also show the first value.", "> Agregá On start como segundo Trigger para mostrar también el primer valor."),
   ("> It fires once per frame even if the variable changed several times, and not at all if it ended where it started.", "> Se dispara una vez por frame aunque la variable haya cambiado varias veces, y no se dispara si terminó donde empezó.")],
  ["core.args.param@1", "unity.ui.set-text@1", "topic:variables"],
  [ex(("A lives label", "Un texto de vidas"), ("On a UI Text.", "En un Text de UI."),
     ev(("Show lives", "Mostrar vidas"), [on_start(), on_change("lives")], [n("unity.ui.set-text@1", text=join(("Lives: ", "Vidas: "), var("lives")))]))]),
"core.control.if@1": N(
  ("Runs its Instructions only when all its Conditions are true.", "Corre sus Instructions solo cuando se cumplen todas sus Conditions."),
  [("Different outcomes: open if you have the key, otherwise say it is locked.", "Resultados distintos: abrir si tenés la llave, si no avisar que está cerrada."),
   ("Check an answer, a score, a health value.", "Corregir una respuesta, revisar un puntaje, una vida.")],
  [("Only to leave early: Exit this list *if* is one line instead of a whole If.", "Solo para salir antes: Exit this list *si* es una línea en lugar de un If entero."),
   ("Waiting for something: use Wait until.", "Esperar algo: usá Wait until.")],
  [("> Put Else if and Else **right below** the If.", "> Poné Else if y Else **justo debajo** del If.")],
  ["core.control.else-if@1", "core.control.else@1", "core.control.exit@1", "topic:conditions"],
  [ex(("Win or keep going", "Ganar o seguir"), ("Checks the score each time it changes.", "Revisa el puntaje cada vez que cambia."),
     ev(("Check the score", "Revisar el puntaje"), [on_change("score")],
        [iff([cmp(var("score"), "ge", 1000)], [msg(("You win!", "¡Ganaste!"), 3)]), else_([log(("Keep going", "Seguí"))])]))]),
"core.control.else-if@1": N(
  ("Right below an If: runs when the ones above didn't and its own Conditions are true.", "Justo debajo de un If: corre cuando los de arriba no corrieron y se cumplen sus Conditions."),
  [("Three or more paths: a grade A, B or C; a medal gold, silver or bronze.", "Tres caminos o más: nota A, B o C; medalla de oro, plata o bronce.")],
  [("Placed after another Instruction: it looks at what is right above.", "Ponerlo después de otra Instruction: mira lo que está justo arriba.")],
  related=["core.control.if@1", "core.control.else@1"]),
"core.control.else@1": N(
  ("Right below an If or Else if: runs when none of them ran. Also right below Load game, when there was nothing to load.", "Justo debajo de un If o Else if: corre cuando ninguno corrió. También justo debajo de Load game, cuando no había nada para cargar."),
  [("The \"otherwise\" path: locked door, wrong answer, no save yet.", "El camino \"si no\": puerta cerrada, respuesta incorrecta, todavía no hay partida.")],
  [("Far from its If: put nothing in between.", "Lejos de su If: no pongas nada en el medio.")],
  related=["core.control.if@1", "save.game.load@1"]),
"core.control.while@1": N(
  ("Repeats its Instructions while its Conditions hold. With no Conditions, forever.", "Repite sus Instructions mientras se cumplan sus Conditions. Sin Conditions, para siempre."),
  [("Something that lasts: patrol, spin, float, blink.", "Algo que dura: patrullar, girar, flotar, titilar."),
   ("Repeat while a key is held: auto-fire while Space is down.", "Repetir mientras se mantiene una tecla: disparo automático mientras está apretado Espacio."),
   ("A game loop: while there are rounds left, ask a question.", "Un ciclo de juego: mientras queden rondas, hacer una pregunta.")],
  [("A fixed number of times: Repeat is clearer.", "Una cantidad fija de veces: Repeat es más claro.")],
  [("> Always put something that waits inside (Wait, a tween *and wait*). Without it the loop runs in one frame and Strand stops it.", "> Poné siempre algo que espere adentro (Wait, un tween *and wait*). Sin eso el bucle corre en un frame y Strand lo corta.")],
  ["core.control.repeat@1", "core.control.break@1", "core.control.wait-frames@1", "topic:waiting"],
  [ex(("Auto-fire while held", "Disparo automático mientras mantenés"), ("Logs a shot five times per second while Space is held.", "Registra un disparo cinco veces por segundo mientras mantenés Espacio."),
     ev(("Auto-fire", "Disparo automático"), [on_press("<Keyboard>/space")],
        [while_([n("input.button.is-held@1", binding="<Keyboard>/space")], [log(("Shot", "Disparo")), wait(0.2)])]))]),
"core.control.repeat@1": N(
  ("Runs its Instructions a fixed number of times.", "Corre sus Instructions una cantidad fija de veces."),
  [("Blink 3 times, a 5-bullet burst, spawn 10 enemies.", "Titilar 3 veces, una ráfaga de 5 balas, crear 10 enemigos.")],
  [("Unknown count: use While with a Condition.", "Cantidad desconocida: usá While con una Condition.")],
  related=["core.control.while@1", "core.control.break@1"],
  examples=[ex(("Blink three times", "Titilar tres veces"), ("On anything with a Renderer.", "En cualquier cosa con un Renderer."),
     ev(("Blink", "Titilar"), [on_press("<Keyboard>/b")], [repeat(3, [n("tween.renderer.fade@1", alpha=0, duration=0.12), n("tween.renderer.fade@1", alpha=1, duration=0.12)])]))]),
"core.control.wait-seconds@1": N(
  ("Pauses the run for some seconds. The game keeps going.", "Pausa la ejecución unos segundos. El juego sigue."),
  [("Timing: keep a door open, a pause between waves, a countdown step.", "Tiempos: dejar una puerta abierta, una pausa entre oleadas, un paso de cuenta regresiva."),
   ("A cooldown at the end of an Event with reentry Ignore.", "Un cooldown al final de un Event con reentrada Ignore.")],
  [("Waiting for a condition: Wait until doesn't guess the time.", "Esperar una condición: Wait until no adivina el tiempo.")],
  [("> *real* time ignores pause (`Time.timeScale` 0), for pause menus.", "> El tiempo *real* ignora la pausa (`Time.timeScale` 0), para menús de pausa.")],
  ["core.control.wait-until@1", "core.control.wait-frames@1", "topic:waiting"]),
"core.control.wait-frames@1": N(
  ("Pauses the run for a number of frames.", "Pausa la ejecución unos frames."),
  [("Let other objects finish their On start.", "Dejar que otros objetos terminen su On start."),
   ("The wait inside a loop that checks something every frame.", "La espera dentro de un bucle que revisa algo en cada frame.")],
  [("Timing in seconds: frames depend on the frame rate.", "Tiempos en segundos: los frames dependen de los FPS.")],
  related=["core.control.wait-seconds@1", "core.control.while@1"]),
"core.control.wait-until@1": N(
  ("Pauses the run until its Conditions are true. Checks once per frame while waiting.", "Pausa la ejecución hasta que se cumplan sus Conditions. Revisa una vez por frame mientras espera."),
  [("In the middle of a sequence: wait until the player has 10 coins, until the music ends, until an answer arrives.", "En medio de una secuencia: esperar hasta tener 10 monedas, hasta que termine la música, hasta que llegue una respuesta.")],
  [("Reacting every time a value changes: On variable change.", "Reaccionar cada vez que cambia un valor: On variable change.")],
  related=["core.control.wait-while@1", "core.variables.on-change@1"]),
"core.control.wait-while@1": N(
  ("Pauses the run while its Conditions are true.", "Pausa la ejecución mientras se cumplan sus Conditions."),
  [("Hold on while something lasts: while a tween runs, while a key is held, while the game is paused.", "Aguantar mientras algo dura: mientras corre un tween, mientras está apretada una tecla, mientras el juego está en pausa.")],
  related=["core.control.wait-until@1", "tween.control.is-tweening@1"]),
"core.control.exit@1": N(
  ("Ends the current list: the If's steps, a loop's body, or the whole Event at the top level. Only when its Conditions hold (none: always).", "Termina la lista actual: los pasos del If, el cuerpo del bucle, o todo el Event si está arriba de todo. Solo si se cumplen sus Conditions (ninguna: siempre)."),
  [("Guards at the top of an Event: \"exit if the game is over\", \"exit if it isn't my question\".", "Guardas al principio de un Event: \"salir si terminó el juego\", \"salir si no es mi pregunta\"."),
   ("Replace an If that wraps everything.", "Reemplazar un If que envuelve todo.")],
  [("Ending the whole run from inside an If or a loop: use Stop the run.", "Terminar toda la ejecución desde adentro de un If o un bucle: usá Stop the run.")],
  related=["core.control.stop@1", "core.control.break@1"],
  examples=[ex(("Only while playing", "Solo mientras se juega"), ("Ignores Space once `gameOver` is true.", "Ignora Espacio cuando `gameOver` es verdadera."),
     ev(("Jump", "Saltar"), [on_press("<Keyboard>/space")],
        [n("core.control.exit@1", conditions=[istrue(var("gameOver"))]), n("tween.transform.move-by@1", offset=[0, 1, 0], duration=0.25, ease="out-quad"),
         n("tween.transform.move-by@1", offset=[0, -1, 0], duration=0.25, ease="in-quad")]))]),
"core.control.restart@1": N(
  ("Goes back to the top of the current list.", "Vuelve al principio de la lista actual."),
  [("Retry a sequence when something went wrong.", "Reintentar una secuencia cuando algo salió mal.")],
  [("Repeating on purpose: While or Repeat read better.", "Repetir a propósito: While o Repeat se leen mejor.")],
  related=["core.control.exit@1", "core.control.while@1"]),
"core.control.break@1": N(
  ("Leaves the nearest While or Repeat.", "Sale del While o Repeat más cercano."),
  [("Stop patrolling when the alarm goes off; stop a burst when out of ammo.", "Dejar de patrullar cuando suena la alarma; cortar una ráfaga sin munición.")],
  related=["core.control.continue@1", "core.control.while@1"]),
"core.control.continue@1": N(
  ("Skips to the next pass of the nearest While or Repeat.", "Salta a la siguiente vuelta del While o Repeat más cercano."),
  [("Skip one step of a round: a question that was already asked.", "Saltear un paso de una ronda: una pregunta que ya se hizo.")],
  related=["core.control.break@1", "core.control.repeat@1"]),
"core.control.stop@1": N(
  ("Ends the whole run, wherever it is.", "Termina toda la ejecución, esté donde esté."),
  [("Cancel everything: the player died, the level ended.", "Cancelar todo: el jugador murió, terminó el nivel.")],
  [("Leaving just one list: Exit this list.", "Salir de una sola lista: Exit this list.")],
  related=["core.control.exit@1"]),
"core.variables.set@1": N(
  ("Gives a variable a new value: typed, or from a Signal.", "Le da un valor nuevo a una variable: escrito, o desde una Signal."),
  [("Keep state: `hasKey` true, `score` + 10, `lives` - 1.", "Guardar estado: `hasKey` verdadera, `score` + 10, `lives` - 1."),
   ("Tell other Events something happened: they listen with On variable change.", "Avisarles a otros Events que pasó algo: escuchan con On variable change.")],
  [("Calling another Event right now: Send command.", "Llamar a otro Event ya mismo: Send command.")],
  [("> To add: value ƒ Add (ƒ Variable `score`, 10).", "> Para sumar: valor ƒ Add (ƒ Variable `score`, 10).")],
  ["core.variables.get@1", "core.variables.on-change@1", "core.math.add@1", "topic:variables"],
  [ex(("Lose a life", "Perder una vida"), ("When an enemy touches the player.", "Cuando un enemigo toca al jugador."),
     ev(("Lose a life", "Perder una vida"), [on_enter("Enemy")], [setv("lives", sub(var("lives"), 1))]))]),
"core.debug.log@1": N(
  ("Writes a line to the Console.", "Escribe una línea en la Console."),
  [("Check that an Event runs, and see values while testing.", "Ver que un Event corre, y mirar valores mientras probás.")],
  [("Telling the player something: Show message or Set text.", "Decirle algo al jugador: Show message o Set text.")],
  related=["unity.ui.show-message@1"]),
"core.logic.true@1": N(("Always true.", "Siempre verdadera."), [("Try a branch without deleting its real Condition: swap it for True.", "Probar una rama sin borrar su Condition real: cambiala por True.")], related=["core.logic.false@1"]),
"core.logic.false@1": N(("Always false.", "Siempre falsa."), [("Switch a branch off while testing.", "Apagar una rama mientras probás.")], related=["core.logic.true@1"]),
"core.logic.all@1": N(
  ("True when all its Conditions are true. Groups an \"and\" inside an Any.", "Verdadera cuando se cumplen todas sus Conditions. Agrupa un \"y\" dentro de un Any."),
  [("(has the key and the door is near) or (cheats are on).", "(tiene la llave y está cerca de la puerta) o (los trucos están activados).")],
  [("At the top level: a list of Conditions already means all.", "Arriba de todo: una lista de Conditions ya significa todas.")],
  related=["core.logic.any@1"]),
"core.logic.any@1": N(
  ("True when at least one of its Conditions is true: an \"or\".", "Verdadera cuando se cumple al menos una de sus Conditions: un \"o\"."),
  [("Several ways to win: Enter or the gamepad's A button; hp at 0 or time at 0.", "Varias formas de lograrlo: Enter o el botón A del joystick; hp en 0 o tiempo en 0.")],
  related=["core.logic.all@1", "topic:conditions"]),
"core.logic.is-true@1": N(
  ("True when a value is true: usually a yes/no variable.", "Verdadera cuando un valor es verdadero: casi siempre una variable sí/no."),
  [("Flags: `hasKey`, `gameOver`, `alerted`, `paused`.", "Banderas: `hasKey`, `gameOver`, `alerted`, `paused`.")],
  [("Numbers: use Compare numbers.", "Números: usá Compare numbers.")],
  [("> Invert it (NOT) for \"is false\".", "> Invertila (NOT) para \"es falsa\".")],
  ["core.variables.get@1", "core.compare.number@1"]),
"core.compare.number@1": N(
  ("Compares two numbers: equal, different, less, less or equal, greater, greater or equal.", "Compara dos números: igual, distinto, menor, menor o igual, mayor, mayor o igual."),
  [("Health at zero, enough coins, the right answer number, the last round.", "Vida en cero, monedas suficientes, el número de respuesta correcto, la última ronda.")],
  [("Text: use Compare text.", "Texto: usá Compare text.")],
  related=["core.compare.text@1", "core.variables.get@1"]),
"core.compare.text@1": N(
  ("Compares two texts: equal, different, or *contains*.", "Compara dos textos: igual, distinto, o *contains* (contiene)."),
  [("An answer, a weapon name, a state (\"patrol\", \"chase\").", "Una respuesta, el nombre de un arma, un estado (\"patrol\", \"chase\")."),
   ("What hit me: the Target's name contains \"Laser\".", "Qué me golpeó: el nombre del Target contiene \"Laser\".")],
  related=["core.compare.number@1", "unity.gameobject.name@1"]),
"core.variables.get@1": N(
  ("A variable's current value.", "El valor actual de una variable."),
  [("Show it (Set text), compare it (If), do math with it (Add).", "Mostrarla (Set text), compararla (If), hacer cuentas (Add).")],
  [("Inside On variable change: Run parameter `value` is already the new value.", "Dentro de On variable change: Run parameter `value` ya es el valor nuevo.")],
  related=["core.variables.set@1", "topic:variables"]),
"core.math.add@1": N(("a + b.", "a + b."), [("Count: score + 10, coins + 1, round + 1.", "Contar: puntaje + 10, monedas + 1, ronda + 1.")], related=["core.math.subtract@1", "core.variables.set@1"]),
"core.math.subtract@1": N(("a − b.", "a − b."), [("Take away: lives − 1, hp − damage, time − 1.", "Restar: vidas − 1, hp − daño, tiempo − 1.")], related=["core.math.add@1"]),
"core.math.multiply@1": N(("a × b.", "a × b."), [("Scale: a 0-100 volume × 0.01, speed × level, points × combo.", "Escalar: un volumen de 0 a 100 × 0,01, velocidad × nivel, puntos × combo.")], related=["core.math.add@1"]),
"core.text.concat@1": N(
  ("Joins texts and values into one text.", "Une textos y valores en un solo texto."),
  [("HUD labels: \"Score: \" + score; messages with names.", "Textos del HUD: \"Puntaje: \" + puntaje; mensajes con nombres.")],
  related=["unity.ui.set-text@1", "core.variables.get@1"]),
"core.args.param@1": N(
  ("A value the Trigger handed to this run, by name.", "Un valor que el Trigger le pasó a esta ejecución, por nombre."),
  [("In On variable change: `value` (new) and `previous` (old). \"Lives went from 3 to 2\".", "En On variable change: `value` (nuevo) y `previous` (viejo). \"Las vidas pasaron de 3 a 2\".")],
  related=["core.variables.on-change@1", "term:args"]),
"core.time.now@1": N(
  ("The current time in seconds: game time (follows pause) or real time.", "El tiempo actual en segundos: de juego (respeta la pausa) o real."),
  [("Measure how long something took: save the time at the start, subtract at the end.", "Medir cuánto tardó algo: guardar el tiempo al empezar, restar al final.")],
  related=["core.time.frame@1", "core.math.subtract@1"]),
"core.time.frame@1": N(("The current frame number.", "El número de frame actual."), [("Debugging order: which happened first.", "Depurar el orden: qué pasó primero.")], related=["core.time.now@1"]),
}
