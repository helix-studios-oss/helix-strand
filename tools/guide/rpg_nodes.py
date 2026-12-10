"""Guide pages of the official modules Inventory, Quest and Dialogue (written to modules/<id>/unity)."""
from common import *
from core_nodes import N
from core_topics import T

PLAYER = {"object": "#0"}

def say(text, speaker=None):
    p = {}
    if speaker: p["speaker"] = speaker
    p["text"] = text
    return n("dialogue.line.say@1", **p)
def option(text, then, **extra): return n("dialogue.choice.option@1", text=text, **extra, then=then)
def choice(*options): return n("dialogue.choice.menu@1", options=list(options))

# ---------------------------------------------------------------- Inventory
INVENTORY_NODES = {
"inventory.item.add@1": N(
  ("Puts items in a bag. Bags belong to objects: the player's backpack, a chest, a shop.", "Pone ítems en una bolsa. Las bolsas son de los objetos: la mochila del jugador, un cofre, una tienda."),
  [("Pickups, rewards, crafting results, buying.", "Objetos que se juntan, recompensas, lo que sale de fabricar, comprar.")],
  [("Moving items that already exist from one bag to another: Move item, or Move all for a whole chest.", "Pasar ítems que ya existen de una bolsa a otra: Move item, o Move all para un cofre entero.")],
  [("> When the bag is full, what does not fit is not added and the step finishes as not done, so an If after it can tell. Check *Bag is full* first when it matters.", "> Si la bolsa está llena, lo que no entra no se agrega y el paso termina como no cumplido, así que un If después lo puede ver. Fijate antes con *Bag is full* cuando importa."),
   ("> Items are named by id (`potion`). Make them with **Assets > Create > Strand > Item** and keep them in a Resources folder.", "> Los ítems se nombran por id (`potion`). Se crean con **Assets > Create > Strand > Item** y van en una carpeta Resources.")],
  ["inventory.item.remove@1", "inventory.item.move@1", "inventory.item.on-added@1", "topic:items-and-bags"],
  examples=[ex(("Pick up a coin", "Juntar una moneda"), ("On a coin with a trigger collider. The player is the Target.", "En una moneda con un trigger collider. El jugador es el Target."),
     ev(("Pick up", "Juntar"), [on_enter("Player")], [n("inventory.item.add@1", item="coin", amount=1, bag={"object": "target"}),
                                                       n("unity.gameobject.set-active@1", active=False)]))]),
"inventory.item.remove@1": N(
  ("Takes items out of a bag. If the bag has fewer than asked, nothing is taken and the step finishes as not done.", "Saca ítems de una bolsa. Si la bolsa tiene menos de lo pedido, no saca nada y el paso termina como no cumplido."),
  [("Paying, handing in quest items, spending ammo or keys.", "Pagar, entregar ítems de una misión, gastar munición o llaves.")],
  [("Not sure the player has them? Ask first with Has item.", "¿No estás seguro de que los tenga? Preguntá antes con Has item.")],
  related=["inventory.item.has@1", "inventory.item.add@1", "inventory.item.on-removed@1"]),
"inventory.item.use@1": N(
  ("Uses one item of a bag: takes it away if it is consumed on use, then fires *When an item is used*.", "Usa un ítem de una bolsa: lo saca si se consume al usarlo y después dispara *When an item is used*."),
  [("A quick-use key for potions, eating food from a hotbar.", "Una tecla rápida para pociones, comer algo de la barra rápida.")],
  [("What an item does goes in the Event with *When an item is used*, not here.", "Lo que hace el ítem va en el Event con *When an item is used*, no acá.")],
  [("> Clicking an item in the inventory window uses it too.", "> Hacer click en un ítem de la ventana de inventario también lo usa.")],
  ["inventory.item.on-used@1"]),
"inventory.item.move@1": N(
  ("Moves some items from one bag to another. Moves what fits and leaves the rest.", "Mueve ítems de una bolsa a otra. Mueve lo que entra y deja el resto."),
  [("Giving an item to a character, storing things in a chest, a shop that sells one item.", "Darle un ítem a un personaje, guardar cosas en un cofre, una tienda que vende un ítem.")],
  related=["inventory.bag.move-all@1", "inventory.item.add@1"]),
"inventory.bag.move-all@1": N(
  ("Moves everything from one bag to another, as long as it fits.", "Mueve todo de una bolsa a otra, mientras entre."),
  [("Looting a chest or a fallen enemy in one go.", "Saquear un cofre o un enemigo caído de una sola vez.")],
  related=["inventory.item.move@1", "inventory.bag.is-empty@1", "demo:mushroom-gate"]),
"inventory.bag.clear@1": N(
  ("Empties a bag. No Triggers fire.", "Vacía una bolsa. No se dispara ningún Trigger."),
  [("Starting a new game, a trap that steals everything, a shop restocking.", "Empezar una partida nueva, una trampa que roba todo, una tienda que se repone.")],
  related=["inventory.item.remove@1"]),
"inventory.ui.open@1": N(
  ("Opens the inventory window with the items of a bag. Clicking an item uses it.", "Abre la ventana de inventario con los ítems de una bolsa. Hacer click en un ítem lo usa."),
  [("Showing the backpack, letting the player look inside a chest.", "Mostrar la mochila, dejar que el jugador mire dentro de un cofre.")],
  [("One key that opens and closes it: Toggle inventory.", "Una tecla que abre y cierra: Toggle inventory.")],
  [("> *and wait* keeps the run going only after the player closes the window.", "> *and wait* hace que la ejecución siga recién cuando el jugador cierra la ventana.")],
  ["inventory.ui.toggle@1", "inventory.ui.close@1"]),
"inventory.ui.close@1": N(("Closes the inventory window.", "Cierra la ventana de inventario."),
  [("When a conversation starts or the player gets hit.", "Cuando empieza una conversación o al jugador le pegan.")], related=["inventory.ui.open@1"]),
"inventory.ui.toggle@1": N(("Opens the inventory window, or closes it when it is open.", "Abre la ventana de inventario, o la cierra si está abierta."),
  [("The backpack key: I or Tab.", "La tecla de la mochila: I o Tab.")], related=["inventory.ui.open@1"],
  examples=[ex(("Backpack key", "Tecla de mochila"), ("On the player, who has a Strand Inventory.", "En el jugador, que tiene un Strand Inventory."),
     ev(("Backpack", "Mochila"), [on_press("<Keyboard>/i|<Keyboard>/tab")], [n("inventory.ui.toggle@1", title="Backpack")]))]),
"inventory.item.has@1": N(("True when a bag has at least that many of an item.", "Verdadera cuando una bolsa tiene por lo menos esa cantidad de un ítem."),
  [("Doors that need a key, crafting that needs materials, a guard that wants three mushrooms.", "Puertas que piden una llave, fabricar con materiales, un guardia que quiere tres hongos.")],
  related=["inventory.item.count@1", "inventory.item.remove@1"]),
"inventory.bag.is-full@1": N(("True when every slot of a bag is taken.", "Verdadera cuando todos los lugares de una bolsa están ocupados."),
  [("Telling the player before a pickup is lost.", "Avisarle al jugador antes de que se pierda un objeto.")], related=["inventory.item.add@1"]),
"inventory.bag.is-empty@1": N(("True when a bag has nothing.", "Verdadera cuando una bolsa no tiene nada."),
  [("An empty chest says so instead of opening again.", "Un cofre vacío lo dice en vez de abrirse de nuevo.")], related=["inventory.bag.move-all@1"]),
"inventory.ui.is-open@1": N(("True while the inventory window is open.", "Verdadera mientras la ventana de inventario está abierta."),
  [("Stop walking or shooting while the player looks at the backpack.", "Dejar de caminar o disparar mientras el jugador mira la mochila.")], related=["inventory.ui.toggle@1"]),
"inventory.item.count@1": N(("How many of an item a bag has.", "Cuántos de un ítem tiene una bolsa."),
  [("\"You still need 2 more\", ammo on the screen, prices that depend on what you carry.", "\"Te faltan 2\", la munición en pantalla, precios que dependen de lo que llevás.")], related=["inventory.item.has@1"]),
"inventory.bag.total@1": N(("How many items a bag has in all, adding every stack.", "Cuántos ítems tiene una bolsa en total, sumando todas las pilas."),
  [("Weight limits, \"your backpack has 12 things\".", "Límites de peso, \"tu mochila tiene 12 cosas\".")], related=["inventory.item.count@1"]),
"inventory.item.name@1": N(("The name of an item, as players read it.", "El nombre de un ítem, como lo leen los jugadores."),
  [("Messages: \"You found a Healing Potion\".", "Mensajes: \"Encontraste una Poción de curación\".")], related=["inventory.item.property@1"]),
"inventory.item.property@1": N(("A value from an item's properties: price, heal, damage.", "Un valor de las propiedades de un ítem: precio, curación, daño."),
  [("One Event for every potion: heal by the potion's own *heal* property.", "Un Event para todas las pociones: curar según la propiedad *heal* de cada una.")],
  [("> Add properties in the item asset, under Properties.", "> Las propiedades se agregan en el asset del ítem, en Properties.")], related=["inventory.item.on-used@1"]),
"inventory.item.on-added@1": N(("Fires when items go into a bag. The bag's owner is the Target; *item* and *amount* come as params.", "Se dispara cuando entran ítems a una bolsa. El dueño de la bolsa es el Target; *item* y *amount* vienen como params."),
  [("A sound or a message for every pickup, quest progress when the right item arrives.", "Un sonido o un mensaje por cada objeto, avanzar una misión cuando llega el ítem justo.")],
  [("> Leave the item empty to hear about any item.", "> Dejá el ítem vacío para enterarte de cualquier ítem.")], related=["inventory.item.add@1", "core.args.param@1"]),
"inventory.item.on-removed@1": N(("Fires when items leave a bag.", "Se dispara cuando salen ítems de una bolsa."),
  [("Updating a counter on screen, a shopkeeper that thanks you.", "Actualizar un contador en pantalla, un vendedor que te agradece.")], related=["inventory.item.remove@1"]),
"inventory.item.on-used@1": N(("Fires when an item is used (a click in the window, or Use item). This is where an item does its thing.", "Se dispara cuando se usa un ítem (un click en la ventana, o Use item). Acá es donde el ítem hace lo suyo."),
  [("Potions heal, food fills, a map opens, a key tells you where it fits.", "Las pociones curan, la comida llena, un mapa se abre, una llave te dice dónde va.")],
  related=["inventory.item.use@1", "inventory.item.property@1"],
  examples=[ex(("Drink a potion", "Tomar una poción"), ("On the player.", "En el jugador."),
     ev(("Drink", "Tomar"), [n("inventory.item.on-used@1", item="potion")], [msg(("You feel better!", "¡Te sentís mejor!"), 2)]))]),
}

