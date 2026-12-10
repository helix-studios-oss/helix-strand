# Strand para Unity: tutorial

Strand es visual scripting open source de Helix Studios. Armás comportamiento desde el Inspector,
sin escribir código, con cinco ideas:

| Concepto | Qué hace | En la demo |
|---|---|---|
| **Event** | Un comportamiento: sus Triggers y su lista ordenada de Instructions | "Abrir la puerta" |
| **Trigger** | Arranca el Event cuando pasa algo | Se presiona Espacio |
| **Instruction** | Un paso. Corren de arriba hacia abajo; algunas esperan | Mover la puerta, esperar 2 segundos |
| **Condition** | Una pregunta de sí o no que usan If, While, Wait until… | ¿Tengo la llave? |
| **Signal** (ƒ) | Un valor que se calcula mientras corre | El valor de la variable `hasKey` |

> Esta es la versión **MVP 0.1**. Lo que falta está al final, en "Limitaciones".

---

## 1. Instalar el paquete

Requisitos: Unity 2022.3 o más nuevo (pensado para Unity 6; probado en Unity 6.7, 6000.7.0f1). Funciona con el Input System nuevo,
con el Input Manager clásico o con ambos.

1. Abrí tu proyecto (mejor uno de prueba).
2. **Window > Package Manager**.
3. Botón **+** (arriba a la izquierda) y elegí una opción:
   - **Install package from tarball…** y elegí `com.helixstudios.strand-0.1.0-preview.2.tgz`, o
   - **Install package from disk…** y elegí el `package.json` dentro de la carpeta `com.helixstudios.strand`.
4. Esperá a que compile. Aparece el menú **Tools > Strand**.

## 2. Probar la escena demo

1. **Tools > Strand > Create Basic Demo Scene**. Se crea y se guarda `Assets/Strand Demo/Strand Basic Demo.unity`.
2. Dale **Play**.
3. Presioná **Espacio**: la puerta está cerrada, tiembla y aparece un aviso.
4. Presioná **K**: agarrás la llave (desaparece) y la lámpara se pone verde.
5. Presioná **Espacio** otra vez: la puerta sube, espera 2 segundos y baja.

Mientras corre, seleccioná **Door** en la Hierarchy. En el Inspector, la Instruction que se está
ejecutando se pinta de **verde**, y el encabezado dice si el Event está corriendo o esperando.
Los mensajes de las Instructions **Log** aparecen en la Console.

## 3. Cómo está armada la demo

Seleccioná cada objeto y mirá su componente **Strand Event**:

- **Game › Welcome.** Trigger *On start*. Crea la variable `hasKey` en `false` y muestra el mensaje de bienvenida.
- **Key › Spin.** Trigger *On start*. Un *While* sin Conditions (o sea, siempre) con *Rotate by* 360° en 2 segundos: gira para siempre.
- **Key › Pick up the key.** Trigger *On key down: k*. Pone `hasKey` en `true`, pinta la lámpara de verde, muestra un mensaje y desactiva la llave (*Set active: no*, sobre *Self*).
- **Door › Open the door.** Trigger *On key down: space*.
  - *If* con la Condition *Is true*, cuyo valor es la Signal **ƒ Variable hasKey**. Si da sí: mensaje, *Move by* hacia arriba, *Wait seconds 2* y *Move by* hacia abajo.
  - *Else*: mensaje de cerrado, lámpara roja y tres *Move by* cortitos que hacen temblar la puerta.

Fijate el ajuste **If already running: Ignore new requests**. Si apretás Espacio mientras la
puerta se mueve, el pedido se ignora. Es la política de **reentrada** del Event.

## 4. Tu primer Event: un cubo que salta

1. Creá un cubo: **GameObject > 3D Object > Cube**. Ponelo en `(3, 0.5, 0)`.
2. **Add Component > Strand > Strand Event**. Escribí un nombre arriba, por ejemplo `Salto`.
3. En **TRIGGERS**, tocá **Add Trigger…**, buscá `key` y elegí **On key down**. En *Key* elegí `j`.
4. En **INSTRUCTIONS**, tocá **Add Instruction…**, buscá `move` y elegí **Move by**:
   - *Offset* `(0, 1.5, 0)`, *Duration* `0.3`. *Target* queda en **Self** (el propio cubo).
5. Agregá otra **Move by** con *Offset* `(0, -1.5, 0)` y *Duration* `0.3`.
6. **Play** y presioná **J**. El cubo salta.

Probá la reentrada: apretá J muchas veces rápido. Con *Ignore new requests* se pierden los
pedidos mientras salta. Cambialo a **Queue requests** y los saltos se encolan (hasta *limit*).
Con **Restart from the top**, cada J corta el salto y empieza otro.

