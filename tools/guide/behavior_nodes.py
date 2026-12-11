"""Guide pages of the official Behavior module (written to modules/behavior/unity)."""
from common import *
from core_nodes import N
from core_topics import T

PLAYER = {"object": "#0"}
ROUTE = {"object": "#1"}

def state(name, agent=None): return n("behavior.state.set@1", **({"agent": agent} if agent else {}), state=name)
def on_state(name): return n("behavior.state.on-enter@1", state=name)
def while_in(name, every=None): return n("behavior.state.while-in@1", state=name, **({"every": every} if every else {}))
def sees(tag="Player"): return n("behavior.sense.on-see@1", tag=tag)
def state_is(name): return n("behavior.state.is@1", state=name)
def move_to(target, **extra): return n("behavior.move.to@1", target=target, **extra)

BEHAVIOR_NODES = {
# ---------------------------------------------------------------- states
"behavior.state.set@1": N(
  ("Changes an agent's state. States are names you choose (patrol, chase, search); the agent's Events react to them.", "Cambia el estado de un agente. Los estados son nombres que elegís vos (patrol, chase, search); los Events del agente reaccionan a ellos."),
  [("Switching what an enemy does: it saw the player (chase), lost them (search), heard something (investigate).", "Cambiar lo que hace un enemigo: vio al jugador (chase), lo perdió (search), escuchó algo (investigate)."),
   ("Any character with moods or phases: a shopkeeper that is open or closed, a boss with three phases.", "Cualquier personaje con humores o fases: un vendedor que está abierto o cerrado, un jefe con tres fases.")],
  tips=[("> Leaving a state **stops the runs its Triggers started** (When a state starts, While in state). That is what makes states tidy: a patrol never keeps walking after the chase begins.", "> Salir de un estado **corta las ejecuciones que empezaron sus Triggers** (When a state starts, While in state). Eso es lo que ordena los estados: una patrulla nunca sigue caminando cuando empieza la persecución."),
        ("> If the agent is already in that state nothing happens and the step finishes as not done. Turn on *Restart if already in it* to start it again.", "> Si el agente ya está en ese estado no pasa nada y el paso termina como no cumplido. Prendé *Restart if already in it* para empezarlo de nuevo.")],
  related=["behavior.state.on-enter@1", "behavior.state.while-in@1", "behavior.state.is@1", "topic:agent-states", "demo:night-watch"],
  examples=[ex(("Chase what you see", "Perseguir lo que ves"), ("On a guard. Seeing the player starts the chase.", "En un guardia. Ver al jugador empieza la persecución."),
     ev(("Spot the player", "Ver al jugador"), [sees()], [state("chase")]))]),
"behavior.state.back@1": N(
  ("Changes an agent back to the state it was in before.", "Vuelve un agente al estado en el que estaba antes."),
  [("Interruptions: a guard that hears a noise, looks around, and goes back to whatever it was doing.", "Interrupciones: un guardia que escucha un ruido, mira alrededor y vuelve a lo que estaba haciendo.")],
  related=["behavior.state.set@1"]),
"behavior.state.is@1": N(
  ("True when an agent is in a state.", "Verdadera cuando un agente está en un estado."),
  [("Reacting differently by state: a noise matters while patrolling, not while chasing.", "Reaccionar distinto según el estado: un ruido importa mientras patrulla, no mientras persigue."),
   ("Checking another agent: is the alarm guard already alert?", "Mirar a otro agente: ¿el guardia de la alarma ya está alerta?")],
  related=["behavior.state.current@1", "behavior.state.set@1"]),
"behavior.state.current@1": N(
  ("The name of the state an agent is in.", "El nombre del estado en el que está un agente."),
  [("Showing it on screen while you test, or saving it in a variable.", "Mostrarlo en pantalla mientras probás, o guardarlo en una variable.")],
  tips=[("> The **Strand Agent** component can show it above the agent while playing (*Show State*).", "> El componente **Strand Agent** lo puede mostrar arriba del agente mientras se juega (*Show State*).")],
  related=["behavior.state.is@1"]),
"behavior.state.seconds@1": N(
  ("How many seconds an agent has been in its current state.", "Cuántos segundos lleva un agente en su estado actual."),
  [("Giving up after a while: search for 8 seconds, then go back to patrolling.", "Rendirse después de un rato: buscar 8 segundos y volver a patrullar.")],
  related=["behavior.state.while-in@1", "core.compare.number@1"]),
"behavior.state.on-enter@1": N(
  ("Fires on the agent's own Events when it enters a state. Everything this run does belongs to the state: it stops when the state ends.", "Se dispara en los Events del propio agente cuando entra en un estado. Todo lo que hace esta ejecución es del estado: se corta cuando el estado termina."),
  [("What a state does from its start: walk the patrol route, run to the last place the player was seen, play an alarm.", "Lo que hace un estado desde que empieza: recorrer la ruta de patrulla, correr al último lugar donde vio al jugador, sonar una alarma.")],
  [("Things that must finish even if the state ends quickly (a sound, a score): put them in When a state ends, or in an Event without a state Trigger.", "Cosas que tienen que terminar aunque el estado dure poco (un sonido, un puntaje): ponelas en When a state ends, o en un Event sin Trigger de estado.")],
  tips=[("> Empty *state* means any state. Args: `state` and `previous`.", "> *state* vacío significa cualquier estado. Args: `state` y `previous`.")],
  related=["behavior.state.on-exit@1", "behavior.state.while-in@1", "topic:agent-states"],
  examples=[ex(("Patrol", "Patrullar"), ("On a guard with a Strand Agent that starts in patrol. The route is an object whose children are the stops.", "En un guardia con un Strand Agent que arranca en patrol. La ruta es un objeto cuyos hijos son las paradas."),
     ev(("Patrol", "Patrullar"), [on_state("patrol")], [n("behavior.move.patrol@1", route=ROUTE, speed=2.5, wait=1)]))]),
"behavior.state.on-exit@1": N(
  ("Fires on the agent's own Events when it leaves a state, after the state's runs stopped.", "Se dispara en los Events del propio agente cuando sale de un estado, después de que se cortaron sus ejecuciones."),
  [("Cleaning up: turn off the alarm light, put the weapon away, stop a sound.", "Ordenar: apagar la luz de alarma, guardar el arma, cortar un sonido.")],
  tips=[("> Args: `state` (the one that ended) and `next`.", "> Args: `state` (el que terminó) y `next`.")],
  related=["behavior.state.on-enter@1"]),
"behavior.state.while-in@1": N(
  ("Fires again and again while the agent is in a state: every frame, or every few seconds. Its runs stop when the state ends.", "Se dispara una y otra vez mientras el agente está en un estado: cada cuadro, o cada tantos segundos. Sus ejecuciones se cortan cuando termina el estado."),
  [("Checks that decide when to leave a state: \"while chasing, if I can't see the player for 3 seconds, search\".", "Chequeos que deciden cuándo salir de un estado: \"mientras persigo, si no veo al jugador por 3 segundos, buscar\"."),
   ("Something that repeats during the state: a sentry that turns every 4 seconds.", "Algo que se repite durante el estado: un centinela que gira cada 4 segundos.")],
  tips=[("> With the default reentry (*ignore*) a run that is still going is left alone, so a long Instruction (a chase) is not restarted every frame.", "> Con el reingreso por defecto (*ignore*) una ejecución que sigue andando no se toca, así que una Instruction larga (una persecución) no se reinicia en cada cuadro.")],
  related=["behavior.state.on-enter@1", "behavior.state.seconds@1", "core.lifecycle.on-tick@1"],
  examples=[ex(("Give up the search", "Dejar de buscar"), ("On a guard: after 8 seconds searching, back to the patrol.", "En un guardia: después de 8 segundos buscando, vuelve a la patrulla."),
     ev(("Search time", "Tiempo de búsqueda"), [while_in("search", 0.5)], [iff([cmp(sig("behavior.state.seconds@1"), "ge", 8)], [state("patrol")])]))]),
# ---------------------------------------------------------------- senses
"behavior.sense.can-see@1": N(
  ("True when the agent sees the target: close enough, inside its field of view, and with nothing in between.", "Verdadera cuando el agente ve al objetivo: lo bastante cerca, dentro de su campo de visión y sin nada en el medio."),
  [("Checking now, inside other logic: \"if I can see the player, shoot\".", "Chequear en el momento, dentro de otra lógica: \"si veo al jugador, disparo\".")],
  [("Waiting until something comes into view: When it sees is simpler and checks every frame for you.", "Esperar a que algo aparezca a la vista: When it sees es más simple y chequea cada cuadro por vos.")],
  tips=[("> *Range* and *Field of view* at 0 use the agent's own sight (**Strand Agent**: 15 m and 120° by default). Walls are colliders that are not triggers.", "> *Range* y *Field of view* en 0 usan la vista del agente (**Strand Agent**: 15 m y 120° por defecto). Las paredes son colliders que no son trigger."),
        ("> Seeing something also remembers where: Last seen position.", "> Ver algo también recuerda dónde: Last seen position.")],
  related=["behavior.sense.on-see@1", "behavior.sense.last-seen@1", "topic:senses-and-moving"]),
"behavior.sense.is-near@1": N(
  ("True when the target is within a distance of the agent, whether it sees it or not.", "Verdadera cuando el objetivo está a menos de cierta distancia del agente, lo vea o no."),
  [("Catching: \"if the player is within 1.2 m, caught\". Feeling someone behind you. Hens that flee when you get close.", "Atrapar: \"si el jugador está a menos de 1.2 m, atrapado\". Sentir a alguien atrás. Gallinas que huyen cuando te acercás.")],
  related=["behavior.sense.distance@1", "behavior.sense.can-see@1"]),
"behavior.sense.distance@1": N(
  ("The distance between two objects, in meters.", "La distancia entre dos objetos, en metros."),
  [("Scores in Do the best option (the closer the player, the better fleeing looks), volume by distance, warnings.", "Puntajes en Do the best option (cuanto más cerca el jugador, mejor parece huir), volumen según distancia, avisos.")],
  related=["behavior.sense.is-near@1", "behavior.decide.option@1"]),
"behavior.sense.last-seen@1": N(
  ("Where the agent last saw the target. Before it ever saw it, the agent's own position.", "Dónde vio el agente al objetivo por última vez. Antes de verlo, la posición del propio agente."),
  [("Searching: walk to where the player was last seen and look around.", "Buscar: caminar hasta donde vio al jugador por última vez y mirar alrededor.")],
  related=["behavior.move.to-position@1", "behavior.sense.on-lose-sight@1"],
  examples=[ex(("Search where they were", "Buscar donde estaba"), ("On a guard, in its search state.", "En un guardia, en su estado de búsqueda."),
     ev(("Search", "Buscar"), [on_state("search")], [n("behavior.move.to-position@1", position=sig("behavior.sense.last-seen@1", target=PLAYER), speed=3),
                                                        n("unity.transform.rotate-by@1", angles=[0, 360, 0], duration=3), state("patrol")]))]),
"behavior.sense.last-heard@1": N(
  ("Where the agent last heard a noise. Before it ever heard one, the agent's own position.", "Dónde escuchó el agente un ruido por última vez. Antes de escuchar alguno, la posición del propio agente."),
  [("Investigating: walk to the noise and look around.", "Investigar: caminar hasta el ruido y mirar alrededor.")],
  related=["behavior.sense.on-hear@1", "behavior.move.to-position@1"]),
"behavior.sense.make-noise@1": N(
  ("Makes a noise that agents nearby hear: their When it hears Triggers fire, with the source as Target.", "Hace un ruido que escuchan los agentes cercanos: se disparan sus Triggers When it hears, con la fuente como Target."),
  [("Footsteps, a whistle to lure a guard, a stone that lands, a hen that clucks, an alarm bell.", "Pasos, un silbido para atraer a un guardia, una piedra que cae, una gallina que cacarea, una campana de alarma.")],
  tips=[("> Each agent's *Hearing* (Strand Agent) multiplies the radius. The source does not hear itself. The step finishes as not done when nobody heard it.", "> El *Hearing* de cada agente (Strand Agent) multiplica el radio. La fuente no se escucha a sí misma. El paso termina como no cumplido si nadie lo escuchó.")],
  related=["behavior.sense.on-hear@1", "behavior.sense.last-heard@1"],
  examples=[ex(("Whistle", "Silbar"), ("On the player.", "En el jugador."),
     ev(("Whistle", "Silbar"), [on_press("<Keyboard>/q")], [n("behavior.sense.make-noise@1", radius=14, kind="whistle")]))]),
"behavior.sense.on-see@1": N(
  ("Fires when an object with a tag comes into the agent's view. Target is that object.", "Se dispara cuando un objeto con un tag entra en la vista del agente. Target es ese objeto."),
  [("Spotting the player, noticing a dropped item, a camera that sees an intruder.", "Ver al jugador, notar un objeto tirado, una cámara que ve a un intruso.")],
  tips=[("> Checked every frame, it fires once each time the object appears; When it loses sight fires when it goes.", "> Se chequea cada cuadro y se dispara una vez cada vez que el objeto aparece; When it loses sight se dispara cuando se va.")],
  related=["behavior.sense.on-lose-sight@1", "behavior.sense.can-see@1", "demo:night-watch"]),
"behavior.sense.on-lose-sight@1": N(
  ("Fires when an object with a tag that the agent saw goes out of view: hidden, too far, or gone. Target is that object.", "Se dispara cuando un objeto con un tag que el agente veía sale de la vista: escondido, muy lejos o desaparecido. Target es ese objeto."),
  [("Switching from chasing to searching.", "Pasar de perseguir a buscar.")],
  tips=[("> Arg `position`: where it last saw it.", "> Arg `position`: dónde lo vio por última vez.")],
  related=["behavior.sense.on-see@1", "behavior.sense.last-seen@1"]),
"behavior.sense.on-hear@1": N(
  ("Fires when the agent hears a noise (Make a noise). Target is the object that made it.", "Se dispara cuando el agente escucha un ruido (Make a noise). Target es el objeto que lo hizo."),
  [("Investigating noises, waking up, running away from a gunshot.", "Investigar ruidos, despertarse, escaparse de un disparo.")],
  tips=[("> *Kind* filters noises (only whistle); empty hears all. Args: `kind`, `position`, `distance`.", "> *Kind* filtra los ruidos (solo whistle); vacío escucha todos. Args: `kind`, `position`, `distance`.")],
  related=["behavior.sense.make-noise@1", "behavior.sense.last-heard@1"],
  examples=[ex(("Investigate", "Investigar"), ("On a guard. A noise only matters while patrolling.", "En un guardia. Un ruido solo importa mientras patrulla."),
     ev(("Hear", "Escuchar"), [n("behavior.sense.on-hear@1")], [iff([state_is("patrol")], [state("investigate")])]))]),
# ---------------------------------------------------------------- movement
"behavior.move.to@1": N(
  ("Walks an agent to an object and waits until it gets there. If the object moves, the agent follows it: that is a chase.", "Hace caminar a un agente hasta un objeto y espera a que llegue. Si el objeto se mueve, el agente lo sigue: eso es una persecución."),
  [("Chasing the player, going to a door, following a leader.", "Perseguir al jugador, ir hasta una puerta, seguir a un líder.")],
  tips=[("> With a **NavMesh Agent** on a baked NavMesh it walks around obstacles. Without one it walks straight, sliding along walls with a **Character Controller**.", "> Con un **NavMesh Agent** sobre un NavMesh horneado, esquiva obstáculos. Sin eso camina derecho, deslizándose por las paredes con un **Character Controller**."),
        ("> It finishes as not done when it gets stuck for 2 seconds, cannot get there, or the target disappears: Try in order can then try something else.", "> Termina como no cumplido si se traba 2 segundos, no puede llegar o el objetivo desaparece: Try in order puede probar otra cosa.")],
  related=["behavior.move.to-position@1", "behavior.move.stop@1", "topic:senses-and-moving"],
  examples=[ex(("Chase and catch", "Perseguir y atrapar"), ("On a guard, in its chase state.", "En un guardia, en su estado de persecución."),
     ev(("Chase", "Perseguir"), [on_state("chase")], [move_to(PLAYER, speed=4.5, stop=1.2), msg(("Caught!", "¡Atrapado!"), 2)]))]),
"behavior.move.to-position@1": N(
  ("Walks an agent to a point and waits until it gets there.", "Hace caminar a un agente hasta un punto y espera a que llegue."),
  [("Going to where something was seen or heard (Last seen position, Last heard position), or to a point from a variable.", "Ir a donde se vio o escuchó algo (Last seen position, Last heard position), o a un punto de una variable.")],
  related=["behavior.sense.last-seen@1", "behavior.sense.last-heard@1", "behavior.move.to@1"]),
"behavior.move.flee@1": N(
  ("Runs an agent away from a threat until it is far enough.", "Hace correr a un agente lejos de una amenaza hasta que esté lo bastante lejos."),
  [("Animals that run from the player, a thief escaping, a wounded enemy retreating.", "Animales que se escapan del jugador, un ladrón que huye, un enemigo herido que se retira.")],
  tips=[("> Cornered (stuck for 2 seconds), it finishes as not done.", "> Si queda acorralado (trabado 2 segundos), termina como no cumplido.")],
  related=["behavior.sense.is-near@1", "behavior.decide.best@1"]),
"behavior.move.patrol@1": N(
  ("Walks an agent along a route, stop after stop, waiting at each one. The route is an object whose children are the stops, in order.", "Hace caminar a un agente por una ruta, parada tras parada, esperando en cada una. La ruta es un objeto cuyos hijos son las paradas, en orden."),
  [("Guards, workers that walk between places, a boat going around an island.", "Guardias, trabajadores que van de un lugar a otro, un barco que da vueltas a una isla.")],
  tips=[("> It starts at the stop nearest to the agent, so after a chase it picks up the route where it is. Add **Strand Route** to the route object to see it in the Scene view.", "> Empieza por la parada más cercana al agente, así que después de una persecución retoma la ruta desde donde está. Agregá **Strand Route** al objeto de la ruta para verla en la vista Scene."),
        ("> *In a loop* and *back and forth* go on until the run stops, usually when the state ends.", "> *In a loop* y *back and forth* siguen hasta que se corta la ejecución, normalmente cuando termina el estado.")],
  related=["behavior.state.on-enter@1", "behavior.move.wander@1", "demo:night-watch"]),
"behavior.move.wander@1": N(
  ("Walks an agent to random points around where it started, resting between walks.", "Hace caminar a un agente a puntos al azar alrededor de donde empezó, descansando entre caminata y caminata."),
  [("Animals in a pen, villagers in a square, an idle guard.", "Animales en un corral, aldeanos en una plaza, un guardia sin nada que hacer.")],
  tips=[("> *For (seconds)* ends it after a while, so a loop can decide again; 0 wanders until the run stops.", "> *For (seconds)* lo termina después de un rato, así un loop puede decidir de nuevo; 0 deambula hasta que se corta la ejecución.")],
  related=["behavior.move.patrol@1", "behavior.decide.best@1"]),
"behavior.move.face@1": N(
  ("Stops an agent and turns it to face an object.", "Frena a un agente y lo gira para que mire a un objeto."),
  [("Looking at the player before talking or shooting, turning toward a noise.", "Mirar al jugador antes de hablar o disparar, girar hacia un ruido.")],
  related=["behavior.move.stop@1"]),
"behavior.move.stop@1": N(
  ("Stops an agent where it is. The movement it was following finishes as not done.", "Frena a un agente donde está. El movimiento que seguía termina como no cumplido."),
  [("Freezing enemies during a conversation or a cutscene.", "Congelar enemigos durante una conversación o una escena.")],
  related=["behavior.move.is-moving@1"]),
"behavior.move.is-moving@1": N(
  ("True while an agent follows a movement Instruction, including the rests of Patrol and Wander.", "Verdadera mientras un agente sigue una Instruction de movimiento, incluidos los descansos de Patrol y Wander."),
  [("Playing a walking animation or footsteps only while it moves.", "Reproducir una animación de caminar o pasos solo mientras se mueve.")],
  related=["behavior.move.stop@1"]),
# ---------------------------------------------------------------- decisions
"behavior.decide.best@1": N(
  ("Picks the best of the Options inside it, by score, among those whose Conditions are true, and runs it.", "Elige la mejor de las Options que tiene adentro, por puntaje, entre las que cumplen sus Conditions, y la corre."),
  [("Characters that weigh their needs: eat when hungry, flee when the player is close, wander otherwise.", "Personajes que sopesan sus necesidades: comer si tienen hambre, huir si el jugador está cerca, deambular si no.")],
  tips=[("> Scores can be Signals: a variable (hunger), a distance, a calculation. Put it in a loop (or a While in state Event) so the agent decides again after each option.", "> Los puntajes pueden ser Signals: una variable (hambre), una distancia, una cuenta. Ponelo en un loop (o en un Event con While in state) para que el agente decida de nuevo después de cada opción.")],
  related=["behavior.decide.option@1", "behavior.decide.first@1", "topic:agent-decisions", "demo:night-watch"],
  examples=[ex(("A hen", "Una gallina"), ("On a hen: it flees from a close player, and wanders otherwise.", "En una gallina: huye si el jugador está cerca, y si no, deambula."),
     ev(("Live", "Vivir"), [on_start()], [while_(None, [n("behavior.decide.best@1", options=[
        n("behavior.decide.option@1", name="flee", score=10, when=[n("behavior.sense.is-near@1", target=PLAYER, distance=4)],
          then=[n("behavior.move.flee@1", threat=PLAYER, distance=7)]),
        n("behavior.decide.option@1", name="wander", score=1, then=[n("behavior.move.wander@1", radius=3, seconds=2)])])])]))]),
"behavior.decide.option@1": N(
  ("One choice of Do the best option: a name, a score, when it is possible and what it does.", "Una opción de Do the best option: un nombre, un puntaje, cuándo es posible y qué hace."),
  [("Each thing an agent could do right now.", "Cada cosa que un agente podría hacer ahora.")],
  tips=[("> Outside Do the best option it works like an If, and finishes as not done when its Conditions are false, so Try in order skips it.", "> Fuera de Do the best option funciona como un If, y termina como no cumplida cuando sus Conditions son falsas, así que Try in order la saltea.")],
  related=["behavior.decide.best@1", "behavior.decide.first@1"]),
"behavior.decide.first@1": N(
  ("Tries the Instructions inside it one after the other and stops at the first one that works.", "Prueba las Instructions que tiene adentro una tras otra y se queda con la primera que funciona."),
  [("Fallbacks: chase; if that fails, search; if that fails, go home.", "Planes de respaldo: perseguir; si falla, buscar; si falla, volver a casa.")],
  tips=[("> \"Works\" means it finished as done: a movement that got stuck, a Remove item without enough items, or an Option whose Conditions are false count as not done.", "> \"Funciona\" quiere decir que terminó como cumplida: un movimiento que se trabó, un Remove item sin suficientes ítems o una Option con Conditions falsas cuentan como no cumplidos.")],
  related=["behavior.decide.option@1", "behavior.decide.best@1", "topic:agent-decisions"]),
"behavior.decide.last@1": N(
  ("The name of the option Do the best option last picked for the agent.", "El nombre de la opción que Do the best option eligió por última vez para el agente."),
  [("Showing what the agent is thinking while you test, or avoiding doing the same thing twice in a row.", "Mostrar qué está pensando el agente mientras probás, o evitar que haga lo mismo dos veces seguidas.")],
  related=["behavior.decide.best@1"]),
}

