# Demos de Strand y recorridos guiados

Cada demo es una escena hecha solo con Strand Events. Abrilas desde **Tools > Strand > Demos**, o desde la
página **Demos** de la Guía (**Tools > Strand > Guide**), que además tiene una página por demo con sus
objetos y sus Events: hacé click en uno para abrir la demo con ese objeto seleccionado.

Cada demo tiene un **recorrido guiado** en la Guía (barra lateral, *Recorridos por las demos*). Sus pasos
abren la demo, le dan Play y seleccionan los objetos importantes, y se marcan solos a medida que avanzás.
Los mismos pasos están acá abajo.

**Cómo leer una demo:** abrila, dale Play y seleccioná un objeto en la Hierarchy. Sus componentes
**Strand Event** muestran cada Event, y mientras corre se resalta el paso que se está ejecutando. Las
Global y Local Variables muestran sus valores en vivo.

## Aprender Strand

Vienen con el paquete base. Empezá por Basics, después el quiz y después el shooter.

### Basics: la puerta y la llave

Menú: **Tools > Strand > Demos > Basics: Door and Key** · Escena: `Assets/Strand Demos/Scenes/1 Basics.unity`  
Viene con: `com.helixstudios.strand`

Agarrá una llave, mirá cómo la lámpara se pone verde y abrí la puerta. Events chicos que hacen una sola cosa.

**Recorrido guiado:** La puerta y la llave

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **K** agarra la llave y **Espacio** abre la puerta. Probá la puerta antes y después. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Key**. *Pick up the key* espera la **K** con **On press**, lo recuerda con **Set variable** y esconde la llave.
4. Seleccioná **Lamp**. Nunca pregunta por la llave: **On variable change** corre su Event cuando cambia la variable, y **If** elige el color.
5. Seleccioná **Door**. Un Event, dos respuestas: con la llave, **If** la abre con **Move by**; sin ella, **Else** avisa que está cerrada.
6. Seleccioná **Game**. **F5** guarda con **Save game** y **F9** carga con **Load game**.
7. Leé la receta *Puerta y llave*, y después *Variables* y *Guardar la partida*. Probá: cambiá el movimiento de la puerta para que se corra de costado.

### Intermedio: Trivia Rush

Menú: **Tools > Strand > Demos > Intermediate: Trivia Rush** · Escena: `Assets/Strand Demos/Scenes/2 Intermediate - Trivia Rush.unity`  
Viene con: `com.helixstudios.strand`

Un quiz de cinco rondas con timer, puntaje y mejor puntaje guardado. Cada pregunta es un objeto que sabe su texto y su respuesta.

**Recorrido guiado:** Leer un juego de verdad

1. Abrí la demo Intermedia: un quiz hecho solo con Strand Events.
2. Dale Play y contestá unas preguntas con el mouse.
3. Seleccioná **Game** y leé sus Events: el ciclo de rondas arranca el timer con **Send command** y espera con **Wait until** hasta que *answered* sea verdadero.
4. Leé la receta *Una pregunta de quiz* y agregá tu propia pregunta duplicando una de *Questions*. Las demás demos tienen su recorrido guiado en *Demos*.

### Avanzado: Nebula Run

Menú: **Tools > Strand > Demos > Advanced: Nebula Run** · Escena: `Assets/Strand Demos/Scenes/3 Advanced - Nebula Run.unity`  
Viene con: `com.helixstudios.strand`

Un shooter espacial vertical: oleadas de enemigos, láseres, explosiones, un power-up, vidas, niveles y récord guardado. Cada bala y cada enemigo es un prefab con sus propios Events.

