# Módulos de Strand y el Registro de Módulos

Un **módulo** agrega Triggers, Instructions, Conditions y Signals a Strand, y a veces componentes y
campos del Inspector. Tween, Audio, Input y Save son módulos que vienen en el
paquete principal. Dialogue, Quests, Inventory, Behavior, Character, Traversal y Stats son módulos oficiales
en sus propios paquetes (`modules/` en el repositorio), y después vendrán Shooter, Melee y Camera.

El **Registro de Módulos** es una lista pública de módulos que el Editor de Strand lee para mostrar
qué existe e instalarlo con un clic. Este documento explica las dos cosas: de qué está hecho un
módulo, los dos formatos de archivo, cómo instalar y publicar módulos, y las reglas que un módulo
tiene que cumplir para aparecer en la lista.

> Versiones de formato: `strand.module/0` (manifiesto) y `strand.registry/0` (índice). Son
> borradores y pueden cambiar antes de 1.0. Esquemas: `spec/schema/module-v0.schema.json` y
> `spec/schema/registry-v0.schema.json`. La versión en inglés (`registry.md`) es la de referencia.

## 1. Las tres piezas

| Pieza | Archivo | Dónde vive | Quién la lee |
|---|---|---|---|
| **Manifiesto** | `strand-module.json` | Dentro de cada módulo | La pestaña **Installed**, el servidor MCP, la CI |
| **Índice del registro** | `registry.json` | Una URL pública (un archivo para toda la lista) | La pestaña **Registry** |
| **Proveedor de nodos** | Una clase C# (`IStrandNodeProvider`) | En el assembly de runtime del módulo | El catálogo de nodos (los menús "Add Instruction…") |

El manifiesto dice *qué es el módulo*. El índice dice *de dónde se baja*. El proveedor agrega los
nodos. Strand encuentra manifiestos y proveedores solo: no hay que registrar nada a mano.

## 2. La ventana Modules

**Tools > Strand > Modules** tiene dos pestañas.

- **Installed** lista cada `strand-module.json` del proyecto y sus paquetes, con cuántos nodos
  agrega cada módulo. **Nodes** los muestra por tipo y **Docs** abre la guía del módulo.
- **Registry** lee un índice y muestra cada módulo con su insignia, versión, categoría, autores y
  etiquetas. **Install** lo agrega con el Package Manager. Un módulo ya instalado muestra
  "✓ Installed" y su versión. Uno planeado muestra "Coming soon".

El campo de dirección de arriba elige el índice. Vacío significa el índice de ejemplo que viene en
el paquete (`Editor/Registry/registry.json`). El índice público se publica junto con el
repositorio open source; un estudio también puede tener su propio índice privado (sección 6).

## 3. El manifiesto: `strand-module.json`

Cada módulo tiene un manifiesto en su raíz. Ejemplo (el módulo Tween):

```json
{
  "format": "strand.module/0",
  "id": "tween",
  "name": "Tween",
  "version": "0.2.0",
  "summary": "Animate position, rotation, scale, color and opacity with easing curves.",
  "icon": "spline",
  "color": "#F472B6",
  "category": "Animation",
  "nodes": "tween.*",
  "license": "MIT OR Apache-2.0",
  "authors": ["Helix Studios"],
  "docs": "Documentation~/modules/tween.md",
  "builtIn": true,
  "engines": { "unity": { "assembly": "HelixStudios.Strand.Tween" } },
  "dependencies": {}
}
```

