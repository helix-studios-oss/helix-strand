# Demos de Strand y recorridos guiados

Cada demo es una escena hecha solo con Strand Events. Abrilas desde **Tools > Strand > Demos**, o desde la
página **Demos** de la Guía (**Tools > Strand > Guide**), que además tiene una página por demo con sus
objetos y sus Events: hacé click en uno para abrir la demo con ese objeto seleccionado.

Cada demo tiene un **recorrido guiado** en la Guía (barra lateral, *Recorridos por las demos*). Sus pasos
abren la demo, le dan Play y seleccionan los objetos importantes, y se marcan solos a medida que avanzás.
Los mismos pasos están acá abajo.

**Las escenas** están en `Assets/Strand Modules`, una carpeta por módulo. Volver a crear una demo reemplaza su
escena, así que copiala antes de cambiarla.

**Los personajes** son un solo prefab, el asset del proyecto con la etiqueta `StrandDemoCharacter` (en el
proyecto de ejemplo, un maniquí de madera), con un color por rol. Sin el paquete Character, o si ningún asset
tiene esa etiqueta, las mismas demos se arman con formas simples y se juegan igual.

**Cómo leer una demo:** abrila, dale Play y seleccioná un objeto en la Hierarchy. Sus componentes
**Strand Event** muestran cada Event, y mientras corre se resalta el paso que se está ejecutando. Las
Global y Local Variables muestran sus valores en vivo.

## Basics: la puerta y la llave

Menú: **Tools > Strand > Demos > Basics: Door and Key** · Escena: `Assets/Strand Modules/Basics/Basics.unity`  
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

## Módulo: Behavior

Menú: **Tools > Strand > Demos > Modules > Behavior** · Escena: `Assets/Strand Modules/Behavior/Behavior.unity`  
Viene con: `com.helixstudios.strand.behavior`

Cuatro agentes, cuatro formas de decidir. El Guardia rojo es una máquina de estados: patrulla, te persigue si te ve, busca donde te perdió (un sub-comportamiento) y te manda al inicio. El Mensajero azul corre un árbol de comportamiento: te saluda mientras estás cerca, entrega un paquete con una luz que parpadea, o pasea. El Aldeano verde puntúa sus opciones según su hambre y su energía: comer, dormir, pasear o huir de vos. El Constructor marrón planea cómo mantener el fuego prendido; parate al lado del árbol y junta ramas en vez de hachar. Seleccioná un agente mientras jugás para ver su estado, su plan, el nodo que corre y su pizarra. Sin sonido.

**Recorrido guiado:** Cuatro formas de decidir

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: caminá cerca de cada agente y mirá cómo reacciona. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná el **Guard** rojo. Cada estado es un Event con **When a state starts**, y **Change state** pasa de uno a otro. El Inspector muestra en qué estado está.
4. Seleccioná el **Courier** azul. *Work* es un behavior tree: **Do in order**, **Do at the same time** y **Cooldown**. El Inspector marca el nodo que está corriendo.
5. Seleccioná el **Villager** verde. **Do the best option** puntúa cada **Option** según su hambre y su energía y hace la mejor.
6. Seleccioná el **Builder** marrón. **Plan and act** encadena acciones (**Action**) para llegar a su objetivo (**Goal**): mantener el fuego prendido.
7. Leé *Estados sin grafo*, *Árboles de comportamiento*, *Decisiones* y *Metas y planes*.

## Módulo: Camera

Menú: **Tools > Strand > Demos > Modules > Camera** · Escena: `Assets/Strand Modules/Camera/Camera.unity`  
Viene con: `com.helixstudios.strand.camera`

El módulo Camera solo, alrededor de la plataforma de la demo de Character: tercera persona, primera persona, cenital, una toma fija lateral, una órbita y un lock-on, con blends, zoom, cambio de hombro, shake, kick y una toma que sigue al ragdoll.

