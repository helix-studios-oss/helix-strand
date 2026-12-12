"""Guide pages of the official Interaction module (written to modules/interaction/unity)."""
from common import *
from core_nodes import N
from core_topics import T

INTERACTION_NODES = {
"interaction.action.interact@1": N(
  ("Makes a character use an interactive the way the player does with the interact button: it walks there, turns, reaches and uses it.", "Hace que un personaje use un interactivo como lo hace el jugador con el botón de interactuar: camina hasta ahí, gira, estira la mano y lo usa."),
  [("A guard that pulls the alarm lever when it sees the player.", "Un guardia que tira de la palanca de alarma cuando ve al jugador."),
   ("A companion that sits on the bench at the end of a cutscene.", "Un compañero que se sienta en el banco al final de una escena.")],
  tips=[("> Empty *With* uses what it has in focus; carrying something, it puts it down. Finishes as not done when there is nothing to use, it is disabled, the character is busy or its hands are full.", "> *With* vacío usa lo que tiene enfocado; si carga algo, lo suelta. Termina como no cumplido si no hay nada para usar, está deshabilitado, el personaje está ocupado o tiene las manos llenas."),
        ("> With *Wait* on it goes on when the hand is back, or, for seats, cover and pushing, when it lets go.", "> Con *Wait* encendido sigue cuando vuelve la mano, o, en asientos, coberturas y empujes, cuando suelta.")],
  related=["interaction.action.release@1", "interaction.event.on-use@1", "topic:interaction"],
  examples=[ex(("Pull the alarm", "Tirar de la alarma"), ("On a guard, with the lever as a scene reference.", "En un guardia, con la palanca como referencia de escena."),
     ev(("Alarm", "Alarma"), [n("core.lifecycle.on-start@1")], [n("interaction.action.interact@1", **{"with": {"object": "#0"}})]))]),
"interaction.action.release@1": N(
  ("Makes a character let go: it stands up, leaves cover, stops pushing, or puts down what it carries.", "Hace que un personaje suelte: se levanta, sale de la cobertura, deja de empujar o apoya lo que carga."),
  [("Standing everyone up when an alarm goes off.", "Levantar a todos cuando suena una alarma.")],
  tips=[("> Finishes as not done when it holds nothing.", "> Termina como no cumplido si no sostiene nada.")],
  related=["interaction.action.interact@1", "interaction.event.on-end@1"]),
"interaction.action.set-switch@1": N(
  ("Turns a switch on or off from a script, without anyone pulling it.", "Prende o apaga una palanca desde un script, sin que nadie la tire."),
  [("Resetting the levers of a puzzle.", "Reiniciar las palancas de un puzzle.")],
  tips=[("> When used does not fire: nobody used it. Its handle still moves.", "> When used no se dispara: nadie la usó. Su manija igual se mueve.")],
  related=["interaction.state.is-on@1"]),
"interaction.action.set-enabled@1": N(
  ("Lets characters use an interactive, or not.", "Deja que los personajes usen un interactivo, o no."),
  [("A door that opens only once the key is found; a lever that works once.", "Una puerta que se abre recién cuando aparece la llave; una palanca que funciona una vez.")],
  related=["interaction.state.has-focus@1"]),
"interaction.state.is-interacting@1": N(
  ("True while a character walks to, uses or holds an interactive.", "Verdadera mientras un personaje camina hacia un interactivo, lo usa o lo sostiene."),
  [("Not letting the player open the menu while sitting.", "No dejar abrir el menú mientras está sentado.")],
  tips=[("> *Kind* narrows it: only seats, only cover…", "> *Kind* lo restringe: solo asientos, solo coberturas…")],
  related=["interaction.event.on-start@1", "interaction.event.on-end@1"]),
"interaction.state.is-carrying@1": N(
  ("True while a character carries something it picked up (that object, when set).", "Verdadera mientras un personaje carga algo que levantó (ese objeto, si se indica)."),
  [("A door that opens only when the player brings the crate.", "Una puerta que se abre solo cuando el jugador trae la caja.")],
  related=["interaction.action.release@1"]),
"interaction.state.is-hidden@1": N(
  ("True while a character is in cover.", "Verdadera mientras un personaje está en una cobertura."),
  [("Guards that only see the player when it is not hidden.", "Guardias que solo ven al jugador cuando no está escondido.")],
  related=["topic:interaction"]),
"interaction.state.is-on@1": N(
  ("True while a switch is on.", "Verdadera mientras una palanca está prendida."),
  [("A gate that opens when all three levers are on.", "Un portón que se abre cuando las tres palancas están prendidas.")],
  related=["interaction.action.set-switch@1", "interaction.event.on-use@1"]),
"interaction.state.has-focus@1": N(
  ("True while there is something the interact button would use.", "Verdadera mientras hay algo que el botón de interactuar usaría."),
  [("Showing a hand cursor in the HUD.", "Mostrar una mano en el HUD.")],
  related=["interaction.state.focus-verb@1", "interaction.event.on-focus@1"]),
"interaction.state.focus-verb@1": N(
  ("What the interact button would do now: Press, Pull, Pick up, Sit… Empty when nothing is in focus.", "Qué haría ahora el botón de interactuar: Press, Pull, Pick up, Sit… Vacío si no hay nada enfocado."),
  [("The text of the prompt: [E] Pick up.", "El texto del aviso: [E] Pick up.")],
  tips=[("> Each interactive can set its own verb in its Use section.", "> Cada interactivo puede tener su propio verbo en la sección Use.")],
  related=["interaction.event.on-focus@1"]),
"interaction.event.on-use@1": N(
  ("Fires on the interactive's own Events when a character uses it. Target is the character.", "Se dispara en los Events del propio interactivo cuando un personaje lo usa. Target es el personaje."),
  [("A button that opens a door; a lever that turns the lights on.", "Un botón que abre una puerta; una palanca que prende las luces.")],
  tips=[("> It fires when the hand gets there, not when the button is pressed. Args: `kind`, `on` (a switch's new state).", "> Se dispara cuando la mano llega, no cuando se aprieta el botón. Args: `kind`, `on` (el nuevo estado de una palanca).")],
  related=["interaction.state.is-on@1", "topic:interaction"],
  examples=[ex(("Lights", "Luces"), ("On a Strand Interactive of type Switch, with a light as a scene reference.", "En un Strand Interactive de tipo Switch, con una luz como referencia de escena."),
     ev(("Lights", "Luces"), [n("interaction.event.on-use@1")], [n("unity.gameobject.set-active@1", target={"object": "#0"}, active=True)]))]),
"interaction.event.on-start@1": N(
  ("Fires on a character's own Events when it starts an interaction, before it walks there. Target is the interactive.", "Se dispara en los Events del propio personaje cuando empieza una interacción, antes de caminar. Target es el interactivo."),
  [("Hiding the prompt; lowering a weapon.", "Esconder el aviso; bajar el arma.")],
  tips=[("> *Kind* filters. Args: `kind`.", "> *Kind* filtra. Args: `kind`.")],
  related=["interaction.event.on-end@1"]),
"interaction.event.on-end@1": N(
  ("Fires on a character's own Events when an interaction ends or it puts down what it carried. Target is the interactive.", "Se dispara en los Events del propio personaje cuando termina una interacción o apoya lo que cargaba. Target es el interactivo."),
  [("Raising the weapon again; a sound when a box is put down.", "Volver a levantar el arma; un sonido al apoyar una caja.")],
  tips=[("> *Kind* filters. Args: `kind`, `how` (done, released, dropped, interrupted or gone).", "> *Kind* filtra. Args: `kind`, `how` (done, released, dropped, interrupted o gone).")],
  related=["interaction.event.on-start@1"]),
"interaction.event.on-focus@1": N(
  ("Fires on a character's own Events when an interactive comes into focus. Target is the interactive.", "Se dispara en los Events del propio personaje cuando un interactivo queda enfocado. Target es el interactivo."),
  [("Showing a prompt with the verb; outlining the object.", "Mostrar un aviso con el verbo; resaltar el objeto.")],
  tips=[("> Args: `verb`. The Strand Interactor's Focus section has a quick prompt for prototypes.", "> Args: `verb`. La sección Focus del Strand Interactor tiene un aviso rápido para prototipos.")],
  related=["interaction.event.on-unfocus@1", "interaction.state.focus-verb@1"]),
"interaction.event.on-unfocus@1": N(
  ("Fires on a character's own Events when the interactive in focus no longer is. Target is that interactive.", "Se dispara en los Events del propio personaje cuando el interactivo enfocado deja de estarlo. Target es ese interactivo."),
  [("Hiding the prompt.", "Esconder el aviso.")],
  related=["interaction.event.on-focus@1"]),
}

