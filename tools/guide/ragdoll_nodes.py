"""Guide pages of the official Ragdoll module (written to modules/ragdoll/unity)."""
from common import *
from core_nodes import N
from core_topics import T

RAGDOLL_NODES = {
"ragdoll.action.hit@1": N(
  ("Hits a character's body: depending on the force nothing happens, a limb swings for a moment or the whole body falls.", "Golpea el cuerpo de un personaje: según la fuerza no pasa nada, un brazo se sacude un momento o cae todo el cuerpo."),
  [("A punch that makes the head and arms jerk back.", "Una piña que sacude la cabeza y los brazos para atrás."),
   ("A hammer blow that knocks a guard down.", "Un martillazo que tumba a un guardia.")],
  tips=[("> With the default Reactions, 40 swings a limb and 260 knocks the body down. *From* pushes away from that object; empty, it pushes backwards.", "> Con las Reactions por defecto, 40 sacude un brazo y 260 tumba el cuerpo. *From* empuja alejándolo de ese objeto; vacío, empuja hacia atrás."),
        ("> Finishes as not done when it caused nothing: too weak, already down, no Strand Ragdoll. A character on a ladder or a ledge only swings.", "> Termina como no cumplido si no causó nada: muy débil, ya está en el suelo, sin Strand Ragdoll. Un personaje en una escalera o un borde solo se sacude.")],
  related=["ragdoll.action.fall@1", "ragdoll.event.on-hit@1", "topic:ragdoll"],
  examples=[ex(("Knocked down by the ogre", "Tumbado por el ogro"), ("On the player, with the ogre as a scene reference.", "En el jugador, con el ogro como referencia de escena."),
     ev(("Smash", "Golpe"), [n("core.lifecycle.on-start@1")], [n("ragdoll.action.hit@1", force=400, **{"from": {"object": "#0"}})]))]),
"ragdoll.action.fall@1": N(
  ("Drops a character's whole body, whatever the force: a death, an explosion, a trap.", "Hace caer todo el cuerpo de un personaje, sin importar la fuerza: una muerte, una explosión, una trampa."),
  [("An enemy that dies and stays on the floor.", "Un enemigo que muere y queda en el piso."),
   ("A trapdoor that knocks the player over.", "Una trampa que tira al jugador.")],
  tips=[("> With *Stay down* it never gets up by itself; [[ragdoll.action.get-up@1|Get up]] brings it back (a revive).", "> Con *Stay down* nunca se levanta solo; [[ragdoll.action.get-up@1|Get up]] lo levanta (revivir).")],
  related=["ragdoll.action.get-up@1", "ragdoll.state.is-down@1"]),
"ragdoll.action.get-up@1": N(
  ("Makes a fallen character get up now: it stands where the body lies, from its back or its belly.", "Hace que un personaje caído se levante ya: se para donde quedó el cuerpo, de espaldas o boca abajo."),
  [("Reviving a companion.", "Revivir a un compañero.")],
  tips=[("> It is held still while it gets up (*Get Up > Hold Seconds*). With *Wait* on, the next Instruction runs when it can move again.", "> Queda quieto mientras se levanta (*Get Up > Hold Seconds*). Con *Wait* encendido, la siguiente Instruction corre cuando ya se puede mover.")],
  related=["ragdoll.event.on-get-up@1", "ragdoll.action.fall@1"]),
"ragdoll.action.limp@1": N(
  ("Leaves a part of the body to physics while the rest stays animated, until Stop going limp.", "Deja una parte del cuerpo a la física mientras el resto sigue animado, hasta Stop going limp."),
  [("A wounded arm that hangs.", "Un brazo herido que cuelga."),
   ("A stunned enemy whose head and arms sway.", "Un enemigo aturdido al que le cuelgan la cabeza y los brazos.")],
  tips=[("> Fails while the body is down or getting up. A knock-down ends it.", "> Falla mientras el cuerpo está en el suelo o levantándose. Una caída lo termina.")],
  related=["ragdoll.action.unlimp@1"]),
"ragdoll.action.unlimp@1": N(
  ("Gives the limp part back to the animation, blending from where physics left it.", "Le devuelve la parte floja a la animación, mezclando desde donde la dejó la física."),
  [("Healing the wounded arm.", "Curar el brazo herido.")],
  related=["ragdoll.action.limp@1"]),
"ragdoll.state.mode-is@1": N(
  ("True while a character's ragdoll is in that mode: off, partial, full or recovering.", "Verdadera mientras el ragdoll del personaje está en ese modo: off, partial, full o recovering."),
  [("Not counting hits on a body that is already down.", "No contar golpes sobre un cuerpo que ya está en el suelo.")],
  related=["ragdoll.state.mode@1", "ragdoll.event.on-change@1"]),
"ragdoll.state.is-down@1": N(
  ("True while a character lies limp or is getting up.", "Verdadera mientras un personaje está tirado o levantándose."),
  [("Enemies that stop attacking a player who is down.", "Enemigos que dejan de atacar al jugador cuando está en el suelo.")],
  related=["ragdoll.action.get-up@1"]),
"ragdoll.state.mode@1": N(
  ("The mode of a character's ragdoll as text: off, partial, full or recovering.", "El modo del ragdoll del personaje como texto: off, partial, full o recovering."),
  [("Showing it in a debug label.", "Mostrarlo en una etiqueta de depuración.")],
  related=["ragdoll.state.mode-is@1"]),
"ragdoll.event.on-change@1": N(
  ("Fires on a character's own Events when its ragdoll changes mode.", "Se dispara en los Events del propio personaje cuando su ragdoll cambia de modo."),
  [("A thud when the body hits the ground; a grunt when a limb swings.", "Un golpe seco cuando el cuerpo cae; un quejido cuando se sacude un brazo.")],
  tips=[("> *Mode* filters: *full* fires when it falls, *off* when it is animated again. Args: `mode`, `previous`.", "> *Mode* filtra: *full* se dispara al caer, *off* cuando vuelve a estar animado. Args: `mode`, `previous`.")],
  related=["ragdoll.state.mode-is@1"]),
"ragdoll.event.on-hit@1": N(
  ("Fires on a character's own Events for every Ragdoll hit, even one too weak to do anything.", "Se dispara en los Events del propio personaje en cada Ragdoll hit, aunque sea muy débil para hacer algo."),
  [("A hit sound and a flash.", "Un sonido de golpe y un destello.")],
  tips=[("> Args: `reaction` (off, partial or full) and `force`.", "> Args: `reaction` (off, partial o full) y `force`.")],
  related=["ragdoll.action.hit@1"]),
"ragdoll.event.on-get-up@1": N(
  ("Fires on a character's own Events when its fallen body starts to get up.", "Se dispara en los Events del propio personaje cuando su cuerpo caído empieza a levantarse."),
  [("Giving back a bit of health; a dust puff.", "Devolver un poco de vida; una nube de polvo.")],
  tips=[("> Args: `faceUp` (true: it gets up from its back).", "> Args: `faceUp` (true: se levanta de espaldas).")],
  related=["ragdoll.action.get-up@1"]),
}