| Campo | Obligatorio | Significado |
|---|---|---|
| `format` | sí | Siempre `strand.module/0` |
| `id` | sí | Minúsculas, de 2 a 32 caracteres: letras, dígitos y `-`, empezando con letra. Es también el prefijo de cada nodo del módulo (`tween.transform.move-to@1`). Único en el registro. Nunca cambia |
| `name` | sí | Nombre visible, hasta 40 caracteres ("Save & Load") |
| `version` | sí | Versión semántica del módulo (`1.4.0`, `0.2.0-preview.1`) |
| `summary` | sí | Una oración, hasta 120 caracteres. Se ve en la tarjeta |
| `description` | no | Un texto más largo: qué agrega y cuándo usarlo |
| `icon` | no | Un nombre de ícono de [Lucide](https://lucide.dev), dentro de una insignia de color. Por defecto `package` |
| `color` | no | Color de la insignia, `#RRGGBB`. Por defecto `#A78BFA` |
| `category` | no | Una palabra libre para agrupar y filtrar: Animation, Audio, Input, Data, Narrative, Gameplay, AI, Movement, Combat, Camera… |
| `nodes` | no | Siempre `<id>.*`. Existe para que las herramientas asocien nodos y módulos sin conocer la regla |
| `license` | sí | Una expresión SPDX, como `MIT`, `Apache-2.0` o `MIT OR Apache-2.0` |
| `authors` | no | Personas o estudios |
| `repository` | no | URL del código fuente |
| `docs` | no | Una ruta dentro del paquete (`Documentation~/guide.md`) o una URL `https` |
| `tags` | no | Palabras de búsqueda |
| `builtIn` | no | `true` solo para los módulos que vienen dentro del paquete de Strand |
| `engines` | no | Una entrada por motor soportado. Para Unity: `assembly` (assembly de runtime con los proveedores) y `editorAssembly` (opcional) |
| `dependencies` | no | Otros módulos de Strand que necesita: `{ "stats": "0.3.0" }` significa "Stats 0.3.0 o más nuevo" |
| `x-…` | no | Cualquier clave que empiece con `x-` queda libre para herramientas y Strand la ignora |

### Los ids de nodo pertenecen al módulo

Cada id de nodo empieza con el id del módulo: `inventory.item.add@1`, `inventory.item.has@1`. Eso
permite que un documento de Event nombre sus nodos sin saber de qué paquete vienen, y que corra en
cualquier motor que tenga un módulo con el mismo id. De ahí salen dos reglas:

1. Un módulo nunca agrega nodos fuera de su prefijo.
2. Un id de nodo con versión (`@1`) nunca cambia de significado. Un cambio que rompe es un nodo
   nuevo (`@2`); el viejo queda marcado como obsoleto para que los documentos viejos sigan
   funcionando. Los nodos obsoletos no aparecen en los menús "Add…" pero siguen corriendo, y el
   Inspector les pone la etiqueta **OLD** con el reemplazo.

## 4. El índice del registro: `registry.json`

Un archivo lista muchos módulos:

```json
{
  "format": "strand.registry/0",
  "name": "Strand Community Registry",
  "updated": "2026-12-10",
  "modules": [
    {
      "id": "inventory", "name": "Inventory", "version": "1.2.0",
      "status": "available", "verified": true,
      "summary": "Items, stacks, equipment and loot, with Conditions to check what the player carries.",
      "icon": "backpack", "color": "#A3E635", "category": "Gameplay",
      "authors": ["Helix Studios"], "license": "MIT OR Apache-2.0",
      "tags": ["items", "equipment", "loot"],
      "repository": "https://github.com/<owner>/strand-inventory",
      "engines": {
        "unity": {
          "package": "com.helixstudios.strand.inventory",
          "git": "https://github.com/<owner>/strand-inventory.git?path=/unity#v1.2.0",
          "minStrand": "0.3.0"
        }
      }
    }
  ]
}
```

Una entrada repite los campos visibles del manifiesto (así la ventana puede mostrar un módulo antes
de instalarlo) y agrega:

| Campo | Obligatorio | Significado |
|---|---|---|
| `status` | sí | `available` (se puede instalar), `planned` (anunciado, muestra "Coming soon") o `deprecated` (todavía se instala, muestra un aviso; ver `replacedBy`) |
| `verified` | no | `true` cuando los mantenedores del registro revisaron esta versión (sección 8) |
| `replacedBy` | no | Para `deprecated`: el id del módulo que hay que usar en su lugar |
| `dependencies` | no | Otros módulos que necesita, como id de módulo → versión mínima (`{"character": "0.1.0-preview.1"}`). La ventana instala antes los que falten, desde el mismo índice |
| `engines.unity.package` | sí, para Unity | El nombre del paquete UPM, `com.<dueño>.strand.<id>` por convención |
| `engines.unity.git` | sí, para instalar | Una URL de Git que el Package Manager pueda agregar. `?path=` si el paquete está en una subcarpeta y `#tag` para fijar la versión |
| `engines.unity.minStrand` | no | La versión más vieja de Strand con la que funciona. Si el Strand del proyecto es más viejo, la ventana muestra "Needs Strand X or newer" en vez de Install |

Los otros motores (`godot`, `unreal`, `love`, `monogame`, `web`) tendrán sus propias claves cuando
salgan sus adaptadores; el formato ya las reserva. Una entrada `available` que no viene incluida
tiene que nombrar al menos un motor.

## 5. Instalar módulos

**Desde la pestaña Registry.** Clic en **Install**. Strand llama al Package Manager con la URL de Git
de la entrada. Cuando termina, los nodos del módulo aparecen en los menús "Add…" y el módulo pasa a
la pestaña Installed.

**A mano.** Cualquiera de estas sirve, porque un módulo es un paquete de Unity común:

- **Window > Package Manager > + > Add package from git URL…** y pegar la URL `git`.
- Agregarlo a `Packages/manifest.json`:
  `"com.helixstudios.strand.inventory": "https://github.com/<owner>/strand-inventory.git?path=/unity#v1.2.0"`.
- Copiar la carpeta del módulo en `Packages/` (paquete embebido) o en `Assets/`.

**Quitar.** Quitá el paquete en el Package Manager. Los Events que usan sus nodos conservan los
datos: el Inspector marca esos nodos como faltantes (en rojo) hasta que vuelvas a instalar el módulo,
y el validador informa `unknown-node`. No se borra nada.

> Instalar un módulo ejecuta su código en tu Editor y en tu juego, como cualquier paquete. Instalá
> módulos de fuentes en las que confíes. "Verified" baja el riesgo pero no es una garantía.

## 6. Registros privados o de estudio

Un registro es solo un archivo JSON en una URL, así que un estudio puede tener su propia lista
(módulos internos, forks, versiones fijas):

1. Escribí un `registry.json` con el formato de arriba.
2. Alojalo donde el Editor pueda bajarlo: un archivo raw en un repositorio Git privado, un servidor
   web interno, un bucket.
3. Pegá la URL en el campo de dirección de la pestaña Registry. Se guarda por máquina (clave de
   EditorPrefs `Strand.RegistryUrl`). Vaciá el campo para volver al índice por defecto.

Con repositorios Git privados el Package Manager usa tus credenciales de Git (clave SSH o
credential helper), igual que con cualquier paquete Git.

## 7. Publicar un módulo

1. **Escribí el módulo** siguiendo [module-authoring.md](module-authoring.md): un paquete de Unity
   con un assembly de runtime, un assembly de Editor opcional, `strand-module.json` y documentación.
2. **Revisalo.** `python3 tools/schema-check/check.py` valida manifiestos e índices. Corré los tests
   del módulo en el Test Runner de Unity. Cada nodo necesita descripción, ícono y resumen (el test
   de Strand `EveryNodeHasAnIconAndSummary` revisa todo el catálogo).
3. **Sacá la versión.** Commit, tag de la versión (`v1.2.0`) y push. El tag es lo que fija la URL `git`.
4. **Listalo.** Abrí un pull request al repositorio del registro que agregue o actualice tu entrada
   en `registry.json`. La CI valida la entrada contra el esquema y revisa que la URL de Git y el tag
   existan.
5. **Revisión.** Un mantenedor revisa la versión (sección 8). Si pasa, la entrada recibe
   `"verified": true`. También se pueden listar entradas sin verificar; no muestran la etiqueta
   "Verified".

Cada versión nueva es un pull request nuevo que cambia `version` y el `#tag` de la URL. Los usuarios
ven la versión nueva en la pestaña Registry y el Package Manager actualiza el paquete.

## 8. Reglas para los módulos listados

Un módulo se lista cuando cumple estas reglas, y queda **verificado** cuando un mantenedor las
revisó para esa versión:

- **Licencia.** Una licencia aprobada por la OSI, declarada en `license` y en un archivo `LICENSE`.
  El código y los assets de terceros se acreditan en un archivo `NOTICE` o `THIRD-PARTY-NOTICES`.
- **Sala limpia.** Nada de código, arte, íconos, textos o nombres tomados de paquetes o herramientas
  comerciales. Las ideas y las convenciones se pueden usar; las copias no. Los módulos que clonan el
  contenido de un asset comercial se quitan.
- **Ids.** El id del módulo está libre en el registro, y cada id de nodo lo usa como prefijo y tiene
  versión (`@1`).
- **Compatibilidad.** Los ids de nodo nunca cambian de significado entre versiones (sección 3).
  Quitar un nodo requiere una versión mayor y un período de obsoleto de al menos una versión menor.
- **Presentación.** Cada nodo tiene título, descripción, ícono (un nombre de Lucide) y una oración
  de resumen. Los parámetros tienen etiquetas o nombres claros.
- **Sin sorpresas.** Nada de llamadas de red, telemetría o acceso a archivos fuera del proyecto y de
  `Application.persistentDataPath`, salvo que ese sea justamente el propósito del módulo y su
  documentación lo diga. Nada de binarios nativos sin código fuente.
- **Documentación.** `docs` apunta a una guía que dice qué hace cada nodo y cuándo usarlo, y un
  `strand-guide.json` le da a cada nodo una página en la ventana Guide, con ejemplos
  ([module-authoring.md §10](module-authoring.md#10-guide-pages)).

## 9. Módulos incluidos

El paquete de Strand trae estos módulos dentro de `Modules/`. Siguen las mismas reglas y tienen
manifiesto, pero se instalan con Strand y no se pueden quitar por separado:

| Id | Nombre | Agrega |
|---|---|---|
| `core` | Core | Control de flujo, esperas, variables, lógica, matemática, texto, tiempo (los nodos de la spec) |
| `unity` | Unity Basics | Triggers de física, activar, destruir, instanciar, color, cargar escena, mensaje, posición, nombre |
| `tween` | Tween | Mover, rotar, escalar, color y fundido en el tiempo, 25 curvas de easing |
| `audio` | Audio | Sonidos y música por canal, volúmenes y fundidos |
| `input` | Input | Triggers de presionar y soltar, Condition de mantenido, Signals de dirección y puntero, para teclado, mouse, gamepad e Input Actions |
| `save` | Save & Load | Slots de guardado, componente Save State, Trigger "On game loaded" |

Cuando se abra el repositorio del registro, Tween, Audio, Input y Save pueden pasar a paquetes
propios; sus ids y los ids de sus nodos no cambian, así que los documentos tampoco.

## 10. Para herramientas y agentes

- **Tools > Strand > Export Node Catalog (JSON)…** escribe cada nodo instalado con su módulo,
  parámetros, ícono y resumen (`spec/catalog-v0.md`). El servidor MCP va a servir los mismos datos.
- El manifiesto y el índice son JSON plano con esquemas, así que la CI, el servidor MCP y el futuro
  editor web leen los mismos archivos que la ventana de Unity.