# ---------------------------------------------------------------- Quest
QUEST_NODES = {
"quest.quest.start@1": N(
  ("Starts a quest: it shows in the journal and the tracker, and its first tasks become active.", "Empieza una misión: aparece en el diario y en el seguimiento, y se activan sus primeras tareas."),
  [("Accepting a request in a conversation, reading a notice board, entering a new area.", "Aceptar un pedido en una conversación, leer un cartel, entrar a una zona nueva.")],
  [("> Starting an active, completed or failed quest does nothing. Reset it first to play it again.", "> Empezar una misión activa, completa o fallida no hace nada. Reseteala antes para jugarla de nuevo."),
   ("> Quests are assets: **Assets > Create > Strand > Quest**, in a Resources folder.", "> Las misiones son assets: **Assets > Create > Strand > Quest**, en una carpeta Resources.")],
  related=["quest.quest.is@1", "quest.task.add-progress@1", "topic:quests-and-tasks", "demo:mushroom-gate"]),
"quest.quest.complete@1": N(("Completes a quest now, whatever its tasks say.", "Completa una misión ya, digan lo que digan sus tareas."),
  [("Quests that end when the player hands them in: turn off *Completes by itself* in the asset and complete it from the conversation.", "Misiones que terminan cuando el jugador las entrega: apagá *Completes by itself* en el asset y completala desde la conversación.")],
  related=["quest.quest.on-change@1", "quest.task.complete@1"]),
"quest.quest.fail@1": N(("Fails a quest.", "Hace fallar una misión."),
  [("A timer ran out, the person to protect was hit, the player chose the other side.", "Se acabó el tiempo, le pegaron a quien había que proteger, el jugador eligió el otro bando.")], related=["quest.quest.on-change@1"]),
"quest.quest.abandon@1": N(("Abandons a quest. Starting it again begins from scratch.", "Abandona una misión. Empezarla de nuevo arranca de cero."),
  [("An \"Abandon\" button in your own journal, or a choice that drops a quest.", "Un botón \"Abandonar\" en tu propio diario, o una elección que deja una misión.")], related=["quest.quest.reset@1"]),
"quest.quest.reset@1": N(("Puts a quest back to not started, with no progress.", "Vuelve una misión a no empezada, sin progreso."),
  [("Repeatable quests: daily deliveries, a race you can run again.", "Misiones que se repiten: entregas diarias, una carrera que se puede correr de nuevo.")], related=["quest.quest.start@1"]),
"quest.quest.track@1": N(("Shows or hides a quest in the on-screen tracker.", "Muestra u oculta una misión en el seguimiento en pantalla."),
  [("Let the player pick which quest to follow; hide side quests.", "Dejar que el jugador elija qué misión seguir; esconder misiones secundarias.")],
  [("> Starting a quest tracks it.", "> Empezar una misión ya la sigue.")], related=["quest.quest.start@1"]),
"quest.task.complete@1": N(("Completes a task of a quest. In order, the next task becomes active.", "Completa una tarea de una misión. En orden, se activa la siguiente."),
  [("Talking to someone, reaching a place, pulling a lever.", "Hablar con alguien, llegar a un lugar, tirar de una palanca.")],
  [("Counting things (3 of 3): Add progress completes the task at the required amount.", "Contar cosas (3 de 3): Add progress completa la tarea al llegar a lo pedido.")],
  related=["quest.task.add-progress@1", "quest.task.on-change@1"]),
"quest.task.fail@1": N(("Fails a task. If it is required and the quest completes by itself, the quest fails too.", "Hace fallar una tarea. Si es obligatoria y la misión se completa sola, la misión también falla."),
  [("Optional goals you can miss: \"don't get hit\", \"save the cat\".", "Objetivos que se pueden perder: \"que no te peguen\", \"salvá al gato\".")], related=["quest.task.complete@1"]),
"quest.task.add-progress@1": N(
  ("Adds to the count of a task (\"3 of 5 wolves\"). The task completes when it reaches the required amount.", "Suma al contador de una tarea (\"3 de 5 lobos\"). La tarea se completa al llegar a lo pedido."),
  [("Collecting, defeating, visiting several places.", "Juntar, derrotar, visitar varios lugares.")],
  [("> Only active tasks count, so progress before the quest starts is ignored: add what the player already has when it starts.", "> Solo cuentan las tareas activas, así que el progreso antes de empezar la misión se ignora: sumá lo que el jugador ya tiene cuando empieza.")],
  ["quest.task.on-progress@1", "quest.task.progress@1"],
  examples=[ex(("Count a picked mushroom", "Contar un hongo juntado"), ("On each mushroom, with a trigger collider.", "En cada hongo, con un trigger collider."),
     ev(("Pick", "Juntar"), [on_enter("Player")], [
        n("inventory.item.add@1", item="mushroom", bag={"object": "target"}),
        iff([n("quest.quest.is@1", quest="mushrooms", state="active")], [n("quest.task.add-progress@1", quest="mushrooms", task="pick")]),
        n("unity.gameobject.set-active@1", active=False)]))]),
"quest.ui.toggle-journal@1": N(("Opens or closes the quest journal: every started quest with its tasks.", "Abre o cierra el diario de misiones: todas las misiones empezadas con sus tareas."),
  [("The journal key, usually J.", "La tecla del diario, casi siempre J.")], related=["quest.ui.is-open@1"]),
"quest.quest.is@1": N(("True when a quest is in a state: not started, active, completed, failed or abandoned.", "Verdadera cuando una misión está en un estado: no empezada, activa, completa, fallida o abandonada."),
  [("A character who says something different before, during and after a quest.", "Un personaje que dice algo distinto antes, durante y después de una misión.")],
  related=["quest.task.is@1", "core.control.if@1"]),
"quest.task.is@1": N(("True when a task is in a state.", "Verdadera cuando una tarea está en un estado."),
  [("\"Did the player already find the ring?\" before handing in a quest.", "\"¿El jugador ya encontró el anillo?\" antes de entregar una misión.")], related=["quest.quest.is@1"]),
"quest.ui.is-open@1": N(("True while the quest journal is open.", "Verdadera mientras el diario de misiones está abierto."),
  [("Pause movement while reading.", "Frenar el movimiento mientras se lee.")], related=["quest.ui.toggle-journal@1"]),
"quest.quest.state@1": N(("A quest's state as text: inactive, active, completed, failed or abandoned.", "El estado de una misión como texto: inactive, active, completed, failed o abandoned."),
  [("Logs and messages; saving your own summary.", "Logs y mensajes; guardar tu propio resumen.")], related=["quest.quest.is@1"]),
"quest.quest.title@1": N(("A quest's title.", "El título de una misión."),
  [("\"New quest: …\" messages in your own UI.", "Mensajes \"Nueva misión: …\" en tu propia UI.")], related=["quest.quest.on-change@1"]),
"quest.task.progress@1": N(("How much progress a task has.", "Cuánto progreso tiene una tarea."),
  [("\"2/3\" on a sign or a custom tracker.", "\"2/3\" en un cartel o un seguimiento propio.")], related=["quest.task.required@1"]),
"quest.task.required@1": N(("How much progress a task needs.", "Cuánto progreso necesita una tarea."),
  [("Working out what is still missing: required minus progress.", "Calcular lo que falta: lo pedido menos el progreso.")], related=["quest.task.progress@1"]),
"quest.quest.on-change@1": N(("Fires when a quest changes state. The quest's id, title and state come as params.", "Se dispara cuando una misión cambia de estado. El id, el título y el estado vienen como params."),
  [("Open a gate when a quest completes, give a reward, play a fanfare.", "Abrir un portón cuando se completa una misión, dar una recompensa, tocar una fanfarria.")],
  related=["quest.task.on-change@1", "core.args.param@1"],
  examples=[ex(("Open the gate", "Abrir el portón"), ("On the gate.", "En el portón."),
     ev(("Open", "Abrir"), [n("quest.quest.on-change@1", quest="mushrooms", state="completed")],
        [n("tween.transform.move-by@1", offset=[0, -2.5, 0], duration=1.5)]))]),
"quest.task.on-change@1": N(("Fires when a task changes state.", "Se dispara cuando una tarea cambia de estado."),
  [("A message when a step is done, a door that opens for the next step.", "Un mensaje cuando se cumple un paso, una puerta que se abre para el paso siguiente.")], related=["quest.quest.on-change@1"]),
"quest.task.on-progress@1": N(("Fires when a task's count goes up. *count* and *required* come as params.", "Se dispara cuando sube el contador de una tarea. *count* y *required* vienen como params."),
  [("\"2 of 3 mushrooms\" messages, a sound per step.", "Mensajes \"2 de 3 hongos\", un sonido por paso.")], related=["quest.task.add-progress@1"]),
}

