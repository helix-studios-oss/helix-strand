# Guía de Strand: qué usar y cuándo

Esta guía explica cada pieza de Strand con ejemplos de **cuándo** conviene usarla y **en qué
contexto**. Si nunca abriste Strand, empezá por el **Quick Start** (`tutorial.es.md`) y la escena
demo Basics (**Tools > Strand > Demos > Basics: Door and Key**); después volvé acá. El mismo
contenido, con ejemplos que agregás con un click, está en la **ventana Guide** (**Tools > Strand > Guide**).
Todas las demos, cada una con un recorrido guiado por sus Events, están en `demos.es.md`.

Contenido:

1. [El modelo en un minuto](#1-el-modelo-en-un-minuto)
2. [Triggers: ¿cuándo arranca?](#2-triggers-cuándo-arranca)
3. [Qué pasa si se dispara mientras ya corre](#3-qué-pasa-si-se-dispara-mientras-ya-corre)
4. [Instructions: hacer cosas en orden](#4-instructions-hacer-cosas-en-orden)
5. [Conditions: preguntas de sí o no](#5-conditions-preguntas-de-sí-o-no)
6. [Signals: valores que se calculan al correr](#6-signals-valores-que-se-calculan-al-correr)
7. [Variables: globales y locales](#7-variables-globales-y-locales)
8. [Objetos: Self, Target y Object…](#8-objetos-self-target-y-object)
9. [Módulos incluidos](#9-módulos-incluidos)
10. [Recetas](#10-recetas)
11. [Errores comunes y buenas prácticas](#11-errores-comunes-y-buenas-prácticas)
12. [Machete: "quiero… → usá…"](#12-machete-quiero--usá)

---

## 1. El modelo en un minuto

Un comportamiento en Strand es un **Event**: *"cuando pasa algo, hacé estos pasos en orden"*.

| Pieza | Pregunta que responde | Ejemplo |
|---|---|---|
| **Event** | ¿Qué comportamiento es? | "Abrir la puerta" |
| **Trigger** | ¿Cuándo arranca? | Cuando se presiona Espacio |
| **Instruction** | ¿Qué hace, paso a paso? | Mover la puerta, esperar 2 s, cerrarla |
| **Condition** | ¿Se cumple algo? (sí o no) | ¿Tengo la llave? |
| **Signal** (ƒ) | ¿Qué valor uso, si recién se sabe al correr? | El valor de la variable `coins` |

Cómo corre un Event:

1. Un **Trigger** se dispara y empieza una **ejecución** (*run*).
2. Las **Instructions** corren **de arriba hacia abajo**. Las que terminan al instante (Set variable,
   Play sound…) pasan a la siguiente en el mismo frame.
3. Las que **esperan** (Wait seconds, Move to… *and wait*) pausan la ejecución y la retoman en los
   frames siguientes. El resto del juego sigue andando.
4. Cuando la lista termina, la ejecución termina. El Event queda listo para el próximo Trigger.

Dónde vive: un componente **Strand Event** en un GameObject. Un objeto puede tener **varios Events**
(la llave tiene "Girar", "Flotar" y "Recoger"); cada uno es un comportamiento independiente.

> **Regla de oro:** un Event = un comportamiento con un nombre claro. Si te encontrás escribiendo
> "y además…", probablemente son dos Events.

---

## 2. Triggers: ¿cuándo arranca?

Si un Event tiene **varios Triggers**, arranca cuando **cualquiera** se dispara (es un "o").

| Trigger | Se dispara | Usalo para | Evitalo para |
|---|---|---|---|
| **On start** | Una vez, al activarse el Event | Valores iniciales, mensajes de bienvenida, comportamientos "para siempre" (un While con esperas adentro) | Cosas que dependen de que otro objeto ya exista y haya hecho su On start: agregá *Wait frames 1* primero |
| **On tick** | Al final de cada frame | Seguir algo de verdad continuo (una cámara simple, un indicador que apunta al jugador) | Reaccionar a cambios: usá **On variable change** o **Wait until**, que no trabajan en cada frame |
| **On command** | Cuando alguien envía ese comando a este Event | Botones de UI (*On Click → StrandEvent.SendCommand*), que un Event llame a otro (**Send command**), código C# | — |
| **On variable change** | El frame siguiente a que cambie una variable | HUD, sonidos o efectos que reaccionan al estado ("cuando cambian las monedas…") | Cosas que tienen que pasar en el mismo frame del cambio: ponelas en el mismo Event que cambia la variable |
| **On trigger enter / exit** (tag) | Cuando otro collider entra o sale del collider *Is Trigger* de este objeto | Zonas: recoger objetos, checkpoints, puertas automáticas, agua, áreas de daño | Choques físicos: usá On collision |
| **On collision** (tag) | Cuando este objeto choca físicamente con otro | Balas, caídas, empujar cajas, golpes | Zonas que se atraviesan |
| **On press / On release** (Input) | Cuando una tecla o botón baja o sube | Controles: saltar, interactuar, pausar, disparar | Movimiento continuo: usá **Is held** o la Signal **Direction** dentro de un loop |
| **On game loaded** (Save) | Después de que **Load game** restaura una partida | Refrescar lo que se ve: HUD, música, mensajes | — |

**Filtro tag.** Los Triggers de física tienen un campo *tag*: vacío = cualquier objeto; `Player` =
solo objetos con ese tag. El objeto que entró o chocó queda como **Target** de esa ejecución
(sección 8).

**Física en Unity:** para que *On trigger enter* funcione, uno de los dos objetos necesita un
**Rigidbody** (o Rigidbody 2D) y el collider de la zona tiene que tener **Is Trigger** activado.

> *On key down* de 0.1 quedó como **obsoleto** (etiqueta OLD): usá **On press** del módulo Input, que
> sirve para teclado, mouse, gamepad e Input Actions con un solo campo.

---

## 3. Qué pasa si se dispara mientras ya corre

Arriba de cada Event está **"If it fires while running"**. Importa cuando el Event **espera**
(Wait, tweens con *and wait*): ¿qué hacer si el Trigger vuelve a dispararse mientras tanto?

| Opción | Qué hace | Cuándo usarla | Ejemplo |
|---|---|---|---|
| **Ignore the new trigger** (por defecto) | El disparo nuevo se descarta | La acción tiene que terminar entera; sirve también como **tiempo de espera** (cooldown) | Una puerta que abre, espera y cierra; una trampa que hace daño una vez por segundo |
| **Restart from the top** | Corta la ejecución actual (cancela sus tweens y sonidos con *wait*) y empieza de nuevo | Solo importa el último pedido | Cambiar de estado (patrullar → perseguir), un tooltip que sigue al mouse, música que cambia según la zona |
| **Queue it for later** | Guarda el disparo y lo corre cuando termina el actual (hasta *limit*) | Cada pedido importa y el orden también | Mensajes o notificaciones uno tras otro, líneas de diálogo, una cola de animaciones |
| **Run in parallel** | Corre varias copias a la vez (hasta *limit*) | Cada disparo es independiente | Efectos de golpe, partículas, sonidos de pasos, disparos rápidos |

---

## 4. Instructions: hacer cosas en orden

### Control de flujo

| Instruction | Usala cuando… | Ejemplo |
|---|---|---|
| **If** + **Else if** + **Else** | Hay caminos distintos según una Condition. *Else if* y *Else* tienen que ir **justo debajo** del If | Si tengo la llave, abrir; si no, mensaje "Cerrada" |
| **While** | Repetir **mientras** algo se cumpla. Sin Conditions = para siempre. **Siempre con una espera adentro** | Patrullar mientras no me vieron; un loop "cada 3 segundos" |
| **Repeat** | Repetir un número fijo de veces | Parpadear 3 veces, disparar una ráfaga de 5 balas |
| **Wait seconds** | Esperar un tiempo. *game* respeta la pausa (`Time.timeScale`), *real* no | Esperar 2 s con la puerta abierta; *real* en un menú de pausa |
| **Wait frames** | Esperar uno o pocos frames | Dejar que otros objetos terminen su On start |
| **Wait until** | Esperar **hasta que** algo se cumpla | Esperar hasta tener 10 monedas, hasta que termine la música |
| **Wait while** | Esperar **mientras** algo se cumpla | Esperar mientras el jugador mantiene apretado un botón |

### Saltos: cuál usar

Todos aceptan Conditions opcionales ("salir **si**…"), así que muchas veces reemplazan un If.

| Instruction | Efecto | Ejemplo |
|---|---|---|
| **Exit this list** | Termina **la lista actual** (el *Then* de un If, el cuerpo de un loop o el Event si está arriba de todo) | "Si ya está abierta, salir" al principio del Event |
| **Restart this list** | Vuelve al principio de la lista actual | Reintentar una secuencia |
| **Break the loop** | Sale del While o Repeat más cercano | Dejar de patrullar cuando suena la alarma |
| **Next iteration** | Salta a la próxima vuelta del loop | Saltear un paso de la ronda |
| **Stop the run** | Termina **toda** la ejecución, esté donde esté | Cancelar todo si el jugador murió |

### Hacer cosas en el juego

| Necesito… | Instruction | Detalles |
|---|---|---|
| Mover, rotar o escalar con suavidad | **Move to / Move by / Rotate to / Rotate by / Scale to** (Tween) | *to* = a un valor exacto, *by* = sumar al actual. Elegí la curva (ease) con la vista previa |
| Cambiar color o transparencia en el tiempo | **Color to / Fade** (Tween) | Sirve con Renderers, SpriteRenderers y UI |
| Cortar una animación | **Stop tweens** (Tween) | Antes de empezar otra distinta sobre el mismo objeto |
| Un sonido corto | **Play sound** (Audio) | Canal *sfx*, *ui*, *voice*, *ambient*; *in 3D* para que suene desde un objeto |
| Música | **Play music / Stop music** (Audio) | Con fundido; la música nueva reemplaza a la anterior |
| Volumen (menú de opciones) | **Set volume** (Audio) | Por canal o *master* |
| Mostrar u ocultar | **Set active** (Unity) | Ocultar no borra: se puede volver a mostrar |
| Borrar | **Destroy** (Unity) | Con *delay* opcional |
| Crear copias | **Spawn** (Unity) | Un prefab en la posición de un objeto, más un offset |
| Cambiar un texto de UI | **Set text** (Unity) | UI Text, TextMeshPro o Text Mesh |
| Avisar algo rápido | **Show message** (Unity) | Un mensaje abajo de la pantalla; ideal para prototipos |
| Llamar a otro Event | **Send command** (Unity) | Dispara sus *On command* con ese nombre |
| Cambiar de escena | **Load scene** (Unity) | La escena tiene que estar en la lista de Build |
| Guardar el estado | **Set variable** (Core) | Ver sección 7 |
| Guardar o cargar partida | **Save game / Load game / Delete save** (Save) | Ver receta 10.3 |
| Depurar | **Log** (Core) | Escribe en la Console |

### "and wait" o "without waiting"

Las Instructions de Tween y *Play sound* tienen un modo:

- **and wait**: la ejecución espera a que termine. Usalo cuando **lo siguiente depende** de que
  termine (abrir la puerta → *después* esperar 2 s → cerrar).
- **without waiting**: arranca y sigue al toque. Usalo para hacer **varias cosas a la vez** (mover y
  desvanecer al mismo tiempo: la primera *without waiting*, la última *and wait*).

---

## 5. Conditions: preguntas de sí o no

Las Conditions no hacen nada: **preguntan**. Se usan dentro de **If / Else if**, **While**,
**Wait until / Wait while** y como guarda opcional de **Exit / Restart / Break / Next / Stop**.

- Varias Conditions en la misma lista = **todas** tienen que cumplirse (un "y").
- **Any** = alcanza con **una** (un "o"). **All** agrupa un "y" dentro de un Any.
- Cada Condition se puede invertir con **Invert (NOT)** en su menú ⋮. No hace falta un "Is not…".

| Condition | Pregunta | Ejemplo |
|---|---|---|
| **Is true** | ¿Este valor es verdadero? | ƒ `hasKey` is true |
| **Compare numbers** | `a = ≠ < ≤ > ≥ b` | ƒ `hp` ≤ 0 → morir; ƒ `coins` ≥ 10 → abrir el portal |
| **Compare text** | Igual, distinto o *contains* | ƒ `weapon` = "sword" |
| **Always true / Always false** | — | Probar ramas sin borrar nada |
| **Is active** (Unity) | ¿El objeto está activo? | ¿Ya se abrió el panel? |
| **Has tag** (Unity) | ¿El objeto tiene este tag? | ¿El Target es un Enemy? |
| **Is held** (Input) | ¿La tecla o botón está apretado ahora? | Correr con Shift |
| **Is tweening** (Tween) | ¿Se está animando? | No empezar otra animación encima |
| **Music is playing** (Audio) | ¿Suena música (o esta música)? | Poner música de exploración solo si no hay otra |
| **Save exists** (Save) | ¿Hay partida en ese slot? | Mostrar u ocultar "Continuar" |

---

## 6. Signals: valores que se calculan al correr

Cualquier campo de valor puede ser un **literal** (lo escribís en el Inspector: `3`, `"Hola"`) o una
**Signal** (botón ƒ junto al campo): un valor que se calcula **en el momento en que corre**.

Usá una Signal cuando el valor **no lo sabés al diseñar**:

| Signal | Devuelve | Ejemplo de uso |
|---|---|---|
| **Variable** | El valor de una variable | Mostrar `coins`; comparar `hp` |
| **Add / Subtract / Multiply** | Cuentas | `coins` + 1; `hp` − 25; `speed` × 2 |
| **Join text** | Texto unido | "Monedas: " + `coins` |
| **Run parameter** | Un dato del Trigger | En *On variable change*: `value` (nuevo) y `previous` (anterior) |
| **Time / Frame** | Tiempo o frame actual | Medir cuánto tardó el jugador |
| **Position** (Unity) | Posición de un objeto | *Move to* la posición del Target |
| **Name** (Unity) | Nombre de un objeto | "Entró " + nombre del Target |
| **Direction** (Input) | Un vector de WASD, flechas o stick | Mover según el input |
| **Pointer position** (Input) | Mouse o toque en pantalla | Apuntar |

Las Signals se pueden **anidar**: *Set text* → ƒ Join ("Monedas: ", ƒ Variable `coins`).

---

## 7. Variables: globales y locales

Una variable guarda un dato con nombre: un número, texto, bool o vector.

| | **Global** | **Local** |
|---|---|---|
| ¿De quién es? | De todo el juego | De **un GameObject** (todos sus Events la comparten) |
| Ejemplos | `coins`, `hasKey`, `score`, `musicVolume`, `level` | `hp` de cada enemigo, `isOpen` de cada puerta, `alerted` de cada guardia |
| Valores iniciales | Un asset **Global Variables** en una carpeta `Resources` (**Tools > Strand > Create Global Variables**) | Un componente **Local Variables** en el objeto |
| Se guarda con Save | **Save game** con *globals* activado | El objeto con **Save State** y *Local variables* activado |

**Regla práctica:** si dos copias del mismo objeto necesitan **valores distintos**, es **local**. Si
la UI o varios objetos distintos tienen que leerla, es **global**.

Los paneles de **Local Variables** y **Global Variables** muestran los valores **en vivo** durante
Play: es la forma más rápida de ver qué está pasando.

### Reaccionar a un cambio: On variable change vs. preguntar a cada rato

| Forma | Cuándo | Costo |
|---|---|---|
| **On variable change** | Hacer algo **cada vez** que cambia (HUD, sonido, efecto) | Corre solo cuando cambia |
| **Wait until** | En medio de una secuencia, esperar a que llegue a un valor | Pregunta una vez por frame, solo mientras espera |
| **On tick + If** | Casi nunca | Corre todos los frames, aunque no cambie nada |

*On variable change* se entera en el **frame siguiente** al cambio, una vez por frame aunque la
variable haya cambiado varias veces, y no se dispara si terminó con el mismo valor que tenía.

---

## 8. Objetos: Self, Target y Object…

Los campos de objeto ofrecen tres opciones:

- **Self**: el objeto que tiene el Event. Lo más común.
- **Target**: "el otro" de esta ejecución: el que entró a la zona, el que chocó, quien envió el
  comando, la luz que se prendió. Lo pone el Trigger.
- **Object…**: un objeto fijo de la escena, que arrastrás al campo.

**Target** permite Events **reutilizables**: una zona de agua con *On trigger enter → Move Target
by (0, −1, 0)* hunde a **cualquier** cosa que entre, sin saber cuál es.

---

## 9. Módulos incluidos

Ver **Tools > Strand > Modules** (pestaña Installed) para la lista de nodos de cada uno.

| Módulo | Para qué | Nodos clave |
|---|---|---|
| **Core** | La lógica: flujo, esperas, variables, comparaciones, cuentas | If, While, Wait, Set variable, Compare numbers, Join text |
| **Unity Basics** | Lo básico de Unity | On trigger enter, Set active, Spawn, Destroy, Set text, Send command, Load scene |
| **Tween** | Movimiento y animación con curvas | Move to, Rotate by, Scale to, Fade, Stop tweens |
| **Audio** | Sonido por canales | Play sound, Play music, Set volume |
| **Input** | Teclado, mouse, gamepad e Input Actions con un solo campo | On press, Is held, Direction |
| **Save & Load** | Partidas guardadas | Save game, Load game, Save exists, Save State |

La pestaña **Registry** muestra los módulos que vienen (Dialogue, Quests, Inventory, Stats, Behavior,
Traversal, Shooter, Melee, Camera). Cómo funcionan y cómo escribir el tuyo: **Tools > Strand > Help**.

---

## 10. Recetas

Notación: así se ve cada Event en el Inspector. `ƒ` marca una Signal.

### 10.1 Puerta con llave (la demo)

**Contexto:** algo que necesita una condición previa para funcionar.

```
Key › "Pick up the key"                       If it fires while running: Ignore
  ⚡ On press <Keyboard>/k
  1. Set hasKey to true
  2. Play Pickup
  3. Show message "¡Tenés la llave! Ahora apretá Espacio."
  4. Scale Self to (0,0,0) in 0.35 s and wait          (ease In Back)
  5. Set Self active: false

Door › "Open the door"                        If it fires while running: Ignore
  ⚡ On press <Keyboard>/space
  1. If ƒ hasKey is true
       Move Self by (0,3,0) in 1 s and wait
       Wait 2 seconds
       Move Self by (0,−3,0) in 1 s and wait
  2. Else
       Play Locked ·  Show message "Cerrada. Buscá la llave."
```

**Por qué así:** *hasKey* es **global** porque la llave y la puerta son objetos distintos. *Ignore*
evita que apretar Espacio mientras se abre la "abra dos veces". *Set active false* en vez de
*Destroy* deja que **Load game** pueda volver a mostrar la llave.

### 10.2 Recoger monedas con HUD

**Contexto:** objetos que suman a un contador que se ve en pantalla.

```
Coin › "Collect"                              If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Set coins to ƒ (ƒ coins + 1)
  2. Play Coin on sfx
  3. Scale Self to (0,0,0) in 0.2 s and wait
  4. Destroy Self

HUD › "Show coins"
  ⚡ On variable change  coins
  1. Set text of Self to ƒ Join ("Monedas: ", ƒ Run parameter value)
```

**Por qué así:** la moneda **no sabe** que existe un HUD, y el HUD no sabe cuántas monedas hay: los
une la variable. Con *On variable change* el HUD solo trabaja cuando cambia el número. Hacé un
prefab de la moneda y todas funcionan igual.

### 10.3 Checkpoint y partida guardada

**Contexto:** guardar el progreso al pasar por un punto y cargarlo después.

1. En el **Player**: **Add Component > Strand > Save State** con *Transform* activado (guarda su
   posición). Los objetos que se ocultan (llaves, puertas) también llevan Save State con *Active state*.

```
Checkpoint › "Save here"                      If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Save the game                                      (slot 1, globals sí)
  2. Play Saved on ui
  3. Show message "Checkpoint"
  4. Wait 3 seconds                                     (con Ignore = no guarda 20 veces seguidas)

Game › "Load"
  ⚡ On press <Keyboard>/f9
  1. Load the game
  2. Else
       Show message "Todavía no hay partida."

Game › "After loading"
  ⚡ After the game loads
  1. Show message "Partida cargada"
```

**Por qué así:** *Load game* termina "no ok" si no hay partida, así que un **Else** justo abajo
maneja ese caso sin otra Condition. Para un botón "Continuar", usá **Save exists** en un If.

### 10.4 Guardia que patrulla y te detecta

**Contexto:** un comportamiento que cambia de estado. Muestra variables **locales**, **Send
command** y la reentrada **Restart**.

```
Guard › "Patrol or chase"                     If it fires while running: Restart
  ⚡ On start
  ⚡ On command alert
  1. If ƒ alerted (local) is true
       Tint Self to #FF4040 in 0.2 s
       Show message "¡Te vi!"
  2. Else
       While (sin Conditions = siempre)
         Move Self to (−4,0,0) in 2 s and wait           (ease In Out Sine)
         Wait 0.5 seconds
         Move Self to (4,0,0) in 2 s and wait
         Wait 0.5 seconds

Guard › "See the player"                      If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Set alerted (local) to true
  2. Send alert to Self
```

**Por qué así:** *alerted* es **local** porque cada guardia tiene su propio estado. *Restart* hace
que el comando *alert* **corte** la patrulla (cancela el tween en curso) y vuelva a evaluar el If
desde arriba. Poné un **Local Variables** en el guardia con `alerted = false`.

### 10.5 Trampa con tiempo de espera

**Contexto:** algo que hace daño, pero no en cada frame.

```
Spikes › "Hurt"                               If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Set hp to ƒ (ƒ hp − 10)
  2. Play Hurt
  3. Wait 1 seconds

Player › "Die"
  ⚡ On variable change  hp
  1. Exit this list if ƒ Run parameter value > 0
  2. Show message "Game over"
  3. Wait 2 seconds of real time
  4. Load scene "Level1"
```

**Por qué así:** con **Ignore**, el *Wait* del final funciona como **cooldown**: si el jugador sale y
vuelve a entrar enseguida, el daño no se repite hasta que pase el segundo. La vida la leen la
trampa, el HUD y el jugador, por eso es **global**. *Exit … if* reemplaza un If entero cuando solo
querés seguir en un caso.

### 10.6 Plataforma o ascensor

```
Platform › "Ride"                             If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Wait 0.5 seconds
  2. Move Self by (0,4,0) in 2 s and wait               (ease In Out Cubic)
  3. Wait 3 seconds
  4. Move Self by (0,−4,0) in 2 s and wait
```

Para que el jugador viaje con la plataforma en 3D, hacelo hijo de la plataforma o usá un
CharacterController que lo resuelva; eso es física, no Strand.

### 10.7 Cuenta regresiva

```
Game › "Timer"
  ⚡ On start
  1. Set timeLeft to 60
  2. While ƒ timeLeft > 0
       Wait 1 seconds
       Set timeLeft to ƒ (ƒ timeLeft − 1)
  3. Show message "¡Se acabó el tiempo!"
  4. Wait 2 seconds
  5. Load scene "Level1"

TimerLabel › "Show time"
  ⚡ On variable change  timeLeft
  1. Set text of Self to ƒ Join ("Tiempo: ", ƒ Run parameter value)
```

**Por qué así:** el loop tiene un **Wait** adentro (sin espera, Strand lo corta a los 10.000 pasos).
La etiqueta reacciona sola con *On variable change*.

### 10.8 Menú de opciones con volumen

**Contexto:** botones de UI que cambian ajustes.

Un objeto **Options** con un Strand Event por botón. En **Button > On Click** de "Subir música":
arrastrá el Strand Event "Music up", elegí **StrandEvent > SendCommand (string)** y escribí
`music-up`. "Bajar música" es igual con `music-down` (y *Exit … if ƒ musicVolume ≤ 0*). El
volumen se guarda de 0 a 100, así el texto muestra "Música: 70" y no decimales largos.

```
Options › "Music up"
  ⚡ On command music-up
  1. Exit this list if ƒ musicVolume ≥ 100
  2. Set musicVolume to ƒ (ƒ musicVolume + 10)

Options › "Apply volume"
  ⚡ On variable change  musicVolume
  1. Set music volume to ƒ (ƒ Run parameter value × 0.01)
  2. Set text of VolumeLabel to ƒ Join ("Música: ", ƒ Run parameter value)
```

**Por qué así:** los botones solo **cambian la variable**; un único Event **aplica** el cambio. Si
mañana agregás un slider o un atajo de teclado, cambian la misma variable y todo sigue funcionando.
Guardá *musicVolume* como global y se guarda con la partida.

### 10.9 Spawner de enemigos

```
Spawner › "Spawn"
  ⚡ On start
  1. Repeat 5 times
       Spawn Enemy at Self + (0,0,2)
       Play Spawn in 3D
       Wait 3 seconds
```

**Por qué Repeat y no While:** querés **una cantidad fija**. Para spawnear "mientras queden menos de
10", usá *While ƒ enemies < 10* y que cada enemigo sume y reste a `enemies`.

---

## 11. Errores comunes y buenas prácticas

- **Un loop sin espera.** *While* o *Repeat* sin *Wait* adentro corren todo en un frame; Strand los
  corta a los 10.000 pasos con el error `budget-exceeded`. Poné una espera o usá *Repeat*.
- **Todo en On tick.** Si algo cambia pocas veces, usá *On variable change* o *Wait until*.
- **Else separado del If.** *Else* y *Else if* miran lo que pasó **justo arriba**. Si ponés otra
  Instruction en el medio, miran a esa.
- **Olvidar la reentrada.** Si un Event espera y el Trigger puede repetirse, decidí: Ignore, Restart,
  Queue o Parallel (sección 3).
- **Destroy cuando querés poder cargar.** Si un objeto puede volver con *Load game*, ocultalo con
  *Set active false* y ponele Save State con *Active state*.
- **Variables con nombres distintos.** `hasKey` y `haskey` son dos variables. El campo de nombre
  sugiere las que ya existen: usalo.
- **Usar nodos OLD.** Los nodos con la etiqueta **OLD** siguen funcionando, pero tienen reemplazo
  (el tooltip dice cuál). Usá los del módulo Tween e Input.
- **Probar sin borrar.** *Disable* en el menú ⋮ apaga una Instruction (etiqueta **OFF**) sin
  perderla. *Copy* y *Paste below* copian nodos entre Events.
- **Mirar mientras corre.** En Play, la Instruction que está corriendo se resalta en **verde**, y los
  problemas se marcan en **naranja** con el motivo.

---

## 12. Machete: "quiero… → usá…"

| Quiero… | Usá |
|---|---|
| Que algo pase al empezar | **On start** |
| Que pase cuando aprieto una tecla | **On press** (Input) |
| Mientras mantengo apretado | **While** + **Is held** + **Wait frames 1** |
| Cuando el jugador entra a una zona | **On trigger enter** tag Player |
| Cuando dos cosas chocan | **On collision** |
| Cuando cambia un número del juego | **On variable change** |
| Que un botón de UI haga algo | Button *On Click* → **SendCommand** + **On command** |
| Que un Event avise a otro | **Send command** + **On command** |
| Hacer A, esperar, hacer B | Instructions en orden + **Wait seconds** o *and wait* |
| Hacer A y B a la vez | La primera *without waiting*, la segunda *and wait* |
| Elegir entre caminos | **If / Else if / Else** |
| Repetir N veces | **Repeat** |
| Repetir para siempre | **While** sin Conditions + una espera adentro |
| Esperar a que algo se cumpla | **Wait until** |
| Salir antes si… | **Exit this list if …** |
| Contar cosas | **Set variable** + ƒ **Add** |
| Mostrar un número en pantalla | **On variable change** + **Set text** + ƒ **Join text** |
| Mover suave a un punto | **Move to** (Tween) |
| Hacer aparecer o desaparecer | **Set active**, **Fade**, **Scale to** |
| Un sonido | **Play sound** |
| Cambiar la música | **Play music** con fade |
| Guardar / cargar | **Save game** / **Load game** + **Save State** |
| Un dato por objeto | Variable **local** + **Local Variables** |
| Un dato de todo el juego | Variable **global** + **Global Variables** |
| Que no se repita muy seguido | Reentrada **Ignore** + **Wait** al final |
| Que el último pedido gane | Reentrada **Restart** |
