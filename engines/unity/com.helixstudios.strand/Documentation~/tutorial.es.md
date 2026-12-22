# Strand para Unity: Quick Start

Strand es visual scripting open source de Helix Studios. Armás comportamientos en el Inspector,
sin código, con cinco ideas:

| Concepto | Qué hace | En la demo |
|---|---|---|
| **Event** | Un comportamiento: sus Triggers y su lista ordenada de Instructions | "Open the door" |
| **Trigger** | Arranca el Event cuando pasa algo | Se presiona Espacio |
| **Instruction** | Un paso. Corren de arriba hacia abajo; algunas esperan | Mover la puerta, esperar 2 segundos |
| **Condition** | Una pregunta de sí o no, para If, While, Wait until… | ¿Tengo la llave? |
| **Signal** (ƒ) | Un valor que se calcula al correr | El valor de la variable `hasKey` |

Esta página te deja andando en 10 minutos. Para saber **qué usar y cuándo**, con recetas, abrí la
**Guía** dentro de Unity (**Tools > Strand > Guide**). Cada **?** del Inspector, del buscador de nodos y
de la ventana Modules abre la página de la Guía de ese nodo o sección.

## 1. Instalar

Unity 2022.3 o más nuevo (hecho para Unity 6; probado en Unity 6.7). Funciona con el Input System,
con el Input Manager clásico o con los dos.

1. **Window > Package Manager > + > Add package from git URL…** y pegá
   `https://github.com/helix-studios-oss/helix-strand.git?path=/engines/unity/com.helixstudios.strand`.
   O **Install package from tarball…** con `com.helixstudios.strand-0.7.0-preview.1.tgz`, o
   **Install package from disk…** y el `package.json` de la carpeta.
2. Cuando compila aparece el menú **Tools > Strand**.

## 2. Probar la demo

1. **Tools > Strand > Demos > Basics: Door and Key** crea y abre
   `Assets/Strand Demos/Scenes/1 Basics.unity`.
2. **Play** y probá:
   - **Espacio** sin llave: la puerta está cerrada (sonido y mensaje).
   - **K**: agarrás la llave. La lámpara pasa de rojo a verde **sola**, porque reacciona al cambio
     de la variable `hasKey`.
   - **Espacio** de nuevo: la puerta sube, espera 2 segundos y baja rebotando.
   - **F5** guarda, **F9** carga: la llave y la puerta vuelven a como estaban al guardar.
3. Seleccioná **Door**, **Key**, **Lamp** o **Game** mientras corre: la Instruction que está
   corriendo se resalta en **verde**.

## 3. Cómo está armada

| Objeto › Event | Trigger | Qué hace |
|---|---|---|
| Game › Welcome | On start | Muestra un mensaje con los controles |
| Game › Save with F5 | On press F5 | *Save game*, sonido, mensaje |
| Game › Load with F9 | On press F9 | *Load game*; si no hay partida, un *Else* avisa y corta |
| Key › Spin | On start | *While* para siempre: *Rotate by* 360° en 2 s |
| Key › Float | On start | *While* para siempre: sube y baja con ease *In Out Sine* |
| Key › Pick up the key | On press K | `hasKey` = true, sonido, mensaje, se achica y se oculta |
| Lamp › Lamp shows the key | On start + On variable change `hasKey` | *If* tiene la llave: verde; *Else*: rojo |
| Door › Open the door | On press Espacio | *If* `hasKey`: abre, espera, cierra. *Else*: suena cerrada y tiembla |

La variable `hasKey` empieza en `false` gracias al asset **Global Variables** de
`Assets/Strand Demos/1 Basics/Resources`. Key y Door tienen **Save State**, por eso F5/F9 los recuerdan.

## 4. Tu primer Event: un cubo que salta