### 4.1 Una Condition: súper salto con Shift

1. Agregá una Instruction **If**. Adentro, en *Conditions*, tocá **Add Condition…** y elegí
   **Is key held** con *Key* `left-shift`.
2. En el *Then* del If agregá dos **Move by**: `(0, 4, 0)` en `0.5` y `(0, -4, 0)` en `0.5`.
3. Agregá una Instruction **Else** justo debajo del If. Para mover ahí los dos saltos normales,
   abrí el menú **⋮** de cada uno, elegí **Copy**, y en el *Then* del Else tocá **Paste**. Después
   borrá los originales con **⋮ > Delete**.
4. Play. **J** salta normal y **Shift + J** salta alto.

### 4.2 Una Signal: contar saltos

1. En el objeto **Game** de la demo (o en tu cubo), agregá otro Event con Trigger **On start** y una
   Instruction **Set variable**: *Name* `saltos`, *Value* tipo **Number** `0`.
2. En tu Event de salto, agregá al final un **Set variable** con *Name* `saltos`. En *Value* tocá
   el botón **ƒ** y elegí **Add**. En *A* tocá **ƒ** y elegí **Variable** con *Name* `saltos`.
   En *B* poné `1`.
3. Agregá **Show message**. En *Text* tocá **ƒ**, elegí **Join text** y agregá dos partes: el texto
   `Saltos: ` y una parte con **ƒ Variable** `saltos`.
4. Play: cada salto muestra el contador.

> Las variables son **estrictas**: la primera asignación fija el tipo. Si después le asignás un
> texto a una variable numérica, el run termina con el error `type-mismatch` (lo ves en la Console).

## 5. Lo que conviene saber

| Tema | Detalle |
|---|---|
| **Exit vs Stop** | *Exit* termina solo la lista actual (por ejemplo el *Then* de un If). *Stop* termina todo el run |
| **Restart** | Vuelve a la primera Instruction de la lista actual |
| **Break / Continue** | Dentro de While o Repeat: salir del loop o pasar a la siguiente vuelta |
| **Esperas** | *Wait seconds*, *Wait frames*, *Wait until*, *Wait while*. Mientras esperan, el resto del juego sigue |
| **Loops infinitos** | Un loop sin ninguna espera se corta solo a los 10 000 pasos, con el error `budget-exceeded` |
| **Self / Target / Object** | *Self* es el objeto del Event. *Target* es el otro objeto del Trigger (por ejemplo, quien entró a un trigger físico). *Object…* es cualquier objeto de la escena |
| **Habilitar / deshabilitar** | El check de cada tarjeta saltea ese nodo. Desactivar el componente cancela los runs |
| **NOT** | En una Condition, invierte el resultado |
| **Errores** | Arriba del Event ves "✓ Ready to run" o la lista de problemas, y la tarjeta con problemas se marca en naranja |
| **Comandos** | El Trigger *On command* se dispara desde código o desde un botón de UI con `StrandEvent.SendCommand("nombre")` |
| **El documento** | Cada Event se guarda como JSON. En **Document (JSON)** lo podés copiar y pegar entre objetos o proyectos |

## 6. Correr los tests dentro de Unity (opcional)

1. Abrí `Packages/manifest.json` de tu proyecto y agregá, al mismo nivel que `"dependencies"`:
   ```json
   "testables": [ "com.helixstudios.strand" ]
   ```
2. **Window > General > Test Runner > EditMode > Run All**. Corren los 76 casos de conformidad de la
   spec (los mismos que pasa el núcleo fuera de Unity) y los tests del catálogo de Unity.

## 7. Limitaciones del MVP

- Para reordenar se usa **⋮ > Move up / Move down** (todavía no hay arrastrar y soltar).
- No se editan varios objetos a la vez.
- Catálogo de Unity chico: teclas, triggers físicos, mover, rotar, activar, color, mensajes, posición y nombre.
- No hay todavía Save/Load, audio, animación, UI Toolkit ni física avanzada.
- *Show message* usa IMGUI; es para prototipos.

## 8. Problemas comunes

| Problema | Solución |
|---|---|
| Las teclas no hacen nada | Revisá **Edit > Project Settings > Player > Active Input Handling**. Si usás el Input System nuevo, tiene que estar instalado el paquete *Input System* |
| "Not running (see the Console…)" | El documento es inválido. La Console dice qué nodo y qué parámetro |
| Los colores no cambian | El material necesita `_BaseColor` (URP/HDRP) o `_Color` (Built-in) |
| `undefined-variable` | Leíste una variable antes de asignarla. Creala en un Event con *On start* |

¿Dudas o ideas? Anotalas y las sumamos al roadmap.