**Recorrido guiado:** Nebula Run

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: movete con las flechas o **WASD** y mantené **Espacio** para disparar. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Ship**. *Fly* la mueve con **Move with input**; *Fire* pregunta **Is held** y crea un láser con **Spawn**.
4. Seleccioná **Spawner**. *Waves* es un ciclo **While**: espera, tira **Chance** para elegir un enemigo y lo crea en un lugar al azar.
5. Seleccioná **Game**. Responde comandos como *Game over* con **On command**, cuenta los niveles y guarda el récord con **Save game**.
6. Los láseres y los enemigos son prefabs en *Assets/Strand Demos/3 Advanced*: abrí uno para leer *Fly down* y *Get hit*. Después leé *Balas, enemigos y golpes* y *Self, Target y otros objetos*.

## Juegos con módulos

Juegos chicos donde varios módulos trabajan juntos. Cada una necesita el paquete con el que viene.

### Behavior: La guardia nocturna

Menú: **Tools > Strand > Demos > Behavior: The Night Watch** · Escena: `Assets/Strand Demos/Scenes/5 Behavior - The Night Watch.unity`  
Viene con: `com.helixstudios.strand.behavior` · Módulos en sus Events: Behavior

Robá un ídolo de un patio vigilado. El guardia tiene estados (patrulla, investiga, persigue, busca), ve con un campo de visión que tapan los cajones, y escucha tu silbido y a las gallinas, que huyen de vos y cacarean.

**Recorrido guiado:** La guardia nocturna

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: robá el ídolo y escapá. **Q** silba para atraer al guardia. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Guard**. *Spot the player* corre con **When it sees**, *Hear a noise* con **When it hears**, y cada estado (*Patrol*, *Chase*, *Search*) con **When a state starts**.
4. Seleccioná **Player**. *Whistle* hace un ruido que el guardia puede oír con **Make a noise**.
5. Seleccioná **Hen 1**. Elige entre pasear y huir con **Do the best option**, y sus cacareos son ruidos que el guardia también oye.
6. Leé *Ver, oír y caminar* y *Estados sin grafo*. La demo *Módulo: Perception* suma luz, escondites y sospecha.

### Camera: Recorrido de cámaras

Menú: **Tools > Strand > Demos > Camera: Camera Tour** · Escena: `Assets/Strand Demos/Scenes/8 Camera - Camera Tour.unity`  
Viene con: `com.helixstudios.strand.camera` · Módulos en sus Events: Camera, Character

Un parque con una estación por cada tipo de Shot Camera, todas configuradas en el Inspector: una cámara en tercera persona sobre el hombro, una cámara fija en una torre que gira hacia vos, un follow track por una galería, una toma de grupo en un círculo de tótems, un anchor peek en un mirador, lock-on, apuntar, primera persona, una toma de animación sobre el portón y sacudidas. Las zonas cambian de toma sin Events; los botones lo hacen con pocos, y Revert vuelve atrás.

**Recorrido guiado:** El parque de cámaras

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: recorré las estaciones. **Q** fija objetivo, **F** apunta, **X** cambia de hombro y **V** pasa a primera persona. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Player**. *Lock on* apunta la toma a un objetivo con **Set what the shot looks at**; *Aim* y *First person* usan **Change shot** y **Revert to previous shot**.
4. Seleccioná **Lever**. Abrir el portón cambia la toma con **Change shot**, hace zoom con **Change field of view** y sacude con **Shake camera**.
5. Seleccioná **Gate Dolly**. **When this animation ends** espera que termine la toma animada y devuelve la cámara.
6. Las estaciones cambian de toma con componentes **Camera Zone**, armados en el Inspector. Leé *Main Camera y Shot Cameras*.

### Character: Subida a las nubes

Menú: **Tools > Strand > Demos > Character: Cloud Climb** · Escena: `Assets/Strand Demos/Scenes/6 Character - Cloud Climb.unity`  
Viene con: `com.helixstudios.strand.traversal` · Módulos en sus Events: Character, Traversal

Un recorrido de islas flotantes para un Strand Character: piedras para saltar, un ascensor que se mueve, una escalera, una pluma de doble salto, un borde para agarrarse y una tirolesa hasta la isla de las nubes. Monedas, checkpoints, pasos y aterrizajes, todo con Events.