RAGDOLL_TOPICS = [
T("ragdoll", ("Ragdolls: hits, falls and getting up", "Ragdolls: golpes, caídas y levantarse"), "person-standing", 52,
  ("Strand Ragdoll gives a Strand Character a body that swings, falls and gets up.", "Strand Ragdoll le da a un Strand Character un cuerpo que se sacude, cae y se levanta."),
  [("## Setting it up", "## Prepararlo"),
   ("Add **Strand Ragdoll** next to a Strand Character with a humanoid model. It builds the bodies at start. Keep the model on a child of the character so the character, and the camera, can follow the fallen body. Point *Get Up* at your get-up Animator states.",
    "Agregá **Strand Ragdoll** junto a un Strand Character con un modelo humanoide. Arma los cuerpos al empezar. Dejá el modelo en un hijo del personaje para que el personaje, y la cámara, sigan al cuerpo caído. Apuntá *Get Up* a tus estados de levantarse del Animator."),
   ("## Hits and falls", "## Golpes y caídas"),
   ("[[ragdoll.action.hit@1|Ragdoll hit]] swings the limb nearest to the hit, or knocks the whole body down when it is strong enough (*Reactions*). [[ragdoll.action.fall@1|Fall limp]] drops it whatever the force; with *Stay down* it waits for [[ragdoll.action.get-up@1|Get up]].",
    "[[ragdoll.action.hit@1|Ragdoll hit]] sacude el brazo más cercano al golpe, o tumba todo el cuerpo si es bastante fuerte (*Reactions*). [[ragdoll.action.fall@1|Fall limp]] lo hace caer sin importar la fuerza; con *Stay down* espera a [[ragdoll.action.get-up@1|Get up]]."),
   ("## Getting up", "## Levantarse"),
   ("Once the body is still it gets up by itself, from its back or its belly, blending from the pose it was left in. While playing, the Strand Ragdoll Inspector has buttons to try all of it.",
    "Cuando el cuerpo queda quieto se levanta solo, de espaldas o boca abajo, mezclando desde la pose en la que quedó. Jugando, el Inspector de Strand Ragdoll tiene botones para probar todo.")],
  related=["ragdoll.action.hit@1", "ragdoll.action.fall@1", "topic:character-movement"]),
]