**Recorrido guiado:** El módulo Camera

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **1** a **6** cambian la toma, **Q** sacude, **E** hace kick y **H** manda a volar el cuerpo. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Main Camera**. Cada número es un Event chiquito con **Change shot**; las tomas en sí se arman en el Inspector.
4. Seleccioná **Platform**. Cuando cae el cuerpo, **On collision** sacude la cámara con **Shake camera**.
5. Seleccioná **Player**. El súper golpe sigue el vuelo con su propia toma, y después **Revert to previous shot** devuelve la cámara.
6. Leé *Main Camera y Shot Cameras* y *Sacudida, kick y zoom*.

## Módulo: Character

Menú: **Tools > Strand > Demos > Modules > Character** · Escena: `Assets/Strand Modules/Character/Character.unity`  
Viene con: `com.helixstudios.strand.character`

El módulo Character solo, sobre una plataforma redonda: caminar, correr, saltar, agacharse y cada acción de un Action Set (esquivar, rodar, deslizarse, saludar, cuerpo a tierra, caminar lento, un gesto en reposo).

**Recorrido guiado:** El módulo Character

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: probá **Shift**, **Espacio**, **C**, **Alt**, **V** y **Z**, y después **H** para un súper golpe. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Player**. *Look at the ball* gira la cabeza con **Look at**. *H super hit* empuja el cuerpo con **Push**, lo suelta en **Start ragdoll** y lo levanta con **Recover from ragdoll**.
4. Caminar, saltar y las acciones no necesitan Events: son ajustes del componente **Strand Character** y su Action Set. Leé *Personajes que se mueven* y *Saltos, aterrizajes y pasos*.

## Módulo: caja de herramientas

Menú: **Tools > Strand > Demos > Modules > Core** · Escena: `Assets/Strand Modules/Core/Core.unity`  
Viene con: `com.helixstudios.strand.character`

Las herramientas de todos los días de Strand en un solo lugar. Acercate a una moneda y apretá F: la más cercana entra a una lista, y la línea de arriba las cuenta y dice a qué distancia está la próxima. B encuentra las cajas que tenés alrededor, pinta cada una y las vuela. G tira pelotas que se reusan en vez de crearse de nuevo. H (o el toggle Hat) le pone un sombrero en la cabeza al personaje. Tab fija al muñeco más cercano, que gira para mirarte. El slider Game speed y el toggle Hat están atados a variables en los dos sentidos. Apretá ` para la consola y escribí spawn 5. Seleccioná Game mientras jugás para ver sus listas y objetos. Sin sonido.

**Recorrido guiado:** La caja de herramientas

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: caminá hasta una moneda y apretá **F**, apretá **B** cerca de las cajas, **G** tira pelotas, **H** pone el sombrero y **Tab** fija un objetivo. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Game**. *Pick up the nearest coin* la busca con **Nearest** y la suma a la lista *collected* con **Add to list**: mirá cómo crece la lista en el Inspector.
4. Seleccioná **Player**. *Lock on* busca el muñeco más cercano y lo fija con **Set target**; *Show the target* reacciona con **When the target changes**.
5. De vuelta en **Game**, leé *Blast the crates*: **Objects in area** encuentra lo que hay alrededor, **Keep where** se queda con las cajas, **For each** pinta cada una y **Explosion** las vuela.
6. Apretá **`** y escribí `spawn 5`: la consola corre *Console: spawn*. Leé *Listas y objetos* y *Zonas y choques*.

## Módulo: Destruction

Menú: **Tools > Strand > Demos > Modules > Destruction** · Escena: `Assets/Strand Modules/Destruction/Destruction.unity`  
Viene con: `com.helixstudios.strand.destruction`

Desmembramiento y objetos destructibles con Shooter y Melee: una espada y tres armas contra muñecos que pierden los miembros (cortados con tapas y sangre) y caen en ragdoll, y cajas, barriles explosivos, columnas de piedra y una pared de tablas que se rompen en pedazos cortados de su propia malla y vuelven a aparecer. Sin sonido.

**Recorrido guiado:** Miembros y cosas que se rompen

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: cortá a los muñecos con la espada (botón izquierdo) o tomá un arma con **1-3**, y rompé cajas y barriles. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Dummy 1**. Cuando cae se levanta entero: **Mend limbs** le devuelve los miembros que perdió.
4. Los miembros y los objetos rompibles no necesitan Events: son los componentes **Dismember** y **Destructible**. Para reaccionar, usá **When a limb is severed** y **When it breaks**. Leé *Destrucción: miembros y objetos rotos*.