**Recorrido guiado:** Subida a las nubes

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: subí hasta la isla de nubes. Mantené **Espacio** para saltar más alto, **Q** hace un dash. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Player**. *Footsteps*, *Jump sound* y *Hard landing* cuelgan de **When it takes a step**, **When it jumps** y **When it lands**; *Grab* y *Zip* de **When it grabs**.
4. Seleccioná **Feather**. Al agarrarla cambia el salto con **Set jump**: un salto más en el aire.
5. Seleccioná **Kill Zone**. Una caída te manda al último checkpoint con **Teleport**.
6. Leé *Escaleras, bordes y tirolesas* y *Parkour*. Probá: seleccioná **Jump Pad** y subí la fuerza de su **Launch**.

### Combate: La prueba de la arena

Menú: **Tools > Strand > Demos > Combat: Arena Trial** · Escena: `Assets/Strand Demos/Scenes/7 Combat - Arena Trial.unity`  
Viene con: `com.helixstudios.strand.melee` · Módulos en sus Events: Behavior, Character, Melee, Shooter, Stats

Dos oleadas de enemigos entran por el portón de la arena. Peleá con espada y escudo (combos, bloqueos, contraataques) y una varita de chispas; goblins y un bruto te persiguen y atacan, una torre con ballesta dispara y las barras de vida muestran quién va ganando. Melee, Shooter, Stats, Character y Behavior juntos, todo con Events.

**Recorrido guiado:** La prueba de la arena

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: sobreviví las dos oleadas. El botón izquierdo ataca, el derecho cubre y **F** lanza una chispa. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Game**. *Waves* le manda un comando a cada enemigo y espera con **Wait until** hasta que caen todos.
4. Seleccioná **Goblin 1**. *Charge* corre hacia vos con **Move to**, *Swing* ataca con **Attack** cuando **In reach**, y *Die* corre con **When an attribute runs out**.
5. Seleccioná **Crossbow**. Una torre que dispara: **Aim at** y **Fire** en un ciclo.
6. Leé *Combate cuerpo a cuerpo* y *Vida, daño y estadísticas*.

### Módulos: El portón de los hongos

Menú: **Tools > Strand > Demos > Modules: The Mushroom Gate** · Escena: `Assets/Strand Demos/Scenes/4 Modules - The Mushroom Gate.unity`  
Viene con: `com.helixstudios.strand.quest` · Módulos en sus Events: Dialogue, Inventory, Quest

Un pueblito con Dialogue, Quest e Inventory: hablá con el guardia, aceptá su misión, juntá hongos, saqueá un cofre, tomá una poción y abrí el portón. Guardar y cargar lo mantiene todo.

**Recorrido guiado:** El portón de los hongos

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: hablá con el guardia con **E**, juntá los hongos, vaciá el cofre y abrí el portón. **F5** guarda, **F9** carga. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Guard**. Un **Choice** empieza la misión con **Start quest**; cuando traés los hongos, **Remove item** te los saca.
4. Seleccioná **Mushroom 1**. Al juntarlo suma un objeto con **Add item** y cuenta para la misión con **Add task progress**.
5. Seleccioná **Gate**. Se abre sola cuando la misión termina: **When a quest changes**.
6. Leé *Guardar la partida*: una sola partida guarda la misión, la mochila y las variables.

## Una escena por módulo

Una escena por módulo, para ver todo lo que hace. Cada una necesita el paquete con el que viene.

### Módulo: Behavior

Menú: **Tools > Strand > Demos > Modules > Behavior** · Escena: `Assets/Strand Demos/Modules/Behavior.unity`  
Viene con: `com.helixstudios.strand.behavior` · Módulos en sus Events: Behavior, Character