# ---------------------------------------------------------------- Dialogue
DIALOGUE_NODES = {
"dialogue.line.say@1": N(
  ("A character says a line in the dialogue box. The run waits until the player goes on (Space, Enter or a click), or for *Auto continue* seconds.", "Un personaje dice una línea en la caja de diálogo. La ejecución espera a que el jugador siga (Espacio, Enter o un click), o *Auto continue* segundos."),
  [("Every line of a conversation, a shopkeeper's greeting, a sign that talks.", "Cada línea de una conversación, el saludo de un vendedor, un cartel que habla.")],
  [("A line from nobody: Narrate.", "Una línea de nadie: Narrate.")],
  [("> The speaker is an object: its **Strand Speaker** component gives the name, color and portrait. *Show as* changes the name for one line (\"???\").", "> Quien habla es un objeto: su componente **Strand Speaker** da el nombre, el color y el retrato. *Show as* cambia el nombre en una línea (\"???\")."),
   ("> Only one Event talks at a time: lines from other Events wait until the conversation ends.", "> Habla un solo Event a la vez: las líneas de otros Events esperan a que termine la conversación.")],
  ["dialogue.line.narrate@1", "dialogue.choice.menu@1", "topic:conversations", "demo:mushroom-gate"],
  examples=[ex(("Talk to a guard", "Hablar con un guardia"), ("On the guard, who has a Strand Speaker.", "En el guardia, que tiene un Strand Speaker."),
     ev(("Talk", "Hablar"), [on_press("<Keyboard>/e")], [say(("Halt! Who goes there?", "¡Alto! ¿Quién anda ahí?")),
                                                          say(("Just a traveler.", "Solo un viajero."), PLAYER)]))]),
"dialogue.line.narrate@1": N(("A line with no speaker, in italics: the narrator, a thought, a sign.", "Una línea sin quién hable, en cursiva: el narrador, un pensamiento, un cartel."),
  [("\"The door is locked.\", \"Bram hands you 5 coins.\"", "\"La puerta está cerrada.\", \"Bram te da 5 monedas.\"")], related=["dialogue.line.say@1"]),
"dialogue.choice.menu@1": N(
  ("Shows the player options and runs the one they pick. Put Option nodes inside it.", "Le muestra opciones al jugador y corre la que elige. Adentro van nodos Option."),
  [("Answers in a conversation, shops (buy, sell, leave), yes/no questions.", "Respuestas en una conversación, tiendas (comprar, vender, irse), preguntas de sí o no.")],
  [("> The last line stays on screen above the options. Number keys pick them too.", "> La última línea queda en pantalla arriba de las opciones. Las teclas de números también eligen."),
   ("> To come back to the menu after an answer, put the Choice in a While or a Repeat, and Break (or set a variable) on the option that leaves.", "> Para volver al menú después de una respuesta, poné la Choice dentro de un While o un Repeat, y hacé Break (o cambiá una variable) en la opción que sale.")],
  ["dialogue.choice.option@1", "core.control.while@1"],
  examples=[ex(("Ask or leave", "Preguntar o irse"), ("On a villager. The menu comes back until the player leaves.", "En un aldeano. El menú vuelve hasta que el jugador se va."),
     ev(("Chat", "Charlar"), [on_press("<Keyboard>/e")], [
        say(("Lovely day, isn't it?", "Lindo día, ¿no?")),
        repeat(10, [choice(
            option(("What's new?", "¿Qué hay de nuevo?"), [say(("The bridge is fixed at last.", "Por fin arreglaron el puente."))], repeat="once"),
            option(("Bye.", "Chau."), [n("core.control.break@1")]))]),
        say(("Take care!", "¡Cuidate!"))]))]),
"dialogue.choice.option@1": N(
  ("One answer of a Choice: its text, when it shows, and what happens when it is picked.", "Una respuesta de una Choice: su texto, cuándo aparece y qué pasa cuando se elige."),
  [("Answers that need something (\"Give the ring\" only when you have it), questions you can ask only once.", "Respuestas que piden algo (\"Dar el anillo\" solo si lo tenés), preguntas que se hacen una sola vez.")],
  [("> *Show when*: Conditions that must be true to show it. *Repeat*: *only once* hides it after the player picks it.", "> *Show when*: Conditions que tienen que cumplirse para mostrarla. *Repeat*: *only once* la esconde después de que el jugador la elige.")],
  related=["dialogue.choice.menu@1"]),
"dialogue.conversation.end@1": N(("Ends the conversation now and hides the box. It also ends when the Event's run ends.", "Termina la conversación ya y esconde la caja. También termina cuando termina la ejecución del Event."),
  [("Leaving the box before more steps run: a fade, a cutscene, a fight.", "Cerrar la caja antes de que corran más pasos: un fundido, una escena, una pelea.")], related=["dialogue.conversation.on-end@1"]),
"dialogue.conversation.is-open@1": N(("True while a conversation is on.", "Verdadera mientras hay una conversación."),
  [("Stop the player from walking, shooting or opening other things while talking.", "Que el jugador no camine, dispare ni abra otras cosas mientras habla.")], related=["dialogue.conversation.on-start@1"]),
"dialogue.conversation.on-start@1": N(("Fires on every Event when a conversation starts. The Event that talks is on the Target's object.", "Se dispara en todos los Events cuando empieza una conversación. El Event que habla está en el objeto Target."),
  [("Freeze the player, lower the music, move the camera.", "Congelar al jugador, bajar la música, mover la cámara.")],
  related=["dialogue.conversation.on-end@1", "input.move.with-input@1"]),
"dialogue.conversation.on-end@1": N(("Fires on every Event when a conversation ends.", "Se dispara en todos los Events cuando termina una conversación."),
  [("Let the player walk again, bring the music back.", "Dejar caminar al jugador de nuevo, volver a subir la música.")], related=["dialogue.conversation.on-start@1"]),
}