## Módulo: Dialogue

Menú: **Tools > Strand > Demos > Modules > Dialogue** · Escena: `Assets/Strand Modules/Dialogue/Dialogue.unity`  
Viene con: `com.helixstudios.strand.dialogue`

Conversaciones con Character y Camera: Mira, un actor con retratos por expresión, responde desde un menú que se repite (opciones de una vez, grises hasta ganarlas, noticias al azar, gestos, su propia cámara) y muestra los cuatro estilos de caja. Rook pide una contraseña con tiempo y respuestas mezcladas. Un cartel narra, Pip y Tess charlan en globos mientras caminás, unas placas cambian el estilo y H muestra el historial. Sin sonido.

**Recorrido guiado:** Conversaciones

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: acercate a Mira y apretá **E**. Elegí respuestas con los números; **H** muestra el historial. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Mira**. *Talk to Mira* dice líneas con **Say** y ofrece respuestas con **Choice** y **Option**; **Was visited** recuerda lo que ya preguntaste.
4. Seleccioná **Pip**. Pip y Tess charlan en globos con **Bubble** mientras vos seguís caminando.
5. Seleccioná **Player**. **When a conversation starts** te frena y **When a conversation ends** te deja caminar de nuevo.
6. Leé *Conversaciones* y *Actores, menús, globos y estilos*. Probá: pisá una plataforma para cambiar el estilo de la caja.

## Módulo: Freeflow

Menú: **Tools > Strand > Demos > Modules > Freeflow** · Escena: `Assets/Strand Modules/Freeflow/Freeflow.unity`  
Viene con: `com.helixstudios.strand.freeflow`

Una pelea contra cuatro con dos golpes: apuntá a un enemigo y golpeá, y el personaje se desliza hasta él. Una marca sobre la cabeza avisa un ataque: contraatacá o esquivá. Cuando caen todos, la pelea empieza de nuevo.

**Recorrido guiado:** Uno contra cuatro

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: apuntá a un enemigo con **WASD** y golpeá con el **botón izquierdo**; cuando aparece una marca sobre una cabeza, contraatacá con el **botón derecho** o esquivá con **Alt**. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Player**. En su **Strand Freeflow Fighter**, *Moves* dice qué estado usa cada golpe y en qué segundo pega. Sus Events solo muestran el combo: **When its blow lands** y **Combo**.
4. Seleccioná **Fight**. Los enemigos son sus hijos, y **Strand Freeflow Director** les da los turnos para atacar. **When the fight ends** la empieza de nuevo.
5. Seleccioná **Enemy 1**. Su **Strand Freeflow Enemy** tiene la vida, a qué distancia da vueltas y el golpe que tira.
6. Leé *Peleas freeflow*. Probá: subí *Max Attackers* en *Turns* del director.

## Módulo: Inventory

Menú: **Tools > Strand > Demos > Modules > Inventory** · Escena: `Assets/Strand Modules/Inventory/Inventory.unity`  
Viene con: `com.helixstudios.strand.inventory`

Inventario con Character y Camera: una mochila en grilla donde cada objeto ocupa su forma, tipos de objetos, gemas en los engarces de la espada, durabilidad en cada copia y una barra rápida con espera entre pociones. El puesto de Mara compra y vende por oro, plata y cobre; el cofre viejo se abre al lado de la mochila; el yunque y la mesa de alquimia fabrican, y lo que tiene partes se puede desarmar. Sin sonido.

**Recorrido guiado:** Mochila, tienda y fabricación

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **I** abre la mochila; acercate a Mara, al cofre y al yunque y apretá **E**. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Mara**. **E** cerca de ella abre su tienda con **Open shop**, y **When an item is bought** le deja responder a una venta.
4. Seleccioná **Anvil**. **Open crafting** abre las recetas que puede fabricar.
5. Seleccioná **Training Dummy**. Cada golpe gasta la espada que tenés puesta: **Worn in slot** la encuentra y **Set item value** baja la durabilidad de esa copia.
6. Los objetos, las recetas y las tiendas son assets. Leé *Ítems y bolsas*, *Dinero y tiendas* y *Fabricación y equipo*.

