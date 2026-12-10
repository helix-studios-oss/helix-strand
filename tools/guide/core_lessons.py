from common import *

def S(text, check="", action="", label=None):
    s = {"text": text}
    if check: s["check"] = check
    if action: s["action"] = action
    if label: s["actionLabel"] = label
    return s

LESSONS = [
{"id": "first-event", "title": ("Your first Event", "Tu primer Event"), "icon": "graduation-cap", "order": 1,
 "summary": ("Make an object say hello and spin when the game starts. Five minutes.", "Hacé que un objeto salude y gire cuando arranca el juego. Cinco minutos."),
 "steps": [
   S(("Select an object in the scene, or create a cube.", "Seleccioná un objeto de la escena, o creá un cubo."), "selection:gameobject", "create-object"),
   S(("Add a **Strand Event** component (Add Component > Strand > Strand Event).", "Agregale un componente **Strand Event** (Add Component > Strand > Strand Event)."), "selection:component:StrandEvent", "add-strand-event"),
   S(("In the Inspector, click **Add Trigger…** and pick [[node:core.lifecycle.on-start@1]].", "En el Inspector, hacé click en **Add Trigger…** y elegí [[node:core.lifecycle.on-start@1]]."), "selection:node:core.lifecycle.on-start@1"),
   S(("Click **Add Instruction…** and pick [[node:unity.ui.show-message@1]]. Click the card and type a greeting.", "Hacé click en **Add Instruction…** y elegí [[node:unity.ui.show-message@1]]. Tocá la tarjeta y escribí un saludo."), "selection:node:unity.ui.show-message@1"),
   S(("Add [[node:tween.transform.rotate-by@1]] below it. Leave the defaults: 90° in 1 s.", "Agregá [[node:tween.transform.rotate-by@1]] debajo. Dejá los valores por defecto: 90° en 1 s."), "selection:node:tween.transform.rotate-by@1"),
   S(("Press **Play**. The message shows and the object turns. The running card lights up in green.", "Dale **Play**. Aparece el mensaje y el objeto gira. La tarjeta que corre se pinta de verde."), "playing", "play"),
 ]},
{"id": "react-to-a-key", "title": ("React to a key", "Reaccionar a una tecla"), "icon": "keyboard", "order": 2,
 "summary": ("Make the object jump when you press Space, and learn what happens if you press it again mid-jump.", "Hacé que el objeto salte al apretar Espacio, y aprendé qué pasa si lo apretás de nuevo en el aire."),
 "steps": [
   S(("Select the object from the last lesson (or any object) and add another **Strand Event**. One Event per behavior.", "Seleccioná el objeto de la lección anterior (o cualquiera) y agregale otro **Strand Event**. Un Event por comportamiento."), "selection:component:StrandEvent", "add-strand-event"),
   S(("Add the Trigger [[node:input.button.on-press@1]]. Its binding is already `<Keyboard>/space`.", "Agregá el Trigger [[node:input.button.on-press@1]]. Su binding ya es `<Keyboard>/space`."), "selection:node:input.button.on-press@1"),
   S(("Add [[node:tween.transform.move-by@1]] with offset (0, 1, 0), and another one with (0, -1, 0) below it.", "Agregá [[node:tween.transform.move-by@1]] con offset (0, 1, 0), y otro con (0, -1, 0) debajo."), "selection:node:tween.transform.move-by@1"),
   S(("Press Play and tap Space twice quickly. The second press is ignored: that is the [[topic:reentry|reentry]] setting at the top of the Event.", "Dale Play y tocá Espacio dos veces rápido. El segundo toque se ignora: es el ajuste de [[topic:reentry|reentrada]] arriba del Event."), "playing", "play"),
   S(("Optional: change *If it fires while running* to **Restart from the top** and try again. Then read [[topic:reentry]].", "Opcional: cambiá *If it fires while running* a **Restart from the top** y probá de nuevo. Después leé [[topic:reentry]]."), "manual"),
 ]},
{"id": "use-a-variable", "title": ("Use a variable", "Usar una variable"), "icon": "variable", "order": 3,
 "summary": ("Count presses in a global variable and react when it changes, from another Event.", "Contá toques en una variable global y reaccioná cuando cambia, desde otro Event."),
 "steps": [
   S(("Create a **Global Variables** asset. It goes into a Resources folder so Strand finds it.", "Creá un asset **Global Variables**. Va en una carpeta Resources para que Strand lo encuentre."), "asset:globals", "create-globals"),
   S(("In that asset, add a Number variable named `clicks`.", "En ese asset, agregá una variable Number llamada `clicks`."), "globals:var:clicks"),
   S(("On any object, make an Event with [[node:input.button.on-press@1]] and [[node:core.variables.set@1]]: name `clicks`, value ƒ [[node:core.math.add@1]] (ƒ Variable `clicks`, 1).", "En cualquier objeto, armá un Event con [[node:input.button.on-press@1]] y [[node:core.variables.set@1]]: nombre `clicks`, valor ƒ [[node:core.math.add@1]] (ƒ Variable `clicks`, 1)."), "scene:node:core.variables.set@1"),
   S(("Make a second Event with [[node:core.variables.on-change@1]] `clicks` and [[node:core.debug.log@1]] with ƒ [[node:core.args.param@1]] `value`.", "Armá un segundo Event con [[node:core.variables.on-change@1]] `clicks` y [[node:core.debug.log@1]] con ƒ [[node:core.args.param@1]] `value`."), "scene:node:core.variables.on-change@1"),
   S(("Press Play and Space a few times. The Console counts, and the Global Variables asset shows the live value.", "Dale Play y apretá Espacio unas veces. La Console cuenta, y el asset Global Variables muestra el valor en vivo."), "playing", "play"),
 ]},
{"id": "explore-demos", "title": ("Read a real game", "Leer un juego de verdad"), "icon": "gamepad-2", "order": 4,
 "summary": ("Open the quiz demo, play a round, then read how it is built.", "Abrí la demo del quiz, jugá una ronda y después leé cómo está hecha."),
 "steps": [
   S(("Open the Intermediate demo: a quiz made only with Strand Events.", "Abrí la demo Intermedia: un quiz hecho solo con Strand Events."), "manual", "open-demo:quiz"),
   S(("Press Play and answer a few questions with the mouse.", "Dale Play y contestá unas preguntas con el mouse."), "playing", "play"),
   S(("Stop, then select **Game** and read its Events: the round loop, the timer and the answer check.", "Pará, y seleccioná **Game** para leer sus Events: el ciclo de rondas, el timer y la corrección."), "manual"),
   S(("Read the recipe [[topic:recipe-quiz-question]] and add your own question by duplicating one under *Questions*.", "Leé la receta [[topic:recipe-quiz-question]] y agregá tu propia pregunta duplicando una de *Questions*."), "manual"),
 ]},
]