1. **GameObject > 3D Object > Cube** en `(3, 0.5, 0)`, luego **Add Component > Strand > Strand Event**.
2. **Add Trigger… > On press** y en el campo elegí **J** (o escribí `<Keyboard>/j`).
3. **Add Instruction… > Move by**: offset `(0, 1.5, 0)`, duration `0.3`, ease *Out Quad*. Agregá otra
   con `(0, -1.5, 0)` y ease *In Quad*.
4. Play y apretá **J**. Probá **If it fires while running**: *Queue* encola saltos; *Restart*
   reinicia el salto.

**Una Condition:** agregá un **If** con la Condition **Is held** `<Keyboard>/leftShift` y un salto
más alto en su *Then*; abajo, un **Else** con el salto normal (**⋮ > Copy** y **Paste below**).

**Una Signal y una variable:** en un Event con *On start* poné *Set variable* `jumps` = 0. Después de
cada salto, *Set variable* `jumps` con **ƒ Add** (**ƒ Variable** `jumps` + 1). Y un Event nuevo con
**On variable change** `jumps` → *Show message* con **ƒ Join text** (`Saltos: ` + **ƒ Run parameter** `value`).

## 5. Módulos y documentación

- **Tools > Strand > Modules**: los módulos instalados (Core, Unity, Tween, Audio, Input, Save) y el
  Registro, desde donde instalás Inventory, Quests y Dialogue.
- **Tools > Strand > Guide**: cada nodo con para qué sirve, cuándo usarlo y ejemplos que agregás con
  un click; conceptos, recetas, un glosario y lecciones paso a paso, en español e inglés.
- **Tools > Strand > Demos**: Basics (esta demo), Intermedio (Trivia Rush, un quiz con timer) y
  Avanzado (Nebula Run, un shooter espacial vertical). Cada paquete de módulo suma sus propias demos:
  juegos que mezclan módulos (El portón de los hongos, La guardia nocturna, Subida a las nubes, La
  prueba de la arena, el parque de cámaras) y una escena por módulo (Modules > Core, Character, Camera,
  Behavior, Shooter, Melee, Stats…). Cada demo tiene un **recorrido guiado** en la Guía, en *Recorridos
  por las demos*: abre la demo, le da Play y te lleva por los objetos importantes. La lista completa con
  cada recorrido está en `demos.es.md` (**Tools > Strand > Help > Demos and Tours (Español)**).
- **Tools > Strand > Help**: cómo funciona el Registro de Módulos y cómo escribir uno propio.

## 6. Correr los tests en Unity (opcional)

Agregá `"testables": [ "com.helixstudios.strand" ]` a `Packages/manifest.json` (al mismo nivel que
`"dependencies"`) y **Window > General > Test Runner > EditMode > Run All**: los 79 casos de
conformidad de la spec más los tests del catálogo de Unity y los módulos.

## 7. Problemas comunes

| Problema | Solución |
|---|---|
| Las teclas no hacen nada | **Edit > Project Settings > Player > Active Input Handling**. Con el Input System nuevo tiene que estar instalado el paquete *Input System* |
| "Not running (see the Console…)" | El documento es inválido. La Console dice qué nodo y qué parámetro |
| Los colores no cambian | El material necesita `_BaseColor` (URP/HDRP) o `_Color` (Built-in) |
| `undefined-variable` | Leíste una variable antes de asignarla. Dale un valor inicial en **Global Variables** o **Local Variables**, o con *Set variable* en *On start* |
| On trigger enter no se dispara | Uno de los dos objetos necesita un Rigidbody, y el collider de la zona, *Is Trigger* |
| F9 dice "No save yet" | Guardá primero con F5. Las partidas van a `Application.persistentDataPath/Strand/Saves` |

## 8. Limitaciones de esta versión

- Para reordenar se usa **⋮ > Move up / Move down** (todavía no hay arrastrar y soltar).
- No se editan varios objetos a la vez.
- *Show message* usa IMGUI; es para prototipos. Para UI de verdad usá **Set text**.