## Módulo: Locomotion

Menú: **Tools > Strand > Demos > Modules > Locomotion** · Escena: `Assets/Strand Modules/Locomotion/Locomotion.unity`  
Viene con: `com.helixstudios.strand.locomotion`

Un personaje y muchas formas de moverse: caminar, correr y correr a fondo, girar hacia donde va o mirar siempre donde mira la cámara, apuntar, y llevar un rifle o una pistola sobre las mismas piernas.

**Recorrido guiado:** Marchas y overlays

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **1** camina, **2** corre, **Shift** corre a fondo, **R** gira con la cámara y **Q** cambia lo que lleva. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Player**. **1** y **2** corren **Set gait**; **When the gait changes** le avisa al resto del juego.
4. En su **Strand Locomotion**, abrí *Gaits*. Cada marcha tiene una velocidad hacia adelante, de costado y hacia atrás: cambiá una mientras corre.
5. Abrí *Overlays*. El rifle y la pistola son assets: un clip para la parte de arriba del cuerpo y el objeto en la mano, sobre las mismas piernas. Hacé doble click en uno para verlo.
6. Leé *Pasos, strafe, apuntar y overlays*. Probá: sumá un tercer overlay con un clip tuyo.

## Módulo: Melee

Menú: **Tools > Strand > Demos > Modules > Melee** · Escena: `Assets/Strand Modules/Melee/Melee.unity`  
Viene con: `com.helixstudios.strand.melee`

Combate con espada usando Character y Stats: un árbol de combos (toques, un botón pesado que ramifica, un tajo cargado, ataques que gastan estamina), la hoja que barre con estela, pausa al golpear, embestidas, fijar objetivo con una cámara que encuadra a los dos, un caballero con escudo cuya guardia se rompe, un bruto con armadura que aguanta hasta que se le rompe la postura, y ejecuciones. Sin sonido.

**Recorrido guiado:** Combate con espada

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: tajeá con el botón izquierdo, cubrite con el derecho, **Tab** fija objetivo y **F** ejecuta a un enemigo expuesto. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Shield Knight**. Mantiene la guardia con **Block**; pegale lo suficiente y **When its guard breaks** lo deja expuesto.
4. Seleccioná **Armored Brute**. Ataca con **Attack** cuando **In reach**, y **When its poise breaks** lo deja aturdido un rato.
5. Seleccioná **Player**. **F** corre **Execute**, y *Lock on* cambia la toma de cámara con **When its target changes**.
6. El árbol de combos y la espada son assets, no Events. Leé *Combate cuerpo a cuerpo*, *Parry, esquiva perfecta y contraataque* y *Combos, cargas, objetivos y ejecuciones*.

## Módulo: Mounts

Menú: **Tools > Strand > Demos > Modules > Mounts** · Escena: `Assets/Strand Modules/Mounts/Mounts.unity`  
Viene con: `com.helixstudios.strand.mounts`

Una moto flotante para montar: subite por el lado más cercano, acelerá pasando por sus marchas, saltá, bajate y llamala con un silbido. Un caballo es el mismo componente sobre un modelo con sus animaciones.

**Recorrido guiado:** Montar

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **E** sube y baja, **Shift** acelera, **Espacio** salta y **U** llama a la moto. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Hover Bike**. **Strand Mount** tiene sus marchas, cómo dobla y los puntos para las manos y los pies del jinete; **When its gait changes** se dispara cuando pasa de una marcha a otra.
4. Seleccioná **Player**. **Strand Rider** tiene las teclas; **When riding starts** y **When riding ends** dicen cuándo está arriba o abajo.
5. Leé *Monturas*. Probá: en *Gaits* de la moto subí *Gallop Speed*, o poné tu propio modelo debajo.

## Módulo: Perception