Cuatro agentes, cuatro formas de decidir. El Guardia rojo es una máquina de estados: patrulla, te persigue si te ve, busca donde te perdió (un sub-comportamiento) y te manda al inicio. El Mensajero azul corre un árbol de comportamiento: te saluda mientras estás cerca, entrega un paquete con una luz que parpadea, o pasea. El Aldeano verde puntúa sus opciones según su hambre y su energía: comer, dormir, pasear o huir de vos. El Constructor amarillo planea cómo mantener el fuego prendido; parate al lado del árbol y junta ramas en vez de hachar. Seleccioná un agente mientras jugás para ver su estado, su plan, el nodo que corre y su pizarra. Sin sonido.

**Recorrido guiado:** Cuatro formas de decidir

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: caminá cerca de cada agente y mirá cómo reacciona. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná el **Guard** rojo. Cada estado es un Event con **When a state starts**, y **Change state** pasa de uno a otro. El Inspector muestra en qué estado está.
4. Seleccioná el **Courier** azul. *Work* es un behavior tree: **Do in order**, **Do at the same time** y **Cooldown**. El Inspector marca el nodo que está corriendo.
5. Seleccioná el **Villager** verde. **Do the best option** puntúa cada **Option** según su hambre y su energía y hace la mejor.
6. Seleccioná el **Builder** amarillo. **Plan and act** encadena acciones (**Action**) para llegar a su objetivo (**Goal**): mantener el fuego prendido.
7. Leé *Estados sin grafo*, *Árboles de comportamiento*, *Decisiones* y *Metas y planes*.

### Módulo: Camera

Menú: **Tools > Strand > Demos > Modules > Camera** · Escena: `Assets/Strand Demos/Modules/Camera.unity`  
Viene con: `com.helixstudios.strand.camera` · Módulos en sus Events: Camera, Character

El módulo Camera solo, alrededor de la plataforma de la demo de Character: tercera persona, primera persona, cenital, una toma fija lateral, una órbita y un lock-on, con blends, zoom, cambio de hombro, shake, kick y una toma que sigue al ragdoll.

**Recorrido guiado:** El módulo Camera

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **1** a **6** cambian la toma, **Q** sacude, **E** hace kick y **H** manda a volar el cuerpo. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Main Camera**. Cada número es un Event chiquito con **Change shot**; las tomas en sí se arman en el Inspector.
4. Seleccioná **Platform**. Cuando cae el cuerpo, **On collision** sacude la cámara con **Shake camera**.
5. Seleccioná **Player**. El súper golpe sigue el vuelo con su propia toma, y después **Revert to previous shot** devuelve la cámara.
6. Leé *Main Camera y Shot Cameras* y *Sacudida, kick y zoom*. Después recorré el parque en *Camera: Recorrido de cámaras*.

### Módulo: Character

Menú: **Tools > Strand > Demos > Modules > Character** · Escena: `Assets/Strand Demos/Modules/Character.unity`  
Viene con: `com.helixstudios.strand.character` · Módulos en sus Events: Character

El módulo Character solo, sobre una plataforma redonda: caminar, correr, saltar, agacharse y cada acción de un Action Set (esquivar, rodar, deslizarse, saludar, cuerpo a tierra, caminar lento, un gesto en reposo).

**Recorrido guiado:** El módulo Character

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: probá **Shift**, **Espacio**, **C**, **Alt**, **V** y **Z**, y después **H** para un súper golpe. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Player**. *Look at the ball* gira la cabeza con **Look at**. *H super hit* empuja el cuerpo con **Push**, lo suelta en **Start ragdoll** y lo levanta con **Recover from ragdoll**.
4. Caminar, saltar y las acciones no necesitan Events: son ajustes del componente **Strand Character** y su Action Set. Leé *Personajes que se mueven* y *Saltos, aterrizajes y pasos*.

### Módulo: Destruction