def topic(id_, title, icon, order, summary, body, related): return T(id_, title, icon, order, summary, body, related=related)

INVENTORY_TOPICS = [topic("items-and-bags", ("Items and bags", "Ítems y bolsas"), "backpack", 40,
  ("Items are assets; bags belong to objects. Instructions put items in bags, move them and use them.", "Los ítems son assets; las bolsas son de los objetos. Las Instructions ponen ítems en bolsas, los mueven y los usan."),
  [("## Items", "## Ítems"),
   ("Create one with **Assets > Create > Strand > Item**: an id that Events use (`potion`), a name, an icon, how many stack in one slot, whether using it consumes it, and free *properties* (price, heal). Keep items in a **Resources** folder so Strand finds them while playing.",
    "Se crean con **Assets > Create > Strand > Item**: un id que usan los Events (`potion`), un nombre, un ícono, cuántos se apilan en un lugar, si se gasta al usarlo, y *propiedades* libres (precio, curación). Guardalos en una carpeta **Resources** para que Strand los encuentre mientras se juega."),
   ("## Bags", "## Bolsas"),
   ("Any object can hold a bag. Add **Strand Inventory** to set its title, its slots and what it starts with; objects without one get an unlimited empty bag the first time an Instruction uses them.",
    "Cualquier objeto puede tener una bolsa. Agregá **Strand Inventory** para darle título, lugares y lo que tiene al empezar; los objetos sin ese componente reciben una bolsa vacía sin límite la primera vez que una Instruction la usa."),
   ("## What an item does", "## Qué hace un ítem"),
   ("Using an item fires [[inventory.item.on-used@1|When an item is used]]. Put what it does there: heal, open a map, equip.", "Usar un ítem dispara [[inventory.item.on-used@1|When an item is used]]. Lo que hace va ahí: curar, abrir un mapa, equiparse."),
   ("> With a **Save State** on the object, its bag is saved and loaded with the game.", "> Con un **Save State** en el objeto, su bolsa se guarda y se carga con la partida.")],
  ["inventory.item.add@1", "inventory.ui.toggle@1", "demo:mushroom-gate"])]