Menú: **Tools > Strand > Demos > Modules > Perception** · Escena: `Assets/Strand Modules/Perception/Perception.unity`  
Viene con: `com.helixstudios.strand.perception`

Sigilo de noche con Behavior y Character: robá la gema y volvé a la puerta. Los guardias te notan más rápido bajo las lámparas, de cerca y si corrés; los arbustos, el pasto alto (agachado) y la oscuridad te esconden, un seto te tapa pero no tus pasos, un vidrio te deja ver pero los apaga, un generador los tapa. Un rastreador sigue tu olor, los guardias se avisan entre ellos y el pedestal vacío te delata. Sin sonido.

**Recorrido guiado:** Sigilo de noche

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: robá la gema. Agachate con **C** en el pasto y la oscuridad; corré con **Shift** para ver cuánto ruido hace. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Guard West**. **When awareness changes** lo lleva de tranquilo a alerta a seguro, y cada nivel cambia su estado. **Alert others** avisa a los demás.
4. Seleccioná **Tracker**. Cuando encuentra tu rastro lo sigue con **Scent to follow**, paso a paso.
5. Seleccioná **Gem**. Al llevártela marca el pedestal con **Tamper with evidence**; un guardia que pasa lo nota con **When it notices evidence** y da la alarma.
6. Leé *Sigilo: awareness y sentidos*. Probá: silbá con **Q** detrás del generador, donde el ruido tapa tus pasos.

## Módulo: Quests

Menú: **Tools > Strand > Demos > Modules > Quests** · Escena: `Assets/Strand Modules/Quests/Quests.unity`  
Viene con: `com.helixstudios.strand.quest`

Misiones con Character, Camera y Dialogue: el Guardián da una misión con un árbol de tareas (aplastá cinco slimes y su nido, después avisale) y una escolta (Pip te sigue a casa). Notas de campo esconde sus tareas hasta que encontrás cada criatura, y la Bóveda se abre con una llave o cinco cristales, contados desde una variable. Una brújula, marcadores en pantalla y un minimapa marcan el camino; J abre el diario con pestañas y seguimiento. Sin sonido.

**Recorrido guiado:** Misiones y marcadores

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: hablá con el Guardián con **E** y después aplastá los slimes. **J** abre el diario. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Warden**. Sus respuestas empiezan misiones con **Start quest** y terminan tareas con **Complete task**.
4. Seleccioná **Slime 1**. Aplastarlo suma con **Add task progress**, solo mientras **Task is** dice que la tarea está activa.
5. Seleccioná **Player**. **Show point of interest** pone un marcador en la brújula, en pantalla y en el minimapa.
6. Las misiones y sus tareas son assets. Leé *Misiones y tareas* y *Árboles de tareas, marcadores y el diario*.

## Módulo: Ragdoll

Menú: **Tools > Strand > Demos > Modules > Ragdoll** · Escena: `Assets/Strand Modules/Ragdoll/Ragdoll.unity`  
Viene con: `com.helixstudios.strand.ragdoll`

Cuatro cuerpos y cuatro formas de golpearlos: un golpe suave sacude una parte, uno fuerte tira el cuerpo, un brazo queda flojo, y vos también podés caerte. El que cae se levanta solo, boca arriba o boca abajo.

**Recorrido guiado:** Golpes y caídas

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **1** sacude una parte, **2** tira un cuerpo, **3** deja un brazo flojo y con **F** te caés vos. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Game**. Los dos golpes son la misma Instruction, **Ragdoll hit**: solo cambia *Force*. Cuánta fuerza aguanta un cuerpo está en su **Strand Ragdoll**, en *Reactions*.
4. Seleccioná **Arm**. **Go limp** deja una parte del cuerpo a la física mientras el resto sigue con su animación; **Stop going limp** la devuelve.
5. Seleccioná **Hard**. Ningún Event lo levanta: lo hace el componente, boca arriba o boca abajo. Su único Event escucha con **When it gets up**.
6. Leé *Ragdolls: golpes, caídas y levantarse*. Probá: subí el *Force* del primer golpe hasta que tire a **Light**.

## Módulo: Stats