Menú: **Tools > Strand > Demos > Modules > Destruction** · Escena: `Assets/Strand Demos/Modules/Destruction.unity`  
Viene con: `com.helixstudios.strand.destruction` · Módulos en sus Events: Character, Destruction, Stats

Desmembramiento y objetos destructibles con Shooter y Melee: una espada y tres armas contra muñecos que pierden los miembros (cortados con tapas y sangre) y caen en ragdoll, y cajas, barriles explosivos, columnas de piedra y una pared de tablas que se rompen en pedazos cortados de su propia malla y vuelven a aparecer. Sin sonido.

**Recorrido guiado:** Miembros y cosas que se rompen

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: cortá a los muñecos con la espada (botón izquierdo) o tomá un arma con **1-3**, y rompé cajas y barriles. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Dummy 1**. Cuando cae se levanta entero: **Mend limbs** le devuelve los miembros que perdió.
4. Los miembros y los objetos rompibles no necesitan Events: son los componentes **Dismember** y **Destructible**. Para reaccionar, usá **When a limb is severed** y **When it breaks**. Leé *Destrucción: miembros y objetos rotos*.

### Módulo: Dialogue

Menú: **Tools > Strand > Demos > Modules > Dialogue** · Escena: `Assets/Strand Demos/Modules/Dialogue.unity`  
Viene con: `com.helixstudios.strand.dialogue` · Módulos en sus Events: Character, Dialogue

Conversaciones con Character y Camera: Mira, un actor con retratos por expresión, responde desde un menú que se repite (opciones de una vez, grises hasta ganarlas, noticias al azar, gestos, su propia cámara) y muestra los cuatro estilos de caja. Rook pide una contraseña con tiempo y respuestas mezcladas. Un cartel narra, Pip y Tess charlan en globos mientras caminás, unas placas cambian el estilo y H muestra el historial. Sin sonido.

**Recorrido guiado:** Conversaciones

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: acercate a Mira y apretá **E**. Elegí respuestas con los números; **H** muestra el historial. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Mira**. *Talk to Mira* dice líneas con **Say** y ofrece respuestas con **Choice** y **Option**; **Was visited** recuerda lo que ya preguntaste.
4. Seleccioná **Pip**. Pip y Tess charlan en globos con **Bubble** mientras vos seguís caminando.
5. Seleccioná **Player**. **When a conversation starts** te frena y **When a conversation ends** te deja caminar de nuevo.
6. Leé *Conversaciones* y *Actores, menús, globos y estilos*. Probá: pisá una plataforma para cambiar el estilo de la caja.

### Módulo: Inventory

Menú: **Tools > Strand > Demos > Modules > Inventory** · Escena: `Assets/Strand Demos/Modules/Inventory.unity`  
Viene con: `com.helixstudios.strand.inventory` · Módulos en sus Events: Inventory

Inventario con Character y Camera: una mochila en grilla donde cada objeto ocupa su forma, tipos de objetos, gemas en los engarces de la espada, durabilidad en cada copia y una barra rápida con espera entre pociones. El puesto de Mara compra y vende por oro, plata y cobre; el cofre viejo se abre al lado de la mochila; el yunque y la mesa de alquimia fabrican, y lo que tiene partes se puede desarmar. Sin sonido.

**Recorrido guiado:** Mochila, tienda y fabricación

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **I** abre la mochila; acercate a Mara, al cofre y al yunque y apretá **E**. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Mara**. **E** cerca de ella abre su tienda con **Open shop**, y **When an item is bought** le deja responder a una venta.
4. Seleccioná **Anvil**. **Open crafting** abre las recetas que puede fabricar.
5. Seleccioná **Training Dummy**. Cada golpe gasta la espada que tenés puesta: **Worn in slot** la encuentra y **Set item value** baja la durabilidad de esa copia.
6. Los objetos, las recetas y las tiendas son assets. Leé *Ítems y bolsas*, *Dinero y tiendas* y *Fabricación y equipo*.

### Módulo: Melee