INTERACTION_TOPICS = [
T("interaction", ("Buttons, pickups, seats and cover", "Botones, objetos, asientos y coberturas"), "hand", 48,
  ("Strand Interaction lets a Strand Character use things with its hands and body.", "Strand Interaction deja que un Strand Character use cosas con las manos y el cuerpo."),
  [("## Interactives", "## Interactivos"),
   ("Add **Strand Interactive** to an object, or use **GameObject > Strand > Interaction**, and pick its type: Use, Button, Switch, Wheel, Pick Up, Carry, Push, Seat or Cover. Its blue axis points toward the user (for a seat, the way the sitter faces). *Hand Targets* tell each hand where to go.",
    "Agregá **Strand Interactive** a un objeto, o usá **GameObject > Strand > Interaction**, y elegí su tipo: Use, Button, Switch, Wheel, Pick Up, Carry, Push, Seat o Cover. Su eje azul apunta hacia quien lo usa (en un asiento, hacia donde mira quien se sienta). *Hand Targets* le dicen a cada mano adónde ir."),
   ("## The character", "## El personaje"),
   ("Add **Strand Interactor** next to the Strand Character. It keeps in focus the nearest interactive in front of it; the interact button (E) walks there, turns, reaches with IK and uses it. Seats, cover and crates hold the character until the button, a jump or [[interaction.action.release@1|Let go]]. In cover it is hidden.",
    "Agregá **Strand Interactor** junto al Strand Character. Enfoca el interactivo más cercano que tenga adelante; el botón de interactuar (E) camina hasta ahí, gira, estira la mano con IK y lo usa. Asientos, coberturas y cajas para empujar lo retienen hasta el botón, un salto o [[interaction.action.release@1|Let go]]. En una cobertura está escondido."),
   ("## Reacting", "## Reaccionar"),
   ("Put [[interaction.event.on-use@1|When used]] on the interactive's own Strand Events: a button opens a door, a lever turns on the lights.",
    "Poné [[interaction.event.on-use@1|When used]] en los Strand Events del propio interactivo: un botón abre una puerta, una palanca prende las luces.")],
  related=["interaction.action.interact@1", "interaction.event.on-use@1", "topic:character-movement"]),
]