Menú: **Tools > Strand > Demos > Modules > Stats** · Escena: `Assets/Strand Modules/Stats/Stats.unity`  
Viene con: `com.helixstudios.strand.stats`

Stats de RPG con Character: golpeá muñecos de práctica con una fórmula de daño (ataque + un dado, con chance de crítico) que su defensa amortigua; romper uno da experiencia y te sube de nivel. Hay zonas con efectos (veneno que se apila, regeneración, fuerza, una maldición) y una fuente que limpia; una roca pide una tirada de fuerza. Corazones, barras, textos de stats, lista de efectos y números flotantes. Sin sonido.

**Recorrido guiado:** Estadísticas de RPG

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: pegale a los muñecos con **F**, entrá a las zonas y empujá la roca con **E**. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Straw Dummy**. *Hit* calcula el daño con **Formula** (ataque más un dado) y lo aplica con **Damage**; *Broken* da experiencia con **Add experience**.
4. Seleccioná **Poison Pool**. **Add effect** suma un veneno que se acumula hasta tres veces; cuánto dura y cada cuánto pega se arma en el asset del efecto.
5. Seleccioná **Player**. **When it levels up** te cura al subir de nivel, y **While an effect lasts** hace que el veneno también gaste estamina.
6. Leé *Vida, daño y estadísticas* y *Fórmulas, niveles y clases*.

## Módulo: Traversal

Menú: **Tools > Strand > Demos > Modules > Traversal** · Escena: `Assets/Strand Modules/Traversal/Traversal.unity`  
Viene con: `com.helixstudios.strand.traversal`

Un circuito chico: saltar una pared baja, pasar por debajo de una barra, subir a un bloque, colgarse de un borde, trepar una escalera y bajar por una tirolesa. Se hace todo con saltar y agacharse; el personaje mide lo que tiene delante.

**Recorrido guiado:** Paredes, bordes y una soga

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: **Espacio** salta la pared, sube al bloque y agarra el borde; **C** desliza si venís corriendo; caminá contra la escalera para treparla. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Player**. **When it does parkour** se dispara con cada movimiento y **When it grabs** cuando se agarra de algo. Ningún Event hace los movimientos: **Strand Parkour** mide lo que hay adelante.
4. En su **Strand Parkour**, *Moves* prende o apaga cada movimiento y *Sizes* dice qué altura puede saltar, pisar y subir.
5. Seleccioná **Ledge**. La caja de atrás es solo una caja: el **Strand Ledge** marca el borde. La escalera y la soga funcionan igual.
6. Leé *Escaleras, bordes y tirolesas* y *Parkour*. Probá: bajá **High Block** hasta que lo suba en vez de colgarse.

## Módulo: VFX

Menú: **Tools > Strand > Demos > Modules > VFX** · Escena: `Assets/Strand Modules/VFX/VFX.unity`  
Viene con: `com.helixstudios.strand.vfx`

El efecto de muerte con Character y Stats: tres muñecos y el jugador se deshacen en cubitos translúcidos que saltan como glitches, caen, rebotan y se apagan como chispas. Uno muere de pie, otro cae primero en ragdoll y el tercero estalla con cubos más grandes. Todos vuelven a aparecer. Sin sonido.

**Recorrido guiado:** Una muerte con glitch

1. Abrí la demo. La primera vez arma la escena por vos.
2. Queda seleccionado **Dummy 1**. En su **Strand Death Effect** apretá **Preview**: el efecto se reproduce en la vista Scene sin entrar a Play. Cambiá *Glitch* o el *Size* del cubo y probá de nuevo.
3. Dale Play y matá a los muñecos con **1**, **2** y **3** (**K**: los tres, **4**: vos). El Dummy 2 primero cae en ragdoll y se deshace en el piso. Dejalo en Play para el paso siguiente.
4. Seleccioná **Dummy 1**. Ningún Event arranca su efecto: lo arranca la salud al acabarse. Su único Event lo trae de vuelta con **When its death effect ends**, una espera y una curación completa.
5. Para arrancar un efecto vos mismo usá **Play death effect**; para devolver un cuerpo, **Restore body**. Leé *Efectos de muerte: cubos glitch*.