QUEST_TOPICS = [topic("quests-and-tasks", ("Quests and tasks", "Misiones y tareas"), "scroll-text", 41,
  ("A quest is a list of tasks. Events start it, add progress and react when it changes; the tracker and the journal show it.", "Una misión es una lista de tareas. Los Events la empiezan, suman progreso y reaccionan cuando cambia; el seguimiento y el diario la muestran."),
  [("## Make a quest", "## Hacer una misión"),
   ("**Assets > Create > Strand > Quest**, in a Resources folder: an id, a title, a description and tasks. A task can need several steps (*Required* 3) or be optional.",
    "**Assets > Create > Strand > Quest**, en una carpeta Resources: un id, un título, una descripción y tareas. Una tarea puede pedir varios pasos (*Required* 3) o ser opcional."),
   ("- **Together**: every task is active at once. **In order**: each one opens when the one before is done.", "- **Together**: todas las tareas están activas a la vez. **In order**: cada una se abre cuando termina la anterior."),
   ("- **Completes by itself**: the quest completes when its required tasks are done, and fails if one fails. Turn it off to complete it from an Event.", "- **Completes by itself**: la misión se completa cuando se cumplen sus tareas obligatorias, y falla si una falla. Apagalo para completarla desde un Event."),
   ("## Play it", "## Jugarla"),
   ("[[quest.quest.start@1|Start quest]] → [[quest.task.add-progress@1|Add progress]] or [[quest.task.complete@1|Complete task]] → [[quest.quest.on-change@1|When a quest changes]] gives the reward.",
    "[[quest.quest.start@1|Start quest]] → [[quest.task.add-progress@1|Add progress]] o [[quest.task.complete@1|Complete task]] → [[quest.quest.on-change@1|When a quest changes]] da la recompensa."),
   ("> Quest progress is saved with the game by the Save module.", "> El progreso de las misiones se guarda con la partida gracias al módulo Save.")],
  ["quest.quest.start@1", "quest.quest.is@1", "demo:mushroom-gate"])]