Menú: **Tools > Strand > Demos > Modules > Melee** · Escena: `Assets/Strand Demos/Modules/Melee.unity`  
Viene con: `com.helixstudios.strand.melee` · Módulos en sus Events: Camera, Character, Melee, Stats

Combate con espada usando Character y Stats: un árbol de combos (toques, un botón pesado que ramifica, un tajo cargado, ataques que gastan estamina), la hoja que barre con estela, pausa al golpear, embestidas, fijar objetivo con una cámara que encuadra a los dos, un caballero con escudo cuya guardia se rompe, un bruto con armadura que aguanta hasta que se le rompe la postura, y ejecuciones. Sin sonido.

**Recorrido guiado:** Combate con espada

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: tajeá con el botón izquierdo, cubrite con el derecho, **Tab** fija objetivo y **F** ejecuta a un enemigo expuesto. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Shield Knight**. Mantiene la guardia con **Block**; pegale lo suficiente y **When its guard breaks** lo deja expuesto.
4. Seleccioná **Armored Brute**. Ataca con **Attack** cuando **In reach**, y **When its poise breaks** lo deja aturdido un rato.
5. Seleccioná **Player**. **F** corre **Execute**, y *Lock on* cambia la toma de cámara con **When its target changes**.
6. El árbol de combos y la espada son assets, no Events. Leé *Combate cuerpo a cuerpo*, *Parry, esquiva perfecta y contraataque* y *Combos, cargas, objetivos y ejecuciones*.

### Módulo: Perception

Menú: **Tools > Strand > Demos > Modules > Perception** · Escena: `Assets/Strand Demos/Modules/Perception.unity`  
Viene con: `com.helixstudios.strand.perception` · Módulos en sus Events: Behavior, Character, Perception

Sigilo de noche con Behavior y Character: robá la gema y volvé a la puerta. Los guardias te notan más rápido bajo las lámparas, de cerca y si corrés; los arbustos, el pasto alto (agachado) y la oscuridad te esconden, un seto te tapa pero no tus pasos, un vidrio te deja ver pero los apaga, un generador los tapa. Un rastreador sigue tu olor, los guardias se avisan entre ellos y el pedestal vacío te delata. Sin sonido.

**Recorrido guiado:** Sigilo de noche

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: robá la gema. Agachate con **C** en el pasto y la oscuridad; corré con **Shift** para ver cuánto ruido hace. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Guard West**. **When awareness changes** lo lleva de tranquilo a alerta a seguro, y cada nivel cambia su estado. **Alert others** avisa a los demás.
4. Seleccioná **Tracker**. Cuando encuentra tu rastro lo sigue con **Scent to follow**, paso a paso.
5. Seleccioná **Gem**. Al llevártela marca el pedestal con **Tamper with evidence**; un guardia que pasa lo nota con **When it notices evidence** y da la alarma.
6. Leé *Sigilo: awareness y sentidos*. Probá: silbá con **Q** detrás del generador, donde el ruido tapa tus pasos.

### Módulo: Quests

Menú: **Tools > Strand > Demos > Modules > Quests** · Escena: `Assets/Strand Demos/Modules/Quests.unity`  
Viene con: `com.helixstudios.strand.quest` · Módulos en sus Events: Character, Dialogue, Quest

Misiones con Character, Camera y Dialogue: el Guardián da una misión con un árbol de tareas (aplastá cinco slimes y su nido, después avisale) y una escolta (Pip te sigue a casa). Notas de campo esconde sus tareas hasta que encontrás cada criatura, y la Bóveda se abre con una llave o cinco cristales, contados desde una variable. Una brújula, marcadores en pantalla y un minimapa marcan el camino; J abre el diario con pestañas y seguimiento. Sin sonido.