## Módulos: Plaza

Menú: **Tools > Strand > Demos > Modules > Plaza** · Escena: `Assets/Strand Modules/Plaza/Plaza.unity`  
Viene con: `com.helixstudios.strand.interaction`

Dialogue, Quest, Interaction, Behavior e Inventory alrededor de cuatro NPC: Rosa quiere manzanas (y distingue una pera), Tom perdió sus anteojos, Ivy riega su jardín y Pip te sigue. Todos hablan, saludan y reaccionan.

**Recorrido guiado:** La plaza

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: acercate a Rosa y apretá **E**. Ayudala a ella y a Tom; **I** abre la mochila y **J** el diario. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Rosa**. **E** corre *Talk* con **When used**; mira en tu mochila con **Has item** y avanza la misión con **Add task progress**.
4. Seleccioná **Tom**. Cada uno de sus estados es un Event con **When a state starts**: se sienta, pasea con **Walk to**, y se frena a mirarte cuando te acercás.
5. Seleccioná **Player**. **When something comes into focus** muestra qué haría **E** con lo que tenés adelante.
6. Leé *Botones, objetos, asientos y coberturas*, y después *Conversaciones*, *Misiones y tareas* y *Ítems y bolsas*.

## Módulos: Shooter

Menú: **Tools > Strand > Demos > Modules > Shooter** · Escena: `Assets/Strand Modules/Shooter/Shooter.unity`  
Viene con: `com.helixstudios.strand.shooter`

Ocho armas y lo que pueden hacer: miras (por la mira, un visor, un láser), balas que atraviesan, el arco de una granada que empuja el viento, un lanzallamas, una minigun que acelera, un cohete teledirigido, una linterna; superficies que responden a los disparos a su manera, asomarse de una cobertura ante una torreta, un patio cenital y una galería lateral que se apuntan con el mouse.

**Recorrido guiado:** Ocho armas

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: disparás con el botón izquierdo, apuntás con el derecho, **1-8** cambian de arma y **Q / E** te asoman. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Wind Pad**. Al pisarlo pone viento con **Set wind**: mirá cómo se curva la granada.
4. Seleccioná **Yard Zone**. Al entrar pasa a una toma cenital con **Change shot** y apunta con el mouse con **Set gun aim**.
5. Seleccioná **Ammo Crate**. **Add ammo** recarga el arma que tenés en la mano.
6. Cada arma es un asset con su mira, sus balas y sus sonidos. Leé *Armas y disparos*, *Miras, mira telescópica y asomarse* y *Lanzallamas, rotativas y cohetes*.

## Módulos: Campo de tiro

Menú: **Tools > Strand > Demos > Modules > Range** · Escena: `Assets/Strand Modules/Range/Range.unity`  
Viene con: `com.helixstudios.strand.shooter`

Shooter, Camera y Character juntos: cuatro armas sostenidas con IK (pistola, rifle, escopeta, lanzagranadas), apuntar sobre el hombro o en primera persona, recarga a mano, retroceso, dispersión, fogonazos, impactos, sonido 3D, mira y munición en pantalla, muñecos que caen en ragdoll y se levantan, placas que se balancean y cajas para volar.

**Recorrido guiado:** El campo de tiro

1. Abrí la demo. La primera vez arma la escena.
2. Dale Play y probala: dispará a los muñecos y a las placas. **1-4** cambian de arma, **V** pasa a primera persona y **X** cambia de hombro. **Esc** libera el cursor para hacer click en el Editor. El panel de la izquierda tiene todas las teclas. Dejala andando para los pasos que siguen.
3. Seleccioná **Dummy 1**. Cuando se queda sin vida, **When an attribute runs out** lo suelta en **Start ragdoll**, espera y lo levanta con la vida llena (**Fill attribute**).
4. Seleccioná **Runner**. Un blanco que se mueve: **Walk to** de ida y vuelta en un ciclo.
5. Seleccioná **Main Camera**. **V** y **X** cambian la toma con **Change shot** y **Switch shoulder**.
6. Leé *Armas y disparos* y *Main Camera y Shot Cameras*.