def topic(id_, title, icon, order, summary, body, related): return T(id_, title, icon, order, summary, body, related=related)

BEHAVIOR_TOPICS = [
topic("agent-states", ("States without a graph", "Estados sin grafo"), "workflow", 43,
  ("An agent's state is a name; its Events react to it. Changing state stops what the old state was doing.", "El estado de un agente es un nombre; sus Events reaccionan a él. Cambiar de estado corta lo que hacía el estado anterior."),
  [("## A state is a few Events", "## Un estado son unos pocos Events"),
   ("Put Events on the agent with [[behavior.state.on-enter@1|When a state starts]] (what the state does), [[behavior.state.while-in@1|While in state]] (checks that repeat) and [[behavior.state.on-exit@1|When a state ends]] (cleaning up). Any Instruction works inside them.",
    "Poné Events en el agente con [[behavior.state.on-enter@1|When a state starts]] (lo que hace el estado), [[behavior.state.while-in@1|While in state]] (chequeos que se repiten) y [[behavior.state.on-exit@1|When a state ends]] (ordenar). Adentro sirve cualquier Instruction."),
   ("## Changing state", "## Cambiar de estado"),
   ("[[behavior.state.set@1|Change state]] from anywhere: a sight Trigger, a noise, a timer, another agent. The runs the old state started stop at once, so a patrol never keeps walking during a chase.",
    "[[behavior.state.set@1|Change state]] desde cualquier lado: un Trigger de vista, un ruido, un temporizador, otro agente. Las ejecuciones que empezó el estado anterior se cortan en el acto, así que una patrulla nunca sigue caminando durante una persecución."),
   ("## The Strand Agent component", "## El componente Strand Agent"),
   ("Optional: the state it starts in, its sight (range, field of view, eye height) and hearing, and *Show State* to see the state above it while playing. Select it while playing to see what it saw and heard.",
    "Opcional: el estado con el que arranca, su vista (alcance, campo de visión, altura de los ojos) y su oído, y *Show State* para ver el estado arriba mientras se juega. Seleccionalo mientras jugás para ver qué vio y qué escuchó."),
   ("> A guard needs about four states: patrol, investigate, chase and search. The Night Watch demo has them all.", "> A un guardia le alcanzan unos cuatro estados: patrol, investigate, chase y search. La demo The Night Watch los tiene todos.")],
  ["behavior.state.set@1", "behavior.state.on-enter@1", "demo:night-watch"]),
topic("senses-and-moving", ("Seeing, hearing and walking", "Ver, oír y caminar"), "eye", 44,
  ("Agents see tagged objects, hear noises and walk with the NavMesh or a Character Controller.", "Los agentes ven objetos con tag, oyen ruidos y caminan con el NavMesh o un Character Controller."),
  [("## Sight", "## Vista"),
   ("[[behavior.sense.on-see@1|When it sees]] and [[behavior.sense.on-lose-sight@1|When it loses sight]] watch objects with a tag (Player). [[behavior.sense.can-see@1|Can see]] asks right now. Walls are colliders that are not triggers; the agent remembers where it last saw things ([[behavior.sense.last-seen@1|Last seen position]]).",
    "[[behavior.sense.on-see@1|When it sees]] y [[behavior.sense.on-lose-sight@1|When it loses sight]] vigilan objetos con un tag (Player). [[behavior.sense.can-see@1|Can see]] pregunta en el momento. Las paredes son colliders que no son trigger; el agente recuerda dónde vio las cosas por última vez ([[behavior.sense.last-seen@1|Last seen position]])."),
   ("## Hearing", "## Oído"),
   ("[[behavior.sense.make-noise@1|Make a noise]] reaches agents within its radius: their [[behavior.sense.on-hear@1|When it hears]] fires and they remember where ([[behavior.sense.last-heard@1|Last heard position]]).",
    "[[behavior.sense.make-noise@1|Make a noise]] llega a los agentes dentro de su radio: se dispara su [[behavior.sense.on-hear@1|When it hears]] y recuerdan dónde fue ([[behavior.sense.last-heard@1|Last heard position]])."),
   ("## Walking", "## Caminar"),
   ("[[behavior.move.to@1|Move to]], [[behavior.move.patrol@1|Patrol]], [[behavior.move.wander@1|Wander]] and [[behavior.move.flee@1|Flee from]] wait until they finish. An agent follows one movement at a time: the newest wins. With a **NavMesh Agent** on a baked NavMesh it goes around obstacles; otherwise it walks straight and a **Character Controller** slides it along walls.",
    "[[behavior.move.to@1|Move to]], [[behavior.move.patrol@1|Patrol]], [[behavior.move.wander@1|Wander]] y [[behavior.move.flee@1|Flee from]] esperan hasta terminar. Un agente sigue un solo movimiento a la vez: gana el más nuevo. Con un **NavMesh Agent** sobre un NavMesh horneado esquiva obstáculos; si no, camina derecho y un **Character Controller** lo desliza por las paredes."),
   ("> A movement that gets stuck for 2 seconds gives up and finishes as not done.", "> Un movimiento que se traba 2 segundos se rinde y termina como no cumplido.")],
  ["behavior.sense.on-see@1", "behavior.move.to@1", "demo:night-watch"]),
topic("agent-decisions", ("Decisions", "Decisiones"), "brain", 45,
  ("Do the best option scores choices; Try in order falls back until something works.", "Do the best option le pone puntaje a las opciones; Try in order prueba planes de respaldo hasta que algo funciona."),
  [("## Scores", "## Puntajes"),
   ("[[behavior.decide.best@1|Do the best option]] holds [[behavior.decide.option@1|Options]]. Each one has Conditions (is it possible?) and a score (how good is it now?). The best possible one runs. Scores can be Signals, so needs and distances change the choice as the game goes.",
    "[[behavior.decide.best@1|Do the best option]] tiene [[behavior.decide.option@1|Options]] adentro. Cada una tiene Conditions (¿se puede?) y un puntaje (¿qué tan buena es ahora?). Corre la mejor posible. Los puntajes pueden ser Signals, así que las necesidades y las distancias cambian la elección a medida que avanza el juego."),
   ("## Fallbacks", "## Planes de respaldo"),
   ("[[behavior.decide.first@1|Try in order]] runs its Instructions one at a time until one finishes as done: chase, else search, else go home.",
    "[[behavior.decide.first@1|Try in order]] corre sus Instructions de a una hasta que una termina como cumplida: perseguir, si no buscar, si no volver a casa."),
   ("> Combine them with states: states say what the agent is doing, decisions choose how.", "> Combinalos con estados: los estados dicen qué está haciendo el agente, las decisiones eligen cómo.")],
  ["behavior.decide.best@1", "behavior.decide.first@1", "demo:night-watch"]),
]