**Recorrido guiado:** Misiones y marcadores

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: hablá con el Guardián con **E** y después aplastá los slimes. **J** abre el diario. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Warden**. Sus respuestas empiezan misiones con **Start quest** y terminan tareas con **Complete task**.
4. Seleccioná **Slime 1**. Aplastarlo suma con **Add task progress**, solo mientras **Task is** dice que la tarea está activa.
5. Seleccioná **Player**. **Show point of interest** pone un marcador en la brújula, en pantalla y en el minimapa.
6. Las misiones y sus tareas son assets. Leé *Misiones y tareas* y *Árboles de tareas, marcadores y el diario*.

### Módulo: Stats

Menú: **Tools > Strand > Demos > Modules > Stats** · Escena: `Assets/Strand Demos/Modules/Stats.unity`  
Viene con: `com.helixstudios.strand.stats` · Módulos en sus Events: Stats

Stats de RPG con Character: golpeá muñecos de práctica con una fórmula de daño (ataque + un dado, con chance de crítico) que su defensa amortigua; romper uno da experiencia y te sube de nivel. Hay zonas con efectos (veneno que se apila, regeneración, fuerza, una maldición) y una fuente que limpia; una roca pide una tirada de fuerza. Corazones, barras, textos de stats, lista de efectos y números flotantes. Sin sonido.

**Recorrido guiado:** Estadísticas de RPG

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: pegale a los muñecos con **F**, entrá a las zonas y empujá la roca con **E**. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Straw Dummy**. *Hit* calcula el daño con **Formula** (ataque más un dado) y lo aplica con **Damage**; *Broken* da experiencia con **Add experience**.
4. Seleccioná **Poison Pool**. **Add effect** suma un veneno que se acumula hasta tres veces; cuánto dura y cada cuánto pega se arma en el asset del efecto.
5. Seleccioná **Player**. **When it levels up** te cura al subir de nivel, y **While an effect lasts** hace que el veneno también gaste estamina.
6. Leé *Vida, daño y estadísticas* y *Fórmulas, niveles y clases*.

### Módulo: caja de herramientas

Menú: **Tools > Strand > Demos > Modules > Core** · Escena: `Assets/Strand Demos/Modules/Core.unity`  
Viene con: `com.helixstudios.strand.character` · Módulos en sus Events: Character

Las herramientas de todos los días de Strand en un solo lugar. Acercate a una moneda y apretá F: la más cercana entra a una lista, y la línea de arriba las cuenta y dice a qué distancia está la próxima. B encuentra las cajas que tenés alrededor, pinta cada una y las vuela. G tira pelotas que se reusan en vez de crearse de nuevo. H (o el toggle Hat) le pone un sombrero en la cabeza al personaje. Tab fija al muñeco más cercano, que gira para mirarte. El slider Game speed y el toggle Hat están atados a variables en los dos sentidos. Apretá ` para la consola y escribí spawn 5. Seleccioná Game mientras jugás para ver sus listas y objetos. Sin sonido.

**Recorrido guiado:** La caja de herramientas

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: caminá hasta una moneda y apretá **F**, apretá **B** cerca de las cajas, **G** tira pelotas, **H** pone el sombrero y **Tab** fija un objetivo. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Game**. *Pick up the nearest coin* la busca con **Nearest** y la suma a la lista *collected* con **Add to list**: mirá cómo crece la lista en el Inspector.
4. Seleccioná **Player**. *Lock on* busca el muñeco más cercano y lo fija con **Set target**; *Show the target* reacciona con **When the target changes**.
5. De vuelta en **Game**, leé *Blast the crates*: **Objects in area** encuentra lo que hay alrededor, **Keep where** se queda con las cajas, **For each** pinta cada una y **Explosion** las vuela.
6. Apretá **`** y escribí `spawn 5`: la consola corre *Console: spawn*. Leé *Listas y objetos* y *Zonas y choques*.

### Módulos: Campo de tiro

Menú: **Tools > Strand > Demos > Modules > Range** · Escena: `Assets/Strand Demos/Modules/Range.unity`  
Viene con: `com.helixstudios.strand.shooter` · Módulos en sus Events: Camera, Character, Shooter, Stats