DIALOGUE_TOPICS = [topic("conversations", ("Conversations", "Conversaciones"), "messages-square", 42,
  ("A conversation is an Event: Say lines, Choices with Options, and any other Instruction between them.", "Una conversación es un Event: líneas Say, Choices con Options, y cualquier otra Instruction en el medio."),
  [("## Lines are steps", "## Las líneas son pasos"),
   ("Each [[dialogue.line.say@1|Say]] waits for the player, so a conversation reads top to bottom like the rest of Strand. Use If with [[quest.quest.is@1|Quest is]] or variables to say different things at different times.",
    "Cada [[dialogue.line.say@1|Say]] espera al jugador, así que una conversación se lee de arriba hacia abajo como el resto de Strand. Usá If con [[quest.quest.is@1|Quest is]] o variables para decir cosas distintas en distintos momentos."),
   ("## Answers", "## Respuestas"),
   ("A [[dialogue.choice.menu@1|Choice]] shows its [[dialogue.choice.option@1|Options]] and runs the one picked. Put it in a While to come back to the menu.", "Una [[dialogue.choice.menu@1|Choice]] muestra sus [[dialogue.choice.option@1|Options]] y corre la elegida. Ponela en un While para volver al menú."),
   ("## Speakers", "## Quién habla"),
   ("Add **Strand Speaker** to characters for their name, color and portrait. The dialogue box (**Strand Dialogue UI**) appears by itself; add it to the scene to change its keys or typing speed.",
    "Agregá **Strand Speaker** a los personajes para su nombre, color y retrato. La caja de diálogo (**Strand Dialogue UI**) aparece sola; agregala a la escena para cambiar sus teclas o la velocidad del tipeo."),
   ("> Freeze the player with [[dialogue.conversation.on-start@1|When a conversation starts]], as the player does in the demo.", "> Congelá al jugador con [[dialogue.conversation.on-start@1|When a conversation starts]], como hace el jugador en la demo.")],
  ["dialogue.line.say@1", "dialogue.choice.menu@1", "demo:mushroom-gate"])]