Shooter, Camera y Character juntos: cuatro armas sostenidas con IK (pistola, rifle, escopeta, lanzagranadas), apuntar sobre el hombro o en primera persona, recarga a mano, retroceso, dispersión, fogonazos, impactos, sonido 3D, mira y munición en pantalla, muñecos que caen en ragdoll y se levantan, placas que se balancean y cajas para volar.

**Recorrido guiado:** El campo de tiro

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: dispará a los muñecos y a las placas. **1-4** cambian de arma, **V** pasa a primera persona y **X** cambia de hombro. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Dummy 1**. Cuando se queda sin vida, **When an attribute runs out** lo suelta en **Start ragdoll**, espera y lo levanta con la vida llena (**Fill attribute**).
4. Seleccioná **Runner**. Un blanco que se mueve: **Walk to** de ida y vuelta en un ciclo.
5. Seleccioná **Main Camera**. **V** y **X** cambian la toma con **Change shot** y **Switch shoulder**.
6. Leé *Armas y disparos* y *Main Camera y Shot Cameras*.

### Módulos: Plaza

Menú: **Tools > Strand > Demos > Modules > Plaza** · Escena: `Assets/Strand Demos/Modules/Plaza.unity`  
Viene con: `com.helixstudios.strand.interaction` · Módulos en sus Events: Behavior, Character, Dialogue, Interaction, Inventory, Quest

Dialogue, Quest, Interaction, Behavior e Inventory alrededor de cuatro NPC: Rosa quiere manzanas (y distingue una pera), Tom perdió sus anteojos, Ivy riega su jardín y Pip te sigue. Todos hablan, saludan y reaccionan.

**Recorrido guiado:** La plaza

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: acercate a Rosa y apretá **E**. Ayudala a ella y a Tom; **I** abre la mochila y **J** el diario. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Rosa**. **E** corre *Talk* con **When used**; mira en tu mochila con **Has item** y avanza la misión con **Add task progress**.
4. Seleccioná **Tom**. Cada uno de sus estados es un Event con **When a state starts**: se sienta, pasea con **Walk to**, y se frena a mirarte cuando te acercás.
5. Seleccioná **Player**. **When something comes into focus** muestra qué haría **E** con lo que tenés adelante.
6. Leé *Botones, objetos, asientos y coberturas*, y después *Conversaciones*, *Misiones y tareas* y *Ítems y bolsas*.

### Módulos: Shooter

Menú: **Tools > Strand > Demos > Modules > Shooter** · Escena: `Assets/Strand Demos/Modules/Shooter.unity`  
Viene con: `com.helixstudios.strand.shooter` · Módulos en sus Events: Camera, Character, Shooter, Stats

Ocho armas y lo que pueden hacer: miras (por la mira, un visor, un láser), balas que atraviesan, el arco de una granada que empuja el viento, un lanzallamas, una minigun que acelera, un cohete teledirigido, una linterna; superficies que responden a los disparos a su manera, asomarse de una cobertura ante una torreta, un patio cenital y una galería lateral que se apuntan con el mouse.

**Recorrido guiado:** Ocho armas

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: disparás con el botón izquierdo, apuntás con el derecho, **1-8** cambian de arma y **Q / E** te asoman. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Wind Pad**. Al pisarlo pone viento con **Set wind**: mirá cómo se curva la granada.
4. Seleccioná **Yard Zone**. Al entrar pasa a una toma cenital con **Change shot** y apunta con el mouse con **Set gun aim**.
5. Seleccioná **Ammo Crate**. **Add ammo** recarga el arma que tenés en la mano.
6. Cada arma es un asset con su mira, sus balas y sus sonidos. Leé *Armas y disparos*, *Miras, mira telescópica y asomarse* y *Lanzallamas, rotativas y cohetes*.
